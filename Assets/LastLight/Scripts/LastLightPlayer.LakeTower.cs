using System;
using System.Collections;
using UnityEngine;

namespace LastLight
{
    public sealed partial class LastLightPlayer
    {
        private const string LakeAsset = "LastLightEncounters/LakeGuard/";
        private static readonly Vector2[] LakeRoute =
        {
            new Vector2(1351, 1691), new Vector2(1345, 1685), new Vector2(1342, 1682),
            new Vector2(1347, 1675), new Vector2(1337, 1665), new Vector2(1327, 1675),
            new Vector2(1317, 1685), new Vector2(1307, 1695), new Vector2(1297, 1705),
            new Vector2(1287, 1709), new Vector2(1277, 1707), new Vector2(1267, 1697),
            new Vector2(1265, 1687), new Vector2(1265, 1677), new Vector2(1262.5f, 1674.5f)
        };
        private LastLightLakeGuard lakeGuard;
        private LastLightObject lakeBeacon;
        private LastLightTowerFlame lakeSummit;
        private Material lakeStone;
        private float lakeLitAt;
        private bool shieldLearned;
        private float shieldUntil, lastBlockAt = -100f;
        private float shieldReadyAt;

        internal Vector4 LakeMistVolume { get; private set; }
        internal float LakeMistStrength => !lakeBeacon ? 0f : !lakeBeacon.completed ? 1f
            : 1f - Mathf.SmoothStep(0f, 1f, (Time.time - lakeLitAt) / 3.2f);

        private void InstallLakeTower()
        {
            if (!respawnPoint || respawnPoint.name != "Bedside respawn") return;
            var terrain = Terrain.activeTerrain;
            var kit = Resources.Load<GameObject>(ForestTowerAsset + "fort");
            if (!terrain || !kit || !Resources.Load<GameObject>(LakeAsset + "model")) return;
            if (!fortressStone) fortressStone = Resources.Load<Material>(ForestTowerAsset + "FortressStone");
            if (!fortressStone) return;
            if (!fortressTrim) fortressTrim = new Material(fortressStone) { color = new Color(.74f, .77f, .78f) };
            MeshFilter[] parts = kit.GetComponentsInChildren<MeshFilter>();
            var round = Array.Find(parts, m => m.name.EndsWith("_tower_round", StringComparison.Ordinal));
            var wall = Array.Find(parts, m => m.name.EndsWith("_wall_thick_end_01", StringComparison.Ordinal));
            if (!round || !wall) return;

            Vector3 center = ForestGround(terrain, new Vector3(1261f, 0f, 1671.5f));
            var site = new GameObject("湖岸废塔").transform;
            site.SetPositionAndRotation(center, Quaternion.LookRotation(new Vector3(-.45f, 0f, -.89f)));
            Vector3 forward = site.forward;
            Vector3 across = site.right;
            GameObject statue = PlaceProp(site, "沉钟守卫", Vector3.zero, LakeAsset,
                new Vector2(2.9f, 3.02f), ref lakeStone);
            if (!statue) return;
            lakeGuard = statue.AddComponent<LastLightLakeGuard>();
            lakeGuard.Initialize(this, terrain);
            var keep = PlaceFortressModule(site, terrain, round, "湖岸圆塔",
                new Vector3(1262f, 0f, 1663f), .46f, 23f, .46f);
            PlaceFortressModule(site, terrain, wall, "湖岸挡浪石墙",
                center - forward * 3.7f + across * 2.35f, .38f, -7f, .50f);
            PlaceFortressModule(site, terrain, wall, "湖岸西侧石墙",
                center - across * 4.6f, .35f, 115f, .45f);
            lakeBeacon = InstallSummitBeacon(site, keep, "湖岸废塔塔身", ObjectKind.LakeTowerBeacon, out lakeSummit);
            Vector3 mist = center + forward * 1.8f;
            LakeMistVolume = new Vector4(mist.x, mist.y + 2.2f, mist.z, 21f);

            var route = new GameObject("湖岸沿路冷色灯").transform;
            route.SetParent(site);
            for (int i = 0; i < LakeRoute.Length; i++)
            {
                Vector2 mark = LakeRoute[i];
                Vector2 direction = LakeRoute[Mathf.Min(i + 1, LakeRoute.Length - 1)] - LakeRoute[Mathf.Max(0, i - 1)];
                Vector2 offset = new Vector2(-direction.y, direction.x).normalized * (i % 2 == 0 ? 1.45f : -1.45f);
                Vector3 position = ForestGround(terrain, new Vector3(mark.x + offset.x, 0f, mark.y + offset.y));
                if (Physics.Raycast(position + Vector3.up * 1.75f, Vector3.down, out var ground, 1.85f, ~0,
                    QueryTriggerInteraction.Ignore) && ground.normal.y > .66f) position = ground.point;
                GameObject lamp = PlaceProp(route, "湖岸引路灯", route.InverseTransformPoint(position),
                    ForestTowerAsset + "IronBrazier/", new Vector2(.74f, .75f), ref towerLampMaterial);
                if (!lamp) continue;
                Light light = AddTowerLight(lamp.transform, BrazierFirePosition(lamp), new Color(.38f, .78f, 1f), 6.5f);
                light.enabled = true;
                light.intensity = .96f;
                CreateWardEmbers(light.transform, light.color);
            }
        }

