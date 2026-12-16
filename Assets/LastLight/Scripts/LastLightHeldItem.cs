using UnityEngine;
using UnityEngine.Rendering;

namespace LastLight
{
    internal sealed class LastLightHeldItem
    {
        private const float LanternRange = 12f;
        private const float ModelScale = 3f;
        private const int Brazier = 3, Hanging = 4, Beacon = 5;
        private const string Fort = "LastLightEncounters/ForestTower/";
        private static readonly string[] ModelNames = { "lantern", "axe", "hammer", "篝火", "挂灯", "石灯塔" };
        private static readonly Vector3[] Angles = { new Vector3(0, 28, -8), new Vector3(-16, 14, -29) };
        private readonly Transform anchor;
        private readonly Light lamp;
        private readonly GameObject[] models = new GameObject[ModelNames.Length];
        private readonly Material[] materials = new Material[ModelNames.Length];
        private readonly bool offhand;
        private Material lanternSurface;
        private static readonly int LampPower = Shader.PropertyToID("_LampPower");
        private static readonly int Chamber = Shader.PropertyToID("_Chamber");
        private static readonly int ChamberUp = Shader.PropertyToID("_ChamberUp");
        private static readonly int Charge = Shader.PropertyToID("_Charge");
        private Supply equipped;
        private Transform lanternGlass;
        private Vector3 glassCenter;
        private float glow;
        private float glowVelocity;
        private float reveal;
        internal Vector3 LightPosition => lamp.transform.position;
        internal float Glow => glow;
        internal float FogRadius => LanternRange * Mathf.SmoothStep(0f, 1f, reveal);

        internal LastLightHeldItem(Transform head, bool offhand = false)
        {
            this.offhand = offhand;
            anchor = new GameObject(offhand ? "Offhand item" : "Equipped item").transform;
            anchor.SetParent(head, false);
            lamp = new GameObject("Held lantern light").AddComponent<Light>();
            lamp.transform.SetParent(head, false);
            lamp.type = LightType.Point;
            lamp.range = LanternRange;
            lamp.intensity = 0f;
            lamp.color = new Color(1f, 0.93f, 0.80f);
            lamp.renderMode = LightRenderMode.ForcePixel;
            lamp.shadows = LightShadows.Soft;
            lamp.shadowStrength = 0.92f;
            lamp.shadowResolution = LightShadowResolution.Medium;
            lamp.shadowBias = 0.04f;
            lamp.shadowNormalBias = 0.3f;
            lamp.enabled = false;
            Sway(0f, 0f, false);
        }

        private float pendulum, swingVelocity;
        internal void Sway(float phase, float strideAmount, bool stereo, float attack = 0f)
        {
            bool lantern = equipped == Supply.Lantern || equipped == Supply.HangingLampKit;
            float side = offhand ? -1f : 1f;
            bool tool = equipped == Supply.Hammer || equipped == Supply.Axe;
            float impact = tool ? attack : 0f;
            if (tool) attack = 0f;
            float arm = phase + (offhand ? Mathf.PI : 0f);
            float reach = Mathf.Cos(arm - .31f) * strideAmount;
            float rise = (.68f * Mathf.Cos(2f * arm - .80f) + .32f * Mathf.Sin(arm)) * strideAmount;
            float sweep = Mathf.Sin(arm - .52f) * strideAmount;
            float hand = stereo ? .72f : 1f;
            // Damp the suspended lantern independently of the wrist. Tools travel with the arm.
            // The map and inventory pause scaled time. SmoothDamp can divide by zero
            // when it snaps to rest at dt == 0 and corrupt the next lantern pose.
            if (!lantern || float.IsNaN(pendulum) || float.IsInfinity(pendulum) ||
                float.IsNaN(swingVelocity) || float.IsInfinity(swingVelocity))
                pendulum = swingVelocity = 0f;
            float dt = Mathf.Min(Time.deltaTime, .06f);
            if (lantern && dt > 0f)
                pendulum = Mathf.SmoothDamp(pendulum, reach, ref swingVelocity, .16f, 22f, dt);
            anchor.localPosition = new Vector3(side * (stereo ? .31f : .55f) + hand*(.016f*sweep-side*.014f*reach) - side*attack*.30f,
                (lantern ? -.29f : -.41f) + rise*hand*(lantern ? .031f : .043f) + attack*.09f,
                .75f + reach*hand*(lantern ? .062f : .116f) + attack*.32f);
            anchor.localRotation = lantern
                ? Quaternion.Euler(pendulum*10f*hand + attack*38f, sweep*2f - side*attack*21f, (pendulum*6f+sweep*2f)*hand)
                : Quaternion.Euler(attack*55f - reach*4.7f*hand, -side*attack*32f - side*reach*2.2f*hand, side*attack*15f);
            // Keep the luminous chamber above the bottom edge, including the outer eye in split view.
            if (equipped == Supply.Lantern)
                anchor.localPosition += new Vector3(stereo ? -side * .092f : 0f, .138f, .10f);
            if (equipped == Supply.BeaconKit || equipped == Supply.CampfireKit)
                anchor.localPosition += new Vector3(-side * (stereo ? .016f : .056f), .093f, .06f);
            if (!offhand && tool)
            {
                if (impact>0f) workAt=float.NegativeInfinity;
                WorkMotion(Time.time-workAt,stereo,impact);
            }
        }

