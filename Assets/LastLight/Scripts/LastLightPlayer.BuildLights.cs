using System;
using System.Collections.Generic;
using UnityEngine;

namespace LastLight
{
    public sealed partial class LastLightPlayer
    {
        internal const int BuildLimit = 64;
        private const int LightMapSize = 1024;

        internal struct LampRecipe
        {
            internal Supply item;
            internal string label;
            internal int wood, stone, glow;
            internal float radius;

            internal LampRecipe(Supply item, string label, int wood, int stone, int glow, float radius)
            {
                this.item = item; this.label = label;
                this.wood = wood; this.stone = stone; this.glow = glow; this.radius = radius;
            }
        }

        internal static readonly LampRecipe[] LampRecipes =
        {
            new LampRecipe(Supply.CampfireKit, "篝火", 2, 1, 1, 11f),
            new LampRecipe(Supply.HangingLampKit, "挂灯", 1, 0, 1, 8f),
            new LampRecipe(Supply.BeaconKit, "石灯塔", 3, 5, 2, 25f),
        };

        [Serializable]
        private struct BuiltLightState
        {
            public Supply item;
            public Vector3 position, normal;
            public bool bound;
            public bool fromPalette;
        }

        private sealed class BuiltLight
        {
            internal BuiltLightState state;
            internal GameObject root;
        }

        private readonly List<BuiltLight> builtLights = new List<BuiltLight>();
        private Material builtHangingMaterial;
        private Texture2D builtLightMap;
        private byte[] builtLightPixels;
        internal Texture2D BuiltLightMap => builtLightMap;
        internal bool GlowCraftUnlocked => forestWard && forestWard.completed;
        internal string LampCarryHint => IsLampKit(Inventory.MainHand)
            ? LampRecipes[(int)Inventory.MainHand - (int)Supply.CampfireKit].label : null;

        private static bool IsLampKit(Supply item) => item >= Supply.CampfireKit && item <= Supply.BeaconKit;

        // Only a permanent hearth can be a workshop. The portable beacon is a route stop.
        internal bool AtWorkshop(LastLightObject node)
        {
            if (!node || !node.isActiveAndEnabled) return false;
            bool Near(LastLightObject fixture) => fixture && fixture.isActiveAndEnabled &&
                (fixture.transform.position-transform.position).sqrMagnitude <= 5f*5f;
            if (node.kind==ObjectKind.Bed) return Near(node);
            if(node.kind==ObjectKind.PatrolBrazier)
            {
                var site=FindPatrol(node);
                return site?.court!=null && DuskComplete(WatchJob(site)) &&
                    (Near(site.brazier) || Near(site.court.desk));
            }
            foreach(var h in havens)
                if (h.Lit && h.seat==node) return Near(h.seat) || Near(h.fire);
            return false;
        }

        internal bool CraftLamp(int index)
        {
            if (!ui || !AtWorkshop(ui.WorkshopSource)) return false;
            if (index == LampRecipes.Length)
                return GlowCraftUnlocked && Inventory.TryCraft(Supply.GlowShard, 1, 2, 0);
            if (index < 0 || index >= LampRecipes.Length) return false;
            var recipe = LampRecipes[index];
            return Inventory.TryCraft(recipe.item, recipe.wood, recipe.stone, recipe.glow);
        }

        private bool TryPlaceFromHand()
        {
            Supply item = Inventory.MainHand;
            if (!IsLampKit(item)) return false;
            int count = Physics.RaycastNonAlloc(viewMotion.position, viewMotion.forward, aimHits, 4.5f,
                ~0, QueryTriggerInteraction.Ignore);
            RaycastHit nearest = default;
            float distance = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                if (aimHits[i].distance >= distance || aimHits[i].collider.transform.IsChildOf(transform)) continue;
                nearest = aimHits[i];
                distance = nearest.distance;
            }
            if (nearest.collider && nearest.collider.GetComponentInParent<LastLightObject>()) return false;

            if (!DebugMode && builtLights.Count >= BuildLimit) { SetProgressNotice("已达 64 盏，可回收旧灯"); return true; }
            if (!TryResolveLampSite(item, nearest, out var site))
            {
                SetProgressNotice(item == Supply.HangingLampKit ? "对准树干或岩壁挂灯" : "对准平坦空地放置");
                return true;
            }

