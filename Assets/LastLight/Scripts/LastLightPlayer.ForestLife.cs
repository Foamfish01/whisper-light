using UnityEngine;

namespace LastLight
{
    public sealed partial class LastLightPlayer
    {
        private const string ForestLifeAssets = "LastLightForestLife/";
        private Transform woodlandReclaimed;
        private Transform woodlandShedLamp;
        private Material woodlandFlowers, woodlandDandelion, woodlandStump, woodlandSpirit, woodlandButterfly;

        internal Vector4 WoodlandLantern { get; private set; }
        internal Vector4 WoodlandShedGlow { get; private set; }

        private void InstallForestLife()
        {
            if (!forestCache || !forestWard || !Terrain.activeTerrain) return;
            Terrain terrain = Terrain.activeTerrain;
            Vector3 towardCache = Vector3.ProjectOnPlane(forestCache.transform.position - ClearAreaCenter, Vector3.up).normalized;
            Vector3 side = Vector3.Cross(Vector3.up, towardCache);
            var root = new GameObject("林间生息").transform;
            Vector3 welcome = forestCache.transform.position - towardCache * 12.5f + side * 7.5f;
            Vector3 trailEdge = forestCache.transform.position - towardCache * 12.5f + side * 3.4f;
            if (TryWoodlandSpot(terrain, welcome, 16f, out Vector3 edge) ||
                TryWoodlandSpot(terrain, trailEdge, 16f, out edge))
            {
                Transform garden = BuildWoodlandPatch(root, terrain, edge, "塔下蝶径", 16f, true);
                var lightObject = new GameObject("塔下萤光");
                lightObject.transform.SetParent(garden, false);
                lightObject.transform.localPosition = Vector3.up * 1.13f;
                var warm = lightObject.AddComponent<Light>();
                warm.type = LightType.Point;
                warm.color = new Color(1f, .71f, .42f);
                warm.range = 5.1f;
                warm.intensity = .32f;
                RegisterLamp(warm, 5f);
                var glow = edge + Vector3.up * 1.13f;
                WoodlandLantern = new Vector4(glow.x, glow.y, glow.z, 5.2f);
                AddWoodlandCreature(garden, terrain, new Vector3(.42f, 0f, .08f), 1f, false, .28f);
                AddWoodlandCreature(garden, terrain, new Vector3(-.46f, 0f, .36f), 3.4f, true, .34f);
            }

            if (woodlandShedLamp && TryWoodlandSpot(terrain, woodlandShedLamp.position - side * 2.05f - towardCache * .9f, 73f, out Vector3 shed))
            {
                Transform garden = BuildWoodlandPatch(root, terrain, shed, "木棚暖角", 73f, true);
                Vector3 glow = woodlandShedLamp.position + Vector3.up * .58f;
                WoodlandShedGlow = new Vector4(glow.x, glow.y, glow.z, 5.35f);
                AddWoodlandCreature(garden, terrain, new Vector3(-.31f, 0f, .30f), 4.2f, false, .25f);
                AddWoodlandCreature(garden, terrain, new Vector3(.32f, 0f, .16f), 2.3f, true, .38f);
            }

            if (TryWoodlandSpot(terrain, forestWard.transform.position + side * 3.7f + towardCache * 1.1f, 140f, out Vector3 clearing))
            {
                Transform garden = BuildWoodlandPatch(root, terrain, clearing, "结界花湾", 140f, false);
                var wildlife = new GameObject("结界退雾后来访").transform;
                wildlife.SetParent(garden, false);
                AddWoodlandCreature(wildlife, terrain, new Vector3(.43f, 0f, .12f), 5.1f, false, .27f);
                AddWoodlandCreature(wildlife, terrain, new Vector3(-.34f, 0f, -.18f), .4f, true, .36f);
                AddWoodlandMotes(wildlife);
                woodlandReclaimed = wildlife;
                RefreshWoodlandLife();
            }
        }

        private void RefreshWoodlandLife()
        {
            if (woodlandReclaimed) woodlandReclaimed.gameObject.SetActive(forestWard.completed);
        }

        private static bool TryWoodlandSpot(Terrain terrain, Vector3 preferred, float angle, out Vector3 point)
        {
            for (int attempt = 0; attempt <= 24; attempt++)
            {
                float radius = attempt == 0 ? 0 : attempt <= 8 ? 1.65f : attempt <= 16 ? 3.45f : 5.3f;
                Vector3 shift = Quaternion.Euler(0f, attempt * 45f, 0f) * Vector3.forward * radius;
                if (!Walkable(terrain, preferred + shift, out point)) continue;
                if (Physics.CheckSphere(point + Vector3.up * 1.02f, .78f, ~0, QueryTriggerInteraction.Ignore)) continue;

                int flowerSpots = 0;
                for (int i = 0; i < 7; i++)
                    if (TryWoodlandFlower(terrain, point, angle + i * 137.5f, i, out _)) flowerSpots++;
                if (flowerSpots >= 4) return true;
            }
            point = default;
            return false;
        }