        internal const float ContactTime = .14f;
        private float workAt = float.NegativeInfinity;

        internal void StartWork(Supply tool)
        {
            if (offhand || (tool != Supply.Hammer && tool != Supply.Axe)) return;
            Equip(tool);
            workAt = Time.time;
        }

        // Add a wrist stroke after the gait pose has been rebuilt. No rotation accumulates.
        private void WorkMotion(float elapsed, bool stereo, float impact)
        {
            if (impact <= 0f && (elapsed < 0f || elapsed >= .4f)) return;
            if (impact > 0f) elapsed = 0f;
            bool stone = equipped == Supply.Hammer;
            float wind = Mathf.SmoothStep(0,1,elapsed/.064f);
            float fall = Mathf.SmoothStep(0,1,(elapsed-.064f)/(ContactTime-.064f));
            float settle = Mathf.SmoothStep(0,1,(elapsed-ContactTime)/.26f);
            float lift = wind-fall, hit = impact > 0f ? impact : fall-settle;
            float recoil = Mathf.Sin(Mathf.PI*Mathf.Clamp01((elapsed-ContactTime)/.105f));
            float scale = stereo ? .66f : 1f;
            anchor.localPosition += new Vector3((.045f*lift-(stone ? .36f : .34f)*hit+.049f*recoil)*scale,
                (stone ? .126f : .081f)*lift+(stone ? .071f : .064f)*hit+.04f*recoil,
                -.071f*lift+.026f*hit-.058f*recoil);
            anchor.localRotation *= Quaternion.Euler(
                (stone ? -23f : -14f)*lift+(stone ? 12f : 3f)*hit-8f*recoil,
                scale*(10f*lift-(stone ? 14f : 22f)*hit),scale*((stone ? -6f : -18f)*lift+(stone ? 4f : 28f)*hit));
        }

        internal void CastMotion(float charge, float elapsed, bool full)
        {
            if (equipped != Supply.Lantern) return;
            float side = offhand ? -1f : 1f;
            float hold = Mathf.SmoothStep(0, 1, charge);
            float t = Mathf.Clamp01(elapsed / (full ? .49f : .36f));
            float push = Mathf.Sin(Mathf.PI * Mathf.Clamp01(t * 2.8f));
            float settle = Mathf.Sin(Mathf.PI * Mathf.Clamp01((t - .21f) / .79f));
            float lift = hold + (full ? 1f : .42f) * (1f - Mathf.SmoothStep(0, 1, t));
            anchor.localPosition += new Vector3(-side * (.085f * lift + .044f * push),
                .145f * lift + .054f * push - .035f * settle, .025f * lift + .136f * push - .042f * settle);
            anchor.localRotation *= Quaternion.Euler(-9f * lift + 17f * push - 6f * settle,
                -side * 9f * push, side * (-9f * lift + 6f * settle));
        }

        internal void LowerOnFall(float drop)
        {
            // Sway has already reset this frame's pose, including while the world is paused.
            anchor.localPosition += new Vector3(offhand ? -.075f : .075f,-.68f,-.10f)*drop;
            anchor.localRotation *= Quaternion.Euler(22f*drop,0f,(offhand ? -25f : 25f)*drop);
        }

