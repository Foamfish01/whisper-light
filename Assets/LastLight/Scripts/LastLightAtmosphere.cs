using UnityEngine;

namespace LastLight
{
    // Both eyes use the same terrain and time-stable noise.
    internal sealed class LastLightAtmosphere : MonoBehaviour
    {
        private const int HeightSamples = 769;
        private const int NoiseSamples = 32;
        private Texture2D terrainHeights;
        private Texture3D noise;
        private Vector4 terrainBounds;
        private Vector4 terrainAltitude;

        private void Awake()
        {
            Terrain terrain = Terrain.activeTerrain;
            if (terrain && terrain.terrainData && SystemInfo.SupportsTextureFormat(TextureFormat.RFloat))
            {
                var data = terrain.terrainData;
                float step = 1f / (HeightSamples - 1);
                float[,] heights = data.GetInterpolatedHeights(0, 0, HeightSamples, HeightSamples, step, step);
                var samples = new float[HeightSamples * HeightSamples];
                for (int row = 0; row < HeightSamples; row++)
                for (int column = 0; column < HeightSamples; column++)
                    samples[row * HeightSamples + column] = heights[row, column];

                terrainHeights = new Texture2D(HeightSamples, HeightSamples, TextureFormat.RFloat, false, true)
                {
                    name = "Last Light terrain relief",
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp
                };
                terrainHeights.SetPixelData(samples, 0);
                terrainHeights.Apply(false, true);
                Vector3 origin = terrain.transform.position;
                Vector3 size = data.size;
                terrainBounds = new Vector4(origin.x, origin.z, 1f / size.x, 1f / size.z);
                terrainAltitude = new Vector4(origin.y, (HeightSamples - 1f) / HeightSamples, .5f / HeightSamples, 1f);
            }

            var bytes = Resources.Load<TextAsset>("LastLightMistNoise");
            if (bytes && bytes.bytes.Length == NoiseSamples * NoiseSamples * NoiseSamples &&
                SystemInfo.supports3DTextures && SystemInfo.SupportsTextureFormat(TextureFormat.R8))
            {
                noise = new Texture3D(NoiseSamples, NoiseSamples, NoiseSamples, TextureFormat.R8, false)
                {
                    name = "Last Light mist grain",
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Repeat
                };
                noise.SetPixelData(bytes.bytes, 0);
                noise.Apply(false, true);
            }
        }

        internal void Bind(Material material)
        {
            if (terrainHeights) material.SetTexture("_TerrainHeights", terrainHeights);
            if (noise) material.SetTexture("_MistNoise", noise);
            material.SetVector("_TerrainBounds", terrainBounds);
            material.SetVector("_TerrainAltitude", terrainAltitude);
            material.SetFloat("_MistHasNoise", noise ? 1f : 0f);
        }

        private void OnDestroy()
        {
            if (terrainHeights) Destroy(terrainHeights);
            if (noise) Destroy(noise);
        }
    }
}
