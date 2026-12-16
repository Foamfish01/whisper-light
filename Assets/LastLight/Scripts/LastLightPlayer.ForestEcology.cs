using System.Collections.Generic;
using UnityEngine;

namespace LastLight
{
    public sealed partial class LastLightPlayer
    {
        private const float HabitatCellSize = 16f;
        private const float HabitatRange = 35f;
        private const int HabitatLimit = 24;

        private enum Wildlife { Butterfly, Spirit, Jellyfish }
        private static readonly int[] WildlifeLimits = { 6, 3, 2 };
        private readonly int[] activeWildlife = new int[WildlifeLimits.Length];

        private sealed class Habitat
        {
            internal Transform root;
            internal ParticleSystem lights;
            internal LastLightForestDrifter drifter;
            internal Wildlife wildlife;
            internal float phase;
        }

        private Transform forestEcology;
        private Terrain ecologyTerrain;
        private Material jellyBell, jellyTentacles;
        private float nextEcologyRefresh;
        private Vector3 lastEcologySample = new Vector3(float.PositiveInfinity, 0f, 0f);
        private readonly Dictionary<Vector2Int, Habitat> habitats = new Dictionary<Vector2Int, Habitat>();
        private readonly Stack<Habitat> freeHabitats = new Stack<Habitat>();
        private readonly List<Vector2Int> outOfRange = new List<Vector2Int>();
        private readonly Stack<LastLightForestDrifter>[] freeWildlife =
        {
            new Stack<LastLightForestDrifter>(), new Stack<LastLightForestDrifter>(), new Stack<LastLightForestDrifter>(),
        };

        private float originalTreeRange, originalDetailRange, nextVisibility;
        private bool rangesBound;

        private void RefreshVisibility()
        {
            if (!ecologyTerrain || !rangesBound || Time.unscaledTime < nextVisibility) return;
            nextVisibility = Time.unscaledTime + .45f;
            float above = head.position.y-ForestGround(ecologyTerrain,head.position).y;
            // Preserve the authored distant silhouette from the lookout.
            bool vista = above > 9f || !lanternFog;
            float trees = vista ? originalTreeRange : Mathf.Min(540f,originalTreeRange);
            float details = vista ? originalDetailRange : Mathf.Min(53f,originalDetailRange);
            if (!Mathf.Approximately(ecologyTerrain.treeDistance,trees)) ecologyTerrain.treeDistance = trees;
            if (!Mathf.Approximately(ecologyTerrain.detailObjectDistance,details)) ecologyTerrain.detailObjectDistance = details;
        }

        private void RestoreVisibility()
        {
            if (!rangesBound || !ecologyTerrain) return;
            ecologyTerrain.treeDistance = originalTreeRange;
            ecologyTerrain.detailObjectDistance = originalDetailRange;
        }

        // Some imports of the lookout scene resolve the entire "Rocks" prefab group at
        // one transform. Never discard authored transforms or disable physics/LOD groups.
        // A corrected import with distinct transforms passes through unchanged.
        private static void SkipOverlappingRockDraws()
        {
            var rocks = GameObject.Find("Rocks");
            if (!rocks || rocks.transform.parent || rocks.transform.childCount < 2) return;
            var drawn = new Dictionary<(Matrix4x4, Mesh), (LODGroup group, LOD[] levels)>();
            foreach (var group in rocks.GetComponentsInChildren<LODGroup>())
            {
                if (!group.enabled) continue;
                var levels = group.GetLODs();
                if (levels.Length == 0 || levels[0].renderers.Length != 1) continue;
                var first = levels[0].renderers[0];
                if (!first || !first.TryGetComponent<MeshFilter>(out var filter) || !filter.sharedMesh) continue;
                var key = (group.transform.localToWorldMatrix, filter.sharedMesh);
                if (!drawn.TryGetValue(key, out var kept))
                {
                    drawn.Add(key, (group, levels));
                    continue;
                }
                if (kept.group.size != group.size || !kept.group.localReferencePoint.Equals(group.localReferencePoint) ||
                    kept.group.fadeMode != group.fadeMode || kept.group.animateCrossFading != group.animateCrossFading ||
                    !SameRockLevels(kept.levels, levels)) continue;

                foreach (var level in levels) level.renderers[0].forceRenderingOff = true;
            }
        }