        internal void UpdateLight(float brightness, float dt, float charge = 0f)
        {
            bool hasLantern = equipped == Supply.Lantern;
            if (hasLantern)
                lamp.transform.position = lanternGlass ? lanternGlass.TransformPoint(glassCenter) : anchor.TransformPoint(Vector3.down * 0.18f);

            float destination = hasLantern ? brightness : 0f;
            Fade(ref glow, ref glowVelocity, destination, dt);
            // The flame lights before the mist rolls back. Reverse in place on a quick swap.
            bool opening = destination > 0f;
            reveal = Mathf.MoveTowards(reveal, opening ? 1f : 0f, Mathf.Max(0f,dt) / (opening ? .76f : .56f));
            // Limit glare only while the player points the moving lamp at nearby ground.
            float down = Mathf.InverseLerp(.14f,.72f,-anchor.parent.forward.y);
            lamp.intensity = 1.44f * glow * Mathf.Lerp(1f,.47f,down);
            lamp.enabled = glow > 0.002f;
            if (hasLantern && lanternSurface && lanternSurface.HasProperty(LampPower))
            {
                // Independent of point-light shadows and Standard's optional emission keyword.
                float heat = Mathf.Sqrt(Mathf.Clamp(glow, 0f, 1.8f));
                materials[0].SetFloat(LampPower, heat);
                lanternSurface.SetFloat(LampPower, heat);
                lanternSurface.SetVector(Chamber, lamp.transform.position);
                lanternSurface.SetVector(ChamberUp, anchor.up);
                lanternSurface.SetFloat(Charge, charge);
            }
        }

        private static void Fade(ref float value, ref float speed, float target, float dt)
        {
            if (dt > 0f) value = Mathf.SmoothDamp(value, target, ref speed, 0.16f, Mathf.Infinity, dt);
            if (Mathf.Abs(target - value) >= 0.002f) return;
            value = target;
            speed = 0f;
        }

        internal void ContinuePool(LastLightHeldItem other)
        {
            if (equipped != Supply.Lantern && other != null && other.equipped == Supply.Lantern)
                reveal = Mathf.Max(reveal, other.reveal);
        }

        internal void Equip(Supply item)
        {
            if (equipped == item) return;
            int old = ModelIndex(equipped);
            if (old >= 0 && models[old]) models[old].SetActive(false);
            equipped = item;
            workAt = float.NegativeInfinity;
            int index = ModelIndex(item);
            if (index < 0) return;
            if (!models[index]) models[index] = Load(index);
            if (models[index]) models[index].SetActive(true);
        }

        private static int ModelIndex(Supply item) => item switch
        {
            Supply.Lantern => 0, Supply.Axe => 1, Supply.Hammer => 2,
            Supply.CampfireKit => Brazier, Supply.HangingLampKit => Hanging, Supply.BeaconKit => Beacon,
            _ => -1
        };

