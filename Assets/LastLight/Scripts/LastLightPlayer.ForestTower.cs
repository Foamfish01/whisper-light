using System;
using UnityEngine;

namespace LastLight
{
    public sealed partial class LastLightPlayer
    {
        private const string ForestTowerAsset = "LastLightEncounters/ForestTower/";
        private const float TowerFogRadius = 24f;
        private const float TowerRevealTime = 3.2f;
        private LastLightForestBoss forestBoss;
        private LastLightObject forestTowerBeacon;
        private LastLightObject forestSideLamp;
        private LastLightObject forestTrailLamp;
        private LastLightTowerFlame forestSummit;
        private Material fortressStone;
        private Material fortressTrim;
        private Material towerLampMaterial;
        private float towerLitAt;
        private float nextGuideCast;
        private bool guideLightLearned;

        internal Vector4 ForestTowerMistVolume { get; private set; }
        internal float ForestTowerMistStrength => !forestTowerBeacon ? 0f : !forestTowerBeacon.completed ? 1f
            : 1f - Mathf.SmoothStep(0f, 1f, (Time.time - towerLitAt) / TowerRevealTime);

        private void InstallForestTower(Terrain terrain)
        {
            if (!terrain || !respawnPoint || respawnPoint.name != "Bedside respawn") return;
            var kit = Resources.Load<GameObject>(ForestTowerAsset + "fort");
            var creature = Resources.Load<GameObject>(ForestTowerAsset + "Gargoyle/model");
            var stone = Resources.Load<Material>(ForestTowerAsset + "FortressStone");
            if (!kit || !creature || !stone || !Resources.Load<GameObject>(ForestTowerAsset + "IronBrazier/model")) return;
            MeshFilter[] modules = kit.GetComponentsInChildren<MeshFilter>();
            var round = Array.Find(modules, source => source.name.EndsWith("_tower_round", StringComparison.Ordinal));
            var wall = Array.Find(modules, source => source.name.EndsWith("_wall_thick_end_01", StringComparison.Ordinal));
            if (!round || !wall) return;

            Vector3 center = new Vector3(1332.91f, 0f, 1728.27f);
            if (!Walkable(terrain, center, out center)) return;
            // An optional encounter. Keep the original approach even if the woodland cache failed to spawn.
            Vector3 approach = forestWard ? forestWard.transform.position : new Vector3(1329.23f, 0f, 1708.61f);
            Vector3 forward = Vector3.ProjectOnPlane(center - approach, Vector3.up).normalized;
            Vector3 across = Vector3.Cross(Vector3.up, forward);
            var site = new GameObject("林间废塔").transform;
            site.SetPositionAndRotation(center, Quaternion.LookRotation(forward));
            fortressStone = stone;
            fortressTrim = new Material(stone) { color = new Color(.76f, .78f, .74f) };
            MeshCollider keep = PlaceFortressModule(site, terrain, round, "圆形石塔", center + forward * 9.3f - across * 4.8f, .54f, 0f, .42f);
            PlaceFortressModule(site, terrain, wall, "破墙掩体", center - across * 4.2f, .38f, 90f, .20f);
            PlaceFortressModule(site, terrain, wall, "塔边残墙", center + across * 4.7f + forward * 2f, .37f, 0f, .25f);

            forestBoss = new GameObject("缠灯兽").AddComponent<LastLightForestBoss>();
            forestBoss.transform.SetParent(site);
            forestBoss.transform.SetPositionAndRotation(ForestGround(terrain, center + forward * 1.8f),
                Quaternion.LookRotation(-forward));
            forestBoss.Initialize(this, terrain, creature, ForestTowerAsset + "Gargoyle/");

            forestTowerBeacon = InstallSummitBeacon(site, keep, "林间废塔塔身", ObjectKind.ForestTowerBeacon, out forestSummit);
            forestSideLamp = PlaceTowerLamp(site, terrain, center - forward * 3.65f + across * 3.8f,
                "废塔侧灯", ObjectKind.ForestTowerSideLamp, new Color(.55f, .85f, 1f));
            forestTrailLamp = PlaceTowerLamp(site, terrain, center + across * 9f + forward * 1.2f,
                "林间引光路灯", ObjectKind.ForestTowerSideLamp, new Color(.58f, .86f, 1f));
            ForestTowerMistVolume = new Vector4(center.x, center.y + 2.3f, center.z + 3f, TowerFogRadius);
        }