        private static bool SameRockLevels(LOD[] a, LOD[] b)
        {
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++)
            {
                if (a[i].screenRelativeTransitionHeight != b[i].screenRelativeTransitionHeight ||
                    a[i].fadeTransitionWidth != b[i].fadeTransitionWidth ||
                    a[i].renderers.Length != 1 || b[i].renderers.Length != 1) return false;
                Renderer left = a[i].renderers[0], right = b[i].renderers[0];
                if (!(left is MeshRenderer) || !(right is MeshRenderer) || left == right ||
                    !left.enabled || !right.enabled || !left.gameObject.activeInHierarchy || left.forceRenderingOff ||
                    left.HasPropertyBlock() || right.HasPropertyBlock() || left.gameObject.layer != right.gameObject.layer ||
                    !left.localToWorldMatrix.Equals(right.localToWorldMatrix) || left.lightmapIndex != right.lightmapIndex ||
                    !left.lightmapScaleOffset.Equals(right.lightmapScaleOffset) || left.shadowCastingMode != right.shadowCastingMode ||
                    left.receiveShadows != right.receiveShadows || !left.sharedMaterial || left.sharedMaterial != right.sharedMaterial ||
                    left.sharedMaterial.renderQueue > 2500 || left.sharedMaterials.Length != 1 || right.sharedMaterials.Length != 1 ||
                    !left.TryGetComponent<MeshFilter>(out var f) || !right.TryGetComponent<MeshFilter>(out var g) ||
                    !f.sharedMesh || f.sharedMesh != g.sharedMesh) return false;
            }
            return true;
        }

        private void InstallForestEcology()
        {
            ecologyTerrain = Terrain.activeTerrain;
            if (!ecologyTerrain) return;
            SkipOverlappingRockDraws();
            originalTreeRange = ecologyTerrain.treeDistance;
            originalDetailRange = ecologyTerrain.detailObjectDistance;
            rangesBound = true;
            forestEcology = new GameObject("山谷生态").transform;
            forestEcology.SetParent(transform.parent, false);

            if (pierDeck)
            {
                Vector3 position = ForestGround(ecologyTerrain, new Vector3(1268.3f, 0f, 1649.8f));
                MakeWildlife(Wildlife.Jellyfish, position, 2.13f, "浅湾浮光水母", 1.22f);
            }
        }

        private void RefreshForestEcology()
        {
            if (!forestEcology || Time.unscaledTime < nextEcologyRefresh) return;
            nextEcologyRefresh = Time.unscaledTime + .24f;
            Vector3 viewer = head.position;
            viewer.y = 0f;
            if ((viewer - lastEcologySample).sqrMagnitude < 3f * 3f) return;
            lastEcologySample = viewer;

            outOfRange.Clear();
            foreach (var pair in habitats)
            {
                if (HabitatDistance(viewer, pair.Value.root.position) <= HabitatRange + 3f) continue;
                if (pair.Value.drifter) ReleaseWildlife(pair.Value);
                pair.Value.lights.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                pair.Value.root.gameObject.SetActive(false);
                freeHabitats.Push(pair.Value);
                outOfRange.Add(pair.Key);
            }
            foreach (var cell in outOfRange) habitats.Remove(cell);

            int cx = Mathf.FloorToInt(viewer.x / HabitatCellSize);
            int cz = Mathf.FloorToInt(viewer.z / HabitatCellSize);
            for (int ring = 0; ring <= 3; ring++)
            for (int z = -ring; z <= ring; z++)
            for (int x = -ring; x <= ring; x++)
            {
                if (Mathf.Max(Mathf.Abs(x), Mathf.Abs(z)) != ring) continue;
                Vector2Int cell = new Vector2Int(cx + x, cz + z);
                uint seed = HabitatSeed(cell);
                if (!habitats.TryGetValue(cell, out Habitat patch))
                {
                    if (habitats.Count >= HabitatLimit || !FindHabitatSite(cell, seed, viewer, out Vector3 point))
                        continue;
                    patch = AcquireHabitat(point, seed);
                    if (patch == null) continue;
                    habitats.Add(cell, patch);
                }

                if (!patch.drifter && HabitatDistance(viewer, patch.root.position) < 26f)
                    PopulateHabitat(patch);
            }
        }

        private bool FindHabitatSite(Vector2Int cell, uint seed, Vector3 viewer, out Vector3 point)
        {
            Vector3 origin = ecologyTerrain.transform.position;
            TerrainData data = ecologyTerrain.terrainData;
            for (int attempt = 0; attempt < 3; attempt++, seed = unchecked(seed * 1664525u + 1013904223u))
            {
                float x = (cell.x + .20f + (seed & 255) * (.60f / 255)) * HabitatCellSize;
                float z = (cell.y + .20f + (seed >> 8 & 255) * (.60f / 255)) * HabitatCellSize;
                point = new Vector3(x, 0f, z);
                if (HabitatDistance(viewer, point) > HabitatRange) continue;
                float u = (x - origin.x) / data.size.x;
                float v = (z - origin.z) / data.size.z;
                if (u <= 0f || u >= 1f || v <= 0f || v >= 1f || data.GetSteepness(u, v) > 51f) continue;
                point = ForestGround(ecologyTerrain, point);
                if (!Physics.CheckSphere(point + Vector3.up * 1.45f, .63f, ~0, QueryTriggerInteraction.Ignore))
                    return true;
            }
            point = default;
            return false;
        }