            site.fromPalette = DebugMode;
            if (SpawnBuiltLight(site) && Inventory.ConsumeSelected(item))
            {
                RebuildLightMap();
                RequestProgressSave();
                LastLightSfx.PlayAt(item == Supply.BeaconKit ? "build_stone" : "build_wood", site.position, .63f);
                LastLightSfx.PlayAt(item == Supply.HangingLampKit ? "equip_lantern" : "fire_ignite", site.position, .75f);
                SetProgressNotice("灯已点亮");
            }
            return true;
        }

        private bool TryResolveLampSite(Supply item, RaycastHit hit, out BuiltLightState site)
        {
            site = default;
            var terrain = Terrain.activeTerrain;
            if (!terrain || !hit.collider || !IsLampKit(item) || hit.collider.GetComponentInParent<LastLightActionTarget>())
                return false;
            float reach = item == Supply.BeaconKit ? 1.79f : .42f;
            if (item == Supply.HangingLampKit)
            {
                if (Mathf.Abs(hit.normal.y) > .5f || !IsNaturalLampSupport(hit.collider)) return false;
                if (Physics.CheckSphere(hit.point + hit.normal * .41f, .18f, ~0, QueryTriggerInteraction.Ignore)) return false;
            }
            else
            {
                if (!(hit.collider is TerrainCollider) || hit.normal.y < (item == Supply.BeaconKit ? .95f : .82f)) return false;
                if (Physics.CheckSphere(hit.point + Vector3.up * (reach + .12f), reach, ~0, QueryTriggerInteraction.Ignore)) return false;
                if (item == Supply.BeaconKit)
                    for (int i = 0; i < 4; i++)
                    {
                        Vector3 rim = hit.point + Quaternion.Euler(0f, i * 90f, 0f) * Vector3.forward * reach;
                        if (Mathf.Abs(ForestGround(terrain, rim).y - hit.point.y) > .25f) return false;
                    }
            }

            foreach (var lamp in builtLights)
                if ((lamp.state.position - hit.point).sqrMagnitude < Mathf.Pow(reach + .92f, 2f)) return false;
            site = new BuiltLightState { item = item, position = hit.point, normal = hit.normal };
            return true;
        }

        private static bool IsNaturalLampSupport(Collider surface)
        {
            if (surface is TerrainCollider) return true;
            for (Transform node = surface.transform; node; node = node.parent)
            {
                string name = node.name.ToLowerInvariant();
                if (name.Contains("tree") || name.Contains("pine") || name.Contains("fir_") ||
                    name.Contains("rock") || name.Contains("boulder") || name.Contains("trunk") ||
                    name.Contains("树") || name.Contains("岩")) return true;
            }
            return false;
        }

        internal bool RecoverBuiltLight(LastLightObject target)
        {
            int index = builtLights.FindIndex(light => light.root == target.gameObject);
            if (index < 0) return false;
            var light = builtLights[index];
            if (!light.state.fromPalette && !Inventory.TryAdd(light.state.item, 1)) { SetProgressNotice("背包已满"); return false; }
            if (boundLight == target) boundLight = null;
            builtLights.RemoveAt(index);
            LastLightSfx.PlayAt(light.state.item == Supply.HangingLampKit ? "latch" : "fire_quench",
                light.root.transform.position, .56f);
            light.root.SetActive(false);
            Destroy(light.root);
            RebuildLightMap();
            RequestProgressSave();
            return true;
        }