        internal bool UseLakeTower(LastLightObject target)
        {
            if (target != lakeBeacon || !lakeGuard || !lakeGuard.Defeated || lakeBeacon.completed) return false;
            IgniteLakeTower();
            RequestProgressSave();
            Notify("习得光盾 · Q / 手柄 B");
            return true;
        }

        private void IgniteLakeTower(bool restored = false)
        {
            lakeLitAt = restored ? Time.time - 3.2f : Time.time;
            lakeBeacon.completed = shieldLearned = true;
            lakeSummit.Ignite(restored);
        }

        internal bool NearWaveSurface(out Vector3 floor)
        {
            Vector3 foot = transform.position;
            bool supported = Physics.Raycast(foot + Vector3.up * .18f, Vector3.down, out var below, .68f, ~0,
                QueryTriggerInteraction.Ignore);
            floor = supported ? below.point : foot;
            return supported && !below.transform.IsChildOf(transform);
        }

        private bool ActivateLightShield()
        {
            if (!shieldLearned || Time.time < shieldReadyAt || LightEnergy < 20f) return false;
            SpendLanternEnergy(20f);
            shieldUntil = Time.time + 1.05f;
            shieldReadyAt = Time.time + 1.7f;
            LastLightSfx.Play("prism_guard", .56f);
            StartCoroutine(ShieldGlow(false));
            return true;
        }

        private bool AbsorbWithLightShield()
        {
            if (shieldUntil <= Time.time) return false;
            shieldUntil = 0f;
            reflectedLightUntil = Time.time + 4f;
            lastBlockAt = Time.time;
            LastLightSfx.Play("prism_full", .35f, .01f);
            SetProgressNotice("光盾挡击 · 下一发灯矢免耗");
            LastLightSfx.Play("shield_block", .78f);
            StartCoroutine(ShieldGlow(true));
            return true;
        }

        private IEnumerator ShieldGlow(bool blocked)
        {
            var glow = AddTowerLight(transform, transform.position + Vector3.up * .98f,
                blocked ? new Color(.78f, .94f, 1f) : new Color(.40f, .76f, 1f), blocked ? 5.8f : 3.75f, recovery: -1f);
            glow.intensity = 0f;
            glow.enabled = true;
            if (blocked)
            {
                var flash = LastLightWorldParticles.Create(glow.transform, "光盾破散");
                LastLightWorldParticles.Burst(flash, glow.transform.position, transform.forward, true);
            }
            float duration = blocked ? 1.14f : 1.05f;
            float started = Time.time;
            while (glow && Time.time - started < duration && (blocked || shieldUntil > Time.time))
            {
                float t = (Time.time - started) / duration;
                glow.intensity = blocked ? Mathf.Lerp(2.3f, 0f, Mathf.SmoothStep(0f, 1f, t))
                    : Mathf.Sin(t * Mathf.PI) * 1.25f;
                yield return null;
            }
            if (glow) Destroy(glow.gameObject);
        }
    }
}