        private GameObject Load(int index)
        {
            string resource = index == Brazier ? Fort + "IronBrazier" :
                "LastLightEquipment/" + ModelNames[index == Hanging ? 0 : index];
            GameObject instance;
            Texture2D texture;
            if (index == Beacon)
            {
                var fort = Resources.Load<GameObject>(Fort + "fort");
                var stone = Resources.Load<Material>(Fort + "FortressStone");
                MeshFilter part = fort ? System.Array.Find(fort.GetComponentsInChildren<MeshFilter>(),
                    m => m.name.EndsWith("_tower_round", System.StringComparison.Ordinal)) : null;
                if (!part || !stone || !part.sharedMesh) return null;
                instance = new GameObject(ModelNames[index]);
                instance.transform.localScale = part.transform.lossyScale;
                instance.transform.rotation = part.transform.rotation;
                instance.AddComponent<MeshFilter>().sharedMesh = part.sharedMesh;
                var renderer = instance.AddComponent<MeshRenderer>();
                renderer.sharedMaterials = new Material[part.sharedMesh.subMeshCount];
                texture = stone.mainTexture as Texture2D;
            }
            else
            {
                var asset = Resources.Load<GameObject>(resource + "/model");
                texture = Resources.Load<Texture2D>(resource + "/albedo");
                if (!asset) return null;
                instance = Object.Instantiate(asset, anchor);
            }
            instance.name = ModelNames[index];
            Transform model = instance.transform;
            model.SetParent(null, false);
            model.localPosition = Vector3.zero;
            if (index == (int)Supply.Hammer - 1)
            {
                // In the imported FBX the handle runs along +Z and the round face is +X.
                float side = offhand ? -1f : 1f;
                var handle = new Vector3(-.06f*side, .59f, .81f);
                var face = new Vector3(-.72f*side, -.54f, .39f);
                model.localRotation = Quaternion.LookRotation(handle, Vector3.Cross(handle, face));
            }
            else
            {
                Vector3 angle = index == Brazier ? new Vector3(7f,-20f,0f) :
                    index == Beacon ? new Vector3(3f,-22f,-4f) : Angles[index == Hanging ? 0 : index];
                if (offhand) angle = new Vector3(angle.x, -angle.y, -angle.z);
                model.localRotation = Quaternion.Euler(angle) * (index==Beacon ? model.rotation : Quaternion.identity);
            }
            Renderer[] meshes = instance.GetComponentsInChildren<Renderer>();
            if (meshes.Length == 0) { Object.Destroy(instance); return null; }
            Bounds bounds = meshes[0].bounds;
            foreach (Renderer mesh in meshes) bounds.Encapsulate(mesh.bounds);
            float extent = index == Brazier ? .47f : index == Hanging ? .51f : index == Beacon ? .55f :
                ModelScale * (index == 0 ? .24f : .33f);
            float scale = extent / Mathf.Max(0.01f, bounds.size.magnitude);
            model.SetParent(anchor, false);
            model.localScale *= scale;
            model.localPosition = -bounds.center * scale + (index == 0 ? Vector3.down * 0.11f : Vector3.zero);

            if (index == 0)
            {
                foreach (var mesh in instance.GetComponentsInChildren<MeshFilter>())
                {
                    if (!mesh.name.EndsWith("_glass") || !mesh.sharedMesh) continue;
                    lanternGlass = mesh.transform;
                    glassCenter = mesh.sharedMesh.bounds.center;
                    break;
                }
            }

            RenderPipelineAsset pipeline = GraphicsSettings.currentRenderPipeline;
            string pipelineName = pipeline ? pipeline.GetType().Name : "";
            string shaderName = pipelineName.Contains("HDRender") ? "HDRP/Lit"
                : pipelineName.Contains("Universal") ? "Universal Render Pipeline/Lit" : "Standard";
            var lanternShader = index == 0 && lanternGlass ? Resources.Load<Shader>("LastLightHandLantern") : null;
            var shader = lanternShader && lanternShader.isSupported ? lanternShader : Shader.Find(shaderName);
            if (shader)
            {
                var material = materials[index] = new Material(shader);
                material.mainTexture = texture;
                if (index >= Brazier)
                {
                    // A model of the packed kit, with no colliders, gameplay lights or recharge.
                    var normal = index==Beacon ? Resources.Load<Material>(Fort+"FortressStone").GetTexture("_BumpMap") :
                        Resources.Load<Texture2D>(resource+"/normal");
                    if(normal && material.HasProperty("_BumpMap"))
                    {
                        material.SetTexture("_BumpMap",normal);
                        material.EnableKeyword("_NORMALMAP");
                    }
                    if(material.HasProperty("_EmissionMap"))
                    {
                        var lit = index==Hanging ? Resources.Load<Texture2D>(resource+"/glass-emission") : null;
                        material.SetTexture("_EmissionMap",lit ? lit : texture);
                        material.SetColor("_EmissionColor",lit ? new Color(1f,.55f,.18f)*1.4f : new Color(.22f,.186f,.142f));
                        material.EnableKeyword("_EMISSION");
                    }
                }
                if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", index == 0 ? 0.35f : 0.15f);
                if (material.HasProperty("_Glossiness")) material.SetFloat("_Glossiness", index == 0 ? 0.35f : 0.15f);
                if (index == 0 && lanternGlass)
                {
                    lanternSurface = new Material(material) { name = "Held lantern glass" };
                    var emission = Resources.Load<Texture2D>(resource + "/glass-emission");
                    if (shader == lanternShader)
                    {
                        lanternSurface.SetFloat("_Glass", 1f);
                        if (emission) lanternSurface.SetTexture("_TintMap", emission);
                    }
                    else
                    {
                        lanternSurface.color = new Color(1f,.72f,.27f);
                        lanternSurface.EnableKeyword("_EMISSION");
                        lanternSurface.SetColor("_EmissionColor", new Color(2.7f,1.45f,.32f));
                    }
                }
                foreach (Renderer mesh in meshes)
                {
                    Material surface = mesh.transform == lanternGlass && lanternSurface ? lanternSurface : material;
                    Material[] slots = mesh.sharedMaterials;
                    for (int slot = 0; slot < slots.Length; slot++) slots[slot] = surface;
                    mesh.sharedMaterials = slots;
                }
            }
            foreach (Renderer mesh in meshes)
            {
                mesh.shadowCastingMode = ShadowCastingMode.Off;
                mesh.receiveShadows = false;
            }
            return instance;
        }

        internal void Dispose()
        {
            if (lanternSurface) Object.Destroy(lanternSurface);
            foreach (Material material in materials)
                if (material) Object.Destroy(material);
        }
    }
}
