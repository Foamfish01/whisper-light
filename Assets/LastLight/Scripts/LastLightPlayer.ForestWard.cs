using System.Collections;
using UnityEngine;

namespace LastLight
{
    public sealed partial class LastLightPlayer
    {
        private const string ForestWardAsset = "LastLightEncounters/ForestWard/";
        private const float ForestClearingRadius = 17f;
        private const float ForestRevealSeconds = 1.65f;
        private static readonly float[] WardDistances = { 23f, 27f, 31f, 36f };
        private static readonly float[] WardAngles = { 0f, 25f, -25f, 50f, -50f, 75f, -75f };
        private LastLightObject forestWard;
        private Material wardMaterial;
        private float wardLitAt;

        internal Vector4 WardMistVolume
        {
            get
            {
                if (!forestWard) return Vector4.zero;
                Vector3 p = forestWard.transform.position + Vector3.up * 1.7f;
                return new Vector4(p.x, p.y, p.z, ForestClearingRadius);
            }
        }

        internal float WardMistStrength => !forestWard ? 0f : !forestWard.completed ? 1f
            : 1f - Mathf.SmoothStep(0f, 1f, (Time.time - wardLitAt) / ForestRevealSeconds);

        internal Vector4 ForestFogClear
        {
            get
            {
                if (!forestWard || !forestWard.completed) return Vector4.zero;
                Vector3 position = forestWard.transform.position;
                float reveal = Mathf.SmoothStep(0f, 1f, (Time.time - wardLitAt) / ForestRevealSeconds);
                return new Vector4(position.x, position.y + 1f, position.z, ForestClearingRadius * reveal);
            }
        }

        private void InstallForestWard(Terrain terrain, Transform site, Vector3 towerCenter)
        {
            Vector3 direction = Vector3.ProjectOnPlane(site.position - towerCenter, Vector3.up).normalized;
            foreach (float angle in WardAngles)
            {
                Vector3 route = Quaternion.Euler(0f, angle, 0f) * direction;
                foreach (float distance in WardDistances)
                {
                    if (!Walkable(terrain, site.position + route * (distance * .46f), out _) ||
                        !Walkable(terrain, site.position + route * (distance * .72f), out _) ||
                        !Walkable(terrain, site.position + route * distance, out Vector3 location)) continue;

                    GameObject prop = PlaceProp(site, "林路结界火盆", site.InverseTransformPoint(location),
                        ForestWardAsset, new Vector2(1.23f, .53f), ref wardMaterial);
                    if (!prop) return;
                    forestWard = prop.AddComponent<LastLightObject>();
                    forestWard.kind = ObjectKind.ForestWard;
                    forestWard.label = "林路结界火盆";

                    var flame = new GameObject("Ward flame");
                    flame.transform.SetParent(prop.transform, false);
                    flame.transform.localPosition = Vector3.up * .47f;
                    Light glow = flame.AddComponent<Light>();
                    glow.type = LightType.Point;
                    glow.color = new Color(1f, .66f, .36f);
                    glow.range = 8.5f;
                    glow.intensity = 0f;
                    glow.enabled = false;
                    forestWard.beacon = glow;
                    RegisterLamp(glow, 9f);
                    return;
                }
            }
        }

        internal bool LightForestWard(LastLightObject ward)
        {
            if (ward != forestWard || forestWard.completed ||
                (Inventory.MainHand != Supply.Lantern && Inventory.Offhand != Supply.Lantern)) return false;

            IgniteForestWard();
            return true;
        }

        private void IgniteForestWard(bool restored = false)
        {
            forestWard.completed = true;
            RefreshWoodlandLife();
            wardLitAt = restored ? Time.time - ForestRevealSeconds : Time.time;
            Light glow = forestWard.beacon;
            glow.enabled = true;
            LastLightFireSound.Attach(glow);
            if (!restored)
            {
                LastLightSfx.PlayAt("fire_ignite", glow.transform.position, .82f);
                ParticleSystem sparks = LastLightWorldParticles.Create(glow.transform, "Ward ignition");
                LastLightWorldParticles.Burst(sparks, glow.transform.position, Vector3.up, true);
            }
            CreateWardEmbers(glow.transform);
            if (restored) glow.intensity = 1.5f;
            else StartCoroutine(RevealWard(glow));
        }

        private static void CreateWardEmbers(Transform flame, Color? tint = null)
        {
            ParticleSystem embers = LastLightWorldParticles.Create(flame, "Ward embers");
            if (!embers) return;
            var main = embers.main;
            main.loop = true;
            main.gravityModifier = -.075f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(.40f, 1.15f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(.32f, .75f);
            main.startSize = new ParticleSystem.MinMaxCurve(.038f, .105f);
            main.startColor = new ParticleSystem.MinMaxGradient(tint ?? new Color(1f, .47f, .14f),
                tint.HasValue ? Color.Lerp(tint.Value, Color.white, .42f) : new Color(1f, .78f, .41f));
            var shape = embers.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.radius = .15f;
            shape.angle = 17f;
            shape.rotation = new Vector3(-90f, 0f, 0f);
            var emission = embers.emission;
            emission.enabled = true;
            emission.rateOverTime = tint.HasValue ? 5f : 13f;
            embers.Play();
        }

        private IEnumerator RevealWard(Light glow)
        {
            while (glow && Time.time < wardLitAt + ForestRevealSeconds)
            {
                glow.intensity = 1.5f * Mathf.SmoothStep(0f, 1f, (Time.time - wardLitAt) / ForestRevealSeconds);
                yield return null;
            }
            if (glow) glow.intensity = 1.5f;
        }

        internal void GetMissionGuide(out string completed, out string destination)
        {
            var guide = GetNavigationGuide();
            completed = guide.completed;
            destination = guide.destination;
        }

        internal (string completed, string destination, Transform target, string landmark) GetNavigationGuide()
        {
            return !followMain && TryPatrolGuide(out var side) ? side : MainJourney();
        }

        internal (string completed, string destination, Transform target, string landmark) MainJourney()
        {
            if (towerLit) return ("灯塔已点亮", "探索雾谷", null, null);
            if (!forestCache) return ("已从营地出发", objective, null, null);

            if (Daybreak) return ("长夜已尽", "重访山谷", null, null);
            if (!FinaleReady) return RemainingCommissions();
            return ("巡灯委托已结清", Dueling ? (sunbird.Vulnerable ? "露心 · 蓄光反击" : sunbird.Intent+" · 留意火纹")
                : "到初始塔西北坡迎战凤凰", sunbird ? sunbird.transform : respawnPoint, "烬天 · 火凤凰");
        }
    }
}