        private bool SpawnBuiltLight(BuiltLightState state)
        {
            var recipe = LampRecipes[(int)state.item - (int)Supply.CampfireKit];
            var root = new GameObject(recipe.label);
            root.transform.position = state.position;
            GameObject model;
            bool hanging = state.item == Supply.HangingLampKit;
            Vector3 basePosition = hanging ? state.normal * .19f - Vector3.up * .36f : Vector3.zero;
            if (state.item == Supply.BeaconKit)
            {
                var source = Resources.Load<GameObject>(ForestTowerAsset + "fort");
                MeshFilter round = source ? Array.Find(source.GetComponentsInChildren<MeshFilter>(),
                    part => part.name.EndsWith("_tower_round", StringComparison.Ordinal)) : null;
                if (!round || !Terrain.activeTerrain || !fortressStone)
                {
                    Destroy(root);
                    return false;
                }
                // Match the tower mesh to the ground footprint used by placement.
                Vector3 extents = round.sharedMesh.bounds.extents;
                Vector3 alongX = round.transform.TransformVector(Vector3.right * extents.x);
                Vector3 alongY = round.transform.TransformVector(Vector3.up * extents.y);
                Vector3 alongZ = round.transform.TransformVector(Vector3.forward * extents.z);
                float radius = Mathf.Max(
                    Mathf.Abs(alongX.x) + Mathf.Abs(alongY.x) + Mathf.Abs(alongZ.x),
                    Mathf.Abs(alongX.z) + Mathf.Abs(alongY.z) + Mathf.Abs(alongZ.z));
                var tower = PlaceFortressModule(root.transform, Terrain.activeTerrain, round, "石砌灯座",
                    state.position, 1.72f / Mathf.Max(radius, .01f), 0f, .18f);
                Physics.SyncTransforms();
                Bounds towerBounds = tower.bounds;
                var aboveTower = new Vector3(towerBounds.center.x, towerBounds.max.y + .3f, towerBounds.center.z);
                if (tower.Raycast(new Ray(aboveTower, Vector3.down), out RaycastHit deck, 1.40f))
                    basePosition = root.transform.InverseTransformPoint(deck.point) - Vector3.up * .045f;
                else basePosition.y = towerBounds.max.y - state.position.y - .24f;
            }

            if (hanging)
            {
                model = PlaceProp(root.transform, "铜挂灯", basePosition, "LastLightEquipment/lantern/",
                    new Vector2(.43f, .48f), ref builtHangingMaterial);
                if (model)
                {
                    model.transform.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(state.normal, Vector3.up));
                    var emission = Resources.Load<Texture2D>("LastLightEquipment/lantern/glass-emission");
                    if (builtHangingMaterial && emission)
                    {
                        builtHangingMaterial.SetTexture("_EmissionMap", emission);
                        builtHangingMaterial.SetColor("_EmissionColor", new Color(1f, .67f, .32f) * 1.9f);
                        builtHangingMaterial.EnableKeyword("_EMISSION");
                    }
                }
            }
            else model = PlaceProp(root.transform, "铸铁火盆", basePosition, ForestTowerAsset + "IronBrazier/",
                state.item == Supply.BeaconKit ? new Vector2(1.20f, .85f) : new Vector2(.96f, .78f), ref towerLampMaterial);