        private MeshCollider PlaceFortressModule(Transform parent, Terrain terrain, MeshFilter source, string label,
            Vector3 point, float scale, float yaw, float sunk)
        {
            Vector3 ground = ForestGround(terrain, point);
            var part = new GameObject(label);
            part.transform.SetParent(parent);
            part.transform.SetPositionAndRotation(ground, parent.rotation * Quaternion.Euler(0f, yaw, 0f)
                * source.transform.rotation);
            part.transform.localScale = source.transform.lossyScale * scale;
            var mesh = part.AddComponent<MeshFilter>();
            mesh.sharedMesh = source.sharedMesh;
            var renderer = part.AddComponent<MeshRenderer>();
            var slate = new Material[mesh.sharedMesh.subMeshCount];
            for (int i = 0; i < slate.Length; i++) slate[i] = i == 0 ? fortressStone : fortressTrim;
            renderer.sharedMaterials = slate;
            Bounds bounds = renderer.bounds;
            part.transform.position += ground - new Vector3(bounds.center.x, bounds.min.y + sunk, bounds.center.z);
            var collider = part.AddComponent<MeshCollider>();
            collider.sharedMesh = mesh.sharedMesh;
            return collider;
        }

        private LastLightObject InstallSummitBeacon(Transform site, MeshCollider keep, string label,
            ObjectKind kind, out LastLightTowerFlame flame)
        {
            Physics.SyncTransforms();
            Bounds bounds = keep.bounds;
            Vector3 summit = new Vector3(bounds.center.x, bounds.max.y, bounds.center.z);
            Vector3 origin = summit + Vector3.up * 1.5f;
            if (keep.Raycast(new Ray(origin, Vector3.down), out RaycastHit deck, 3.35f))
                summit = deck.point;
            else
            {
                bool found = false;
                for (int i = 0; i < 16; i++)
                {
                    Vector3 outward = Quaternion.Euler(0f, i * 22.5f, 0f) * -site.forward;
                    Vector3 sample = origin + outward * (Mathf.Min(bounds.extents.x, bounds.extents.z) * .86f);
                    if (!keep.Raycast(new Ray(sample, Vector3.down), out RaycastHit ledge, 2.95f) ||
                        (found && ledge.point.y < summit.y + .04f)) continue;
                    summit = ledge.point;
                    found = true;
                }
            }

            GameObject brazier = PlaceProp(site, "塔顶灯盆", site.InverseTransformPoint(summit),
                ForestTowerAsset + "IronBrazier/", new Vector2(1.24f, 1.10f), ref towerLampMaterial);
            var target = keep.gameObject.AddComponent<LastLightObject>();
            target.kind = kind;
            target.label = label;
            target.beacon = AddTowerLight(brazier ? brazier.transform : site, brazier ? BrazierFirePosition(brazier) : summit + Vector3.up * .72f,
                new Color(1f, .74f, .43f), 19f, 16f, 11f, 48f);
            flame = target.beacon.gameObject.AddComponent<LastLightTowerFlame>();
            flame.Initialize(target.beacon);
            return target;
        }

        private LastLightObject PlaceTowerLamp(Transform site, Terrain terrain, Vector3 position,
            string name, ObjectKind kind, Color lightColor)
        {
            Vector3 ground = ForestGround(terrain, position);
            var prop = PlaceProp(site, name, site.InverseTransformPoint(ground), ForestTowerAsset + "IronBrazier/",
                new Vector2(.94f, .95f), ref towerLampMaterial);
            if (!prop) return null;
            var target = prop.AddComponent<LastLightObject>();
            target.kind = kind;
            target.label = name;
            target.beacon = AddTowerLight(prop.transform, BrazierFirePosition(prop), lightColor, 8f, 4f);
            return target;
        }

        private static Vector3 BrazierFirePosition(GameObject bowl)
        {
            Vector3 position = bowl.transform.position;
            var shell = bowl.GetComponent<Collider>();
            position.y = shell ? shell.bounds.max.y + .045f : position.y + .64f;
            return position;
        }

        private Light AddTowerLight(Transform parent, Vector3 position, Color tint, float range,
            float recovery = 0f, float radius = 0f, float height = 4f)
        {
            var lamp = new GameObject("火光").AddComponent<Light>();
            lamp.transform.SetParent(parent);
            lamp.transform.position = position;
            lamp.type = LightType.Point;
            lamp.color = tint;
            lamp.range = range;
            lamp.enabled = false;
            if (recovery >= 0f) RegisterLamp(lamp, recovery, radius, height);
            return lamp;
        }

        internal static Vector3 ForestGround(Terrain terrain, Vector3 position)
        {
            position.y = terrain.SampleHeight(position) + terrain.transform.position.y;
            return position;
        }

