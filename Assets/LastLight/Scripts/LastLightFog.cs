using UnityEngine;

namespace LastLight
{
    [RequireComponent(typeof(Camera))]
    internal sealed class LastLightFog : MonoBehaviour
    {
        private Camera view;
        private LastLightPlayer player;
        private Material material;
        private readonly Vector4[] mistRegions = new Vector4[4];
        private readonly Vector4[] patrolVolumes = new Vector4[4];
        private readonly float[] patrolStrengths = new float[4];

        private readonly Plane[] frustum = new Plane[6];
        private readonly Vector4[] visibleVolumes = new Vector4[9];
        private readonly float[] visibleStrengths = new float[9];
        private int volumeCount;

        private void IncludeMist(Vector4 region, float strength)
        {
            if (strength <= .001f || region.w < .1f) return;
            // The air shader integrates only inside this ellipsoid. Keep a conservative AABB per eye.
            Vector3 size = new Vector3(2.20f, 1.02f, 2.20f) * region.w + Vector3.one * .1f;
            if (!GeometryUtility.TestPlanesAABB(frustum, new Bounds(region, size))) return;
            visibleVolumes[volumeCount] = region;
            visibleStrengths[volumeCount++] = strength;
        }

        internal void Initialize(LastLightPlayer owner)
        {
            player = owner;
            view = GetComponent<Camera>();
            var shader = Resources.Load<Shader>("LastLightFog");
            if (!shader || !shader.isSupported) return;
            material = new Material(shader);
            var atmosphere = owner.GetComponent<LastLightAtmosphere>();
            if (!atmosphere) atmosphere = owner.gameObject.AddComponent<LastLightAtmosphere>();
            atmosphere.Bind(material);
            view.depthTextureMode |= DepthTextureMode.Depth;
            if (owner.respawnPoint && owner.respawnPoint.name == "Bedside respawn")
                RenderSettings.fogDensity = Mathf.Min(RenderSettings.fogDensity, 0.00032f);
        }

        private void OnRenderImage(RenderTexture source, RenderTexture destination)
        {
            if (!material || !player)
            {
                Graphics.Blit(source, destination);
                return;
            }

            Vector3 eye = view.transform.position;
            Vector3 corner = view.ViewportToWorldPoint(new Vector3(0, 0, 1));
            if(player.ClearSky>=.9999f) { Graphics.Blit(source,destination);return; }
            material.SetFloat("_ClearSky",player.ClearSky);
            material.SetVector("_SunNest",new Vector4(player.DawnOrigin.x,player.DawnOrigin.z,(player.Dueling || player.SeeingDawn)?1f:0f,player.DawnAge));
            material.SetVector("_Eye", eye);
            material.SetVector("_CameraRay", corner - eye);
            material.SetVector("_RayAcross", view.ViewportToWorldPoint(new Vector3(1, 0, 1)) - corner);
            material.SetVector("_RayUp", view.ViewportToWorldPoint(new Vector3(0, 1, 1)) - corner);
            material.SetVector("_SafeArea", player.ClearAreaCenter);
            material.SetVector("_ForestClear", player.ForestFogClear);
            mistRegions[0] = player.GuardMistVolume;
            mistRegions[1] = player.WardMistVolume;
            mistRegions[2] = player.ForestTowerMistVolume;
            mistRegions[3] = player.LakeMistVolume;
            material.SetVectorArray("_MistRegions", mistRegions);
            var strengths = new Vector4(player.GuardMistStrength, player.WardMistStrength,
                player.ForestTowerMistStrength, player.LakeMistStrength);
            material.SetVector("_MistStrengths", strengths);
            material.SetVector("_MainLantern", player.MainLantern);
            material.SetVector("_OffhandLantern", player.OffhandLantern);
            material.SetVector("_LanternGlow", player.LanternGlow);
            material.SetVector("_TrailLight", player.TrailLight);
            material.SetVector("_WickReveal", player.WickReveal);
            material.SetInt("_BoltCount", player.AfterglowCount);
            if (player.AfterglowCount > 0) material.SetVectorArray("_BoltLights", player.FogEmbers);
            Texture2D built = player.BuiltLightMap;
            material.SetFloat("_HasBuiltLights", built ? 1f : 0f);
            if (built) material.SetTexture("_BuiltLightMap", built);
            material.SetVector("_WoodlandLantern", player.WoodlandLantern);
            material.SetVector("_WoodlandShedGlow", player.WoodlandShedGlow);
            material.SetVector("_AnglerMist", player.AnglerMist);
            material.SetFloat("_AnglerMistStrength", player.AnglerMistStrength);
            material.SetVector("_AnglerLure", player.AnglerLure);
            player.GetPatrolVolumes(eye, patrolVolumes, patrolStrengths);
            // Keep the full clearing masks above even when the corresponding fog is out of view.
            GeometryUtility.CalculateFrustumPlanes(view, frustum);
            volumeCount = 0;
            IncludeMist(mistRegions[0], strengths.x);
            IncludeMist(mistRegions[1], strengths.y);
            IncludeMist(mistRegions[2], strengths.z * .66f);
            IncludeMist(mistRegions[3], strengths.w * .54f);
            IncludeMist(player.AnglerMist, player.AnglerMistStrength * .48f);
            for (int i = 0; i < patrolVolumes.Length; i++) IncludeMist(patrolVolumes[i], patrolStrengths[i] * .84f);
            material.SetInt("_VisibleVolumeCount", volumeCount);
            if (volumeCount != 0)
            {
                material.SetVectorArray("_VisibleVolumes", visibleVolumes);
                material.SetFloatArray("_VisibleStrengths", visibleStrengths);
            }
            Texture2D clear = player.PatrolClearMap;
            material.SetFloat("_HasPatrolClear", clear ? 1f : 0f);
            if (clear) material.SetTexture("_PatrolClearMap", clear);
            // Integrate mist at half linear resolution, then reconstruct against the scene depth.
            float ratio = Mathf.Min(.5f,1280f/Mathf.Max(source.width,source.height));
            int width = Mathf.Max(1,Mathf.CeilToInt(source.width*ratio));
            int height = Mathf.Max(1,Mathf.CeilToInt(source.height*ratio));
            var air = RenderTexture.GetTemporary(width, height, 0,
                SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.ARGBHalf)
                    ? RenderTextureFormat.ARGBHalf : RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
            air.filterMode = FilterMode.Point;
            air.wrapMode = TextureWrapMode.Clamp;
            bool previousSrgbWrite = GL.sRGBWrite;
            try
            {
                GL.sRGBWrite = false;
                Graphics.Blit(source, air, material, 0);
                material.SetTexture("_AirTex", air);
                material.SetVector("_AirSize", new Vector4(width,height,1f/width,1f/height));
                GL.sRGBWrite = QualitySettings.activeColorSpace == ColorSpace.Linear
                    && (!destination || destination.sRGB);
                Graphics.Blit(source, destination, material, 1);
            }
            finally
            {
                GL.sRGBWrite = previousSrgbWrite;
                RenderTexture.ReleaseTemporary(air);
            }
        }

        private void OnDestroy()
        {
            if (material) Destroy(material);
        }
    }
}