        private Habitat AcquireHabitat(Vector3 position, uint seed)
        {
            Habitat patch;
            if (freeHabitats.Count != 0) patch = freeHabitats.Pop();
            else
            {
                var root = new GameObject("萤火栖地").transform;
                root.SetParent(forestEcology, false);
                ParticleSystem lights = AddWoodlandMotes(root);
                if (!lights) { Destroy(root.gameObject); return null; }
                lights.transform.localPosition = Vector3.up * 1.65f;
                var main = lights.main;
                main.maxParticles = 24;
                main.cullingMode = ParticleSystemCullingMode.Pause;
                main.startSize = new ParticleSystem.MinMaxCurve(.115f, .235f);
                var shape = lights.shape;
                shape.radius = 3.05f;
                shape.scale = new Vector3(1f, .38f, 1f);
                var noise = lights.noise;
                noise.enabled = true;
                noise.strength = .17f;
                noise.frequency = .61f;
                noise.scrollSpeed = .29f;
                patch = new Habitat { root = root, lights = lights };
            }
            patch.root.position = position;
            patch.root.gameObject.SetActive(true);
            var emission = patch.lights.emission;
            emission.rateOverTime = 3.55f + ((seed >> 16) & 255) * (1.65f / 255f);
            patch.lights.Simulate(3f, false, true, false);
            patch.lights.Play();
            int kind = (int)(seed % 9);
            patch.wildlife = kind <= 1 ? Wildlife.Jellyfish : kind <= 4 ? Wildlife.Spirit : Wildlife.Butterfly;
            patch.phase = (seed >> 10 & 255) / 25f;
            return patch;
        }

        private void PopulateHabitat(Habitat patch)
        {
            int kind = (int)patch.wildlife;
            if (activeWildlife[kind] >= WildlifeLimits[kind]) return;
            if (freeWildlife[kind].Count != 0)
            {
                patch.drifter = freeWildlife[kind].Pop();
                patch.drifter.Relocate(patch.root.position, patch.phase);
                patch.drifter.gameObject.SetActive(true);
            }
            else
            {
                string name = patch.wildlife == Wildlife.Jellyfish ? "林野浮光水母"
                    : patch.wildlife == Wildlife.Spirit ? "林野萤灯精灵" : "林野蓝蝶";
                float size = patch.wildlife == Wildlife.Jellyfish ? .94f : patch.wildlife == Wildlife.Spirit ? .34f : .25f;
                patch.drifter = MakeWildlife(patch.wildlife, patch.root.position, patch.phase, name, size);
            }
            if (patch.drifter) activeWildlife[kind]++;
        }

        private void ReleaseWildlife(Habitat patch)
        {
            int kind = (int)patch.wildlife;
            patch.drifter.gameObject.SetActive(false);
            freeWildlife[kind].Push(patch.drifter);
            patch.drifter = null;
            activeWildlife[kind]--;
        }

        private LastLightForestDrifter MakeWildlife(Wildlife wildlife, Vector3 location, float phase, string label, float size)
        {
            bool jelly = wildlife == Wildlife.Jellyfish;
            bool spirit = wildlife == Wildlife.Spirit;
            string path = ForestLifeAssets + (jelly ? "Jellyfish/" : spirit ? "Spirit/" : "Butterfly/");
            var prefab = Resources.Load<GameObject>(path + "model");
            var clip = Resources.Load<AnimationClip>(path + "motion");
            if (!prefab || !clip) return null;

            if (jelly && !jellyBell)
            {
                var shader = Resources.Load<Shader>("LastLightForestJelly");
                if (!shader || !shader.isSupported) return null;
                jellyBell = new Material(shader);
                jellyTentacles = new Material(shader);
                jellyTentacles.SetColor("_Tint", new Color(.48f, .82f, .99f, .51f));
                jellyTentacles.mainTexture = Resources.Load<Texture2D>(path + "albedo");
            }
            ref Material local = ref (jelly ? ref jellyBell : ref (spirit ? ref woodlandSpirit : ref woodlandButterfly));
            if (!local)
            {
                var shader = Resources.Load<Shader>(spirit ? "LastLightForestSpirit" : "LastLightForestNatural");
                if (!shader || !shader.isSupported) return null;
                local = new Material(shader);
                if (!spirit) local.mainTexture = Resources.Load<Texture2D>(path + "albedo");
            }

            var actor = new GameObject(label);
            actor.transform.SetParent(forestEcology, false);
            actor.transform.position = location + Vector3.up;
            var flight = actor.AddComponent<LastLightForestDrifter>();
            if (flight.Initialize(prefab, clip, local, head, ecologyTerrain, phase, spirit, size, jelly ? jellyTentacles : null))
                return flight;
            Destroy(actor);
            return null;
        }

        private static float HabitatDistance(Vector3 viewer, Vector3 point)
        {
            float x = viewer.x - point.x;
            float z = viewer.z - point.z;
            return Mathf.Sqrt(x * x + z * z);
        }

        private static uint HabitatSeed(Vector2Int cell)
        {
            unchecked
            {
                uint bits = (uint)(cell.x * 73856093 ^ cell.y * 19349663);
                bits = (bits ^ bits >> 16) * 0x7feb352du;
                return bits ^ bits >> 15;
            }
        }
    }
}