        internal bool UseForestTowerLamp(LastLightObject lamp)
        {
            if (lamp && lamp == forestTrailLamp)
            {
                if ((!HoldingLantern && !guideLightLearned) || lamp.beacon.enabled) return false;
                BeginTowerLamp(lamp.beacon, 1.7f);
                LastLightSfx.PlayAt("fire_ignite", lamp.beacon.transform.position, .66f);
                lamp.completed = true;
                return true;
            }
            if (!forestBoss || !lamp || (lamp != forestSideLamp && lamp != forestTowerBeacon)) return false;
            if (lamp == forestSideLamp)
            {
                if (!forestBoss.Defeated && !HoldingLantern && !guideLightLearned)
                    return false;
                if (!lamp.beacon.enabled) LastLightSfx.PlayAt("fire_ignite", lamp.beacon.transform.position, .69f);
                BeginTowerLamp(lamp.beacon, 1.6f);
                forestBoss.LightFromSide();
                return true;
            }

            if (!forestBoss.Defeated || forestTowerBeacon.completed) return false;
            IgniteForestTower();
            RequestProgressSave();
            Notify("习得引光 · 对准远处灯具或敌人，按 F / 手柄 A");
            return true;
        }

        private void IgniteForestTower(bool restored = false)
        {
            towerLitAt = restored ? Time.time - TowerRevealTime : Time.time;
            forestTowerBeacon.completed = guideLightLearned = true;
            forestSummit.Ignite(restored);
        }

        private void BeginTowerLamp(Light lamp, float strength, bool restored = false)
        {
            if (!lamp || lamp.enabled) return;
            lamp.enabled = true;
            LastLightFireSound.Attach(lamp);
            CreateWardEmbers(lamp.transform,lamp.color);
            if (restored) { lamp.intensity=strength; return; }
            RequestProgressSave();
            StartCoroutine(RaiseColdFlame(lamp,strength));
        }

        private static System.Collections.IEnumerator RaiseColdFlame(Light lamp,float strength)
        {
            const float duration=1.12f;
            float start=Time.time;
            float range=lamp.range;
            Color cold=lamp.color;
            LastLightSfx.PlayAfter("prism_link",.28f,.38f,lamp.transform.position);
            while(lamp && Time.time-start<duration)
            {
                float t=(Time.time-start)/duration;
                float swell=Mathf.SmoothStep(0,1,Mathf.InverseLerp(0,.78f,t));
                float core=Mathf.Sin(Mathf.PI*Mathf.InverseLerp(.12f,1,t));
                lamp.intensity=strength*swell*(1f+.24f*core);
                lamp.range=range*Mathf.Lerp(.16f,1f,Mathf.SmoothStep(0f,1f,t));
                lamp.color=Color.Lerp(cold,Color.white,core*.76f);
                yield return null;
            }
            if (!lamp) yield break;
            lamp.intensity=strength;
            lamp.range=range;
            lamp.color=cold;
        }

        private void TryGuideLight(RaycastHit hit)
        {
            if (!guideLightLearned || Time.time < nextGuideCast || LightEnergy < 12f) return;
            var lamp = hit.collider.GetComponentInParent<LastLightObject>();
            if (lamp && lamp.kind==ObjectKind.Wick) { WarmWick(lamp); return; }
            var enemy = hit.collider.GetComponentInParent<LastLightWisp>();
            if (lamp && (lamp == forestSideLamp || lamp == forestTrailLamp) && !lamp.beacon.enabled)
            {
                if (!UseForestTowerLamp(lamp)) return;
                RequestProgressSave();
            }
            else if (enemy && !enemy.Defeated) enemy.RevealByLight();
            else if (hit.collider.TryGetComponent<LastLightDrift>(out var drift) && drift.Alive)
                drift.Dazzle();
            else if (hit.collider.TryGetComponent<LastLightDuskGuardian>(out var spirit) && !spirit.Defeated)
                spirit.Illuminate();
            else if (hit.collider.TryGetComponent<LastLightShellback>(out var shell) && shell.ExposeByGuideLight()) { }
            else if (hit.collider.TryGetComponent<LastLightAngler>(out var angler) && !angler.Defeated)
                angler.ExposeByGuideLight();
            else if (hit.collider.TryGetComponent<LastLightLakeGuard>(out var guard) && !guard.Defeated)
                guard.ExposeByGuideLight();
            else return;

            SpendLanternEnergy(12f);
            LastLightSfx.Play("prism_launch", .42f, .01f);
            LastLightSfx.PlayAfter("prism_trail", .03f, .33f);
            LastLightSfx.PlayAfter("prism_link", .10f, .36f, hit.point);
            DrawLanternBolt(viewMotion.position, viewMotion.forward, hit.point, hit.normal, false, true, true);
            nextGuideCast = Time.time + .65f;
        }
    }
}