        private static bool TryWoodlandFlower(Terrain terrain, Vector3 center, float angle, int index, out Vector3 spot)
        {
            Vector3 ray = Quaternion.Euler(0f, angle, 0f) * Vector3.forward;
            spot = ForestGround(terrain, center + ray * (.26f + index * .21f));
            return !Physics.CheckSphere(spot + Vector3.up * .31f, .23f, ~0, QueryTriggerInteraction.Ignore);
        }

        private Transform BuildWoodlandPatch(Transform parent, Terrain terrain, Vector3 point, string title, float angle, bool motes)
        {
            var patch = new GameObject(title).transform;
            patch.SetParent(parent, false);
            patch.position = point;

            for (int i = 0; i < 7; i++)
            {
                float turn = angle + i * 137.5f;
                if (!TryWoodlandFlower(terrain, point, turn, i, out Vector3 spot)) continue;
                if (i % 3 == 0)
                    PlaceWoodlandProp(patch, "Dandelion", "林缘金花", spot, .62f + i % 2 * .12f, turn, ref woodlandDandelion);
                else
                    PlaceWoodlandProp(patch, "Flowers", "林缘金花", spot, .44f + i % 2 * .07f, turn, ref woodlandFlowers);
            }

            if (motes)
            {
                Vector3 stump = ForestGround(terrain, point + Quaternion.Euler(0f, angle, 0f) * Vector3.right * .63f);
                if (!Physics.CheckSphere(stump + Vector3.up * .25f, .37f, ~0, QueryTriggerInteraction.Ignore))
                    PlaceWoodlandProp(patch, "Stump", "旧树桩", stump, .89f, angle, ref woodlandStump);
                AddWoodlandMotes(patch);
            }
            return patch;
        }

        private static void PlaceWoodlandProp(Transform patch, string model, string label, Vector3 floor, float size,
            float angle, ref Material material)
        {
            string path = ForestLifeAssets + model + "/";
            var prefab = Resources.Load<GameObject>(path + "model");
            if (!prefab) return;
            var prop = Instantiate(prefab, floor, Quaternion.Euler(0f, angle, 0f), patch);
            prop.name = label;
            var renderers = prop.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) { Destroy(prop); return; }
            Bounds bounds = PropBounds(renderers);
            bool flower = model != "Stump";
            float span = flower ? bounds.size.y : Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z);
            prop.transform.localScale *= size / Mathf.Max(.01f, span);
            bounds = PropBounds(renderers);
            prop.transform.position += floor - new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
            if (!material)
            {
                var shader = flower ? Resources.Load<Shader>("LastLightForestNatural") : Shader.Find("Standard");
                material = new Material(shader) { mainTexture = Resources.Load<Texture2D>(path + "albedo") };
                material.SetFloat("_Glossiness", .12f);
                if (flower) material.SetFloat("_CutBlack", .018f);
            }
            foreach (var renderer in renderers)
            {
                var slots = renderer.sharedMaterials;
                for (int i = 0; i < slots.Length; i++) slots[i] = material;
                renderer.sharedMaterials = slots;
            }
        }

        private void AddWoodlandCreature(Transform patch, Terrain terrain, Vector3 offset, float phase, bool spirit, float size)
        {
            string folder = spirit ? "Spirit" : "Butterfly";
            string path = ForestLifeAssets + folder + "/";
            var prefab = Resources.Load<GameObject>(path + "model");
            var clip = Resources.Load<AnimationClip>(path + "motion");
            if (!prefab || !clip) return;

            ref Material material = ref (spirit ? ref woodlandSpirit : ref woodlandButterfly);
            if (!material)
            {
                Shader shader = Resources.Load<Shader>(spirit ? "LastLightForestSpirit" : "LastLightForestNatural");
                if (!shader || !shader.isSupported) return;
                material = new Material(shader);
                if (!spirit) material.mainTexture = Resources.Load<Texture2D>(path + "albedo");
            }
            var actor = new GameObject(spirit ? "萤灯小精灵" : "林间蓝蝶");
            actor.transform.SetParent(patch, false);
            actor.transform.position = ForestGround(terrain, patch.position + offset) + Vector3.up;
            var drifter = actor.AddComponent<LastLightForestDrifter>();
            if (!drifter.Initialize(prefab, clip, material, head, terrain, phase, spirit, size)) Destroy(actor);
        }

        private static ParticleSystem AddWoodlandMotes(Transform patch)
        {
            var motes = LastLightWorldParticles.Create(patch, "林间萤火");
            if (!motes) return null;
            motes.transform.localPosition = new Vector3(0f, 1.06f, 0f);
            var main = motes.main;
            main.loop = true;
            main.maxParticles = 11;
            main.gravityModifier = 0f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(3f, 5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(.06f, .18f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, .73f, .31f, .61f), new Color(1f, .91f, .66f, .91f));
            main.startSize = new ParticleSystem.MinMaxCurve(.045f, .096f);
            var shape = motes.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 1.03f;
            var emission = motes.emission;
            emission.enabled = true;
            emission.rateOverTime = 2.6f;
            motes.Play();
            return motes;
        }
    }
}