            if (!model) { Destroy(root); return false; }
            var body = root.AddComponent<LastLightObject>();
            body.kind = state.item==Supply.BeaconKit ? ObjectKind.WayBeacon : ObjectKind.BuiltLamp;
            body.label = state.item==Supply.BeaconKit ? $"辉光塔 · {Mathf.RoundToInt(state.position.x)} / {Mathf.RoundToInt(state.position.z)}" : recipe.label;
            Vector3 flame = hanging ? model.transform.position + Vector3.up * .26f : BrazierFirePosition(model);
            Light light = AddTowerLight(root.transform, flame, hanging ? new Color(1f, .80f, .48f) : new Color(1f, .65f, .30f),
                state.item == Supply.BeaconKit ? 16f : hanging ? 6.5f : 8f,
                state.item == Supply.BeaconKit ? 13f : hanging ? 6f : 8f, Mathf.Min(8f, recipe.radius * .6f),
                state.item == Supply.BeaconKit ? 12f : 4f);
            body.beacon = light;
            light.enabled = true;
            light.renderMode = LightRenderMode.Auto;
            light.intensity = state.item == Supply.BeaconKit ? 1.75f : .95f;
            if (hanging) CreateWardEmbers(light.transform, light.color);
            else
            {
                var fire = light.gameObject.AddComponent<LastLightTowerFlame>();
                fire.Initialize(light, light.intensity);
                fire.Ignite(restored: true);
            }
            builtLights.Add(new BuiltLight { state = state, root = root });
            return true;
        }

        // The save format accepts 64 lights. Additional debugging placements are preview-only.
        private BuiltLightState[] CaptureBuiltLights()
        {
            var saved = new BuiltLightState[Mathf.Min(BuildLimit, builtLights.Count)];
            for (int i = 0; i < saved.Length; i++)
            {
                var lamp = builtLights[i];
                saved[i] = lamp.state;
                saved[i].bound = boundLight && lamp.root == boundLight.gameObject;
            }
            return saved;
        }

        private void EndLightPreview()
        {
            if (builtLights.Count <= BuildLimit) return;
            for (int i = builtLights.Count - 1; i >= BuildLimit; --i)
            {
                var root = builtLights[i].root;
                if (boundLight && boundLight.gameObject == root) boundLight = null;
                root.SetActive(false);
                Destroy(root);
                builtLights.RemoveAt(i);
            }
            RebuildLightMap();
        }

        private static bool ValidBuiltLights(BuiltLightState[] saved)
        {
            if (saved == null) return true;
            if (saved.Length > BuildLimit) return false;
            foreach (var light in saved)
            {
                float positionCheck = light.position.sqrMagnitude;
                if (!IsLampKit(light.item) || !(positionCheck >= 0f && positionCheck < 1e9f) ||
                    !(light.normal.sqrMagnitude > .7f && light.normal.sqrMagnitude < 1.3f)) return false;
            }
            return true;
        }

        private void RestoreBuiltLights(BuiltLightState[] saved)
        {
            if (saved != null) foreach (var light in saved) SpawnBuiltLight(light);
            RebuildLightMap();
        }

        private void RebuildLightMap()
        {
            if (!builtLightMap && builtLights.Count==0 && LitHomes==0 && warmWicks==0 && !windowSolved && !System.Array.Exists(posts,s=>s.visited)) return;
            var terrain = Terrain.activeTerrain;
            if (!terrain) return;
            if (!builtLightMap)
            {
                builtLightPixels = new byte[LightMapSize * LightMapSize];
                builtLightMap = new Texture2D(LightMapSize, LightMapSize, TextureFormat.R8, false, true)
                {
                    name = "Last Light built-lamp coverage",
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp,
                };
            }
            Array.Clear(builtLightPixels, 0, builtLightPixels.Length);
            Vector3 origin = terrain.transform.position;
            Vector3 size = terrain.terrainData.size;
            float dx = size.x / LightMapSize, dz = size.z / LightMapSize;
            foreach (var light in builtLights)
                Paint(light.state.position,LampRecipes[(int)light.state.item - (int)Supply.CampfireKit].radius);
            foreach(var s in posts)if(s.visited)Paint(s.at,23f);
            foreach (var h in havens) if(h.Lit) Paint(h.at,22f);
            foreach(var w in wicks) if(w!=transferring && w.node && w.node.completed) Paint(w.node.transform.position,13f);
            if (windowSolved && windowDesk && windowClock)
            {
                Paint(windowDesk.transform.position,11f);
                Paint(windowClock.transform.position,11f);
                foreach(var l in postLamps) if(l.path && l.light) Paint(l.Center,9f);
            }
            void Paint(Vector3 where,float radius)
            {
                float x = where.x - origin.x, z = where.z - origin.z;
                int x0 = Mathf.Max(0, Mathf.FloorToInt((x - radius) / dx));
                int x1 = Mathf.Min(LightMapSize - 1, Mathf.CeilToInt((x + radius) / dx));
                int z0 = Mathf.Max(0, Mathf.FloorToInt((z - radius) / dz));
                int z1 = Mathf.Min(LightMapSize - 1, Mathf.CeilToInt((z + radius) / dz));
                for (int row = z0; row <= z1; row++)
                for (int col = x0; col <= x1; col++)
                {
                    float ox = (col + .5f) * dx - x, oz = (row + .5f) * dz - z;
                    float edge = Mathf.InverseLerp(radius * .58f, radius, Mathf.Sqrt(ox * ox + oz * oz));
                    int index = row * LightMapSize + col;
                    byte lightValue = (byte)Mathf.RoundToInt((1 - Mathf.SmoothStep(0, 1, edge)) * 255);
                    if (lightValue > builtLightPixels[index]) builtLightPixels[index] = lightValue;
                }
            }
            builtLightMap.SetPixelData(builtLightPixels, 0);
            builtLightMap.Apply(false, false);
        }
    }
}
