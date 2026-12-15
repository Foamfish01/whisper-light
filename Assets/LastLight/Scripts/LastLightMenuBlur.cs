using UnityEngine;

namespace LastLight
{
    [RequireComponent(typeof(Camera))]
    internal sealed class LastLightMenuBlur : MonoBehaviour
    {
        private Material material;

        private void OnRenderImage(RenderTexture source, RenderTexture destination)
        {
            if (!material)
            {
                var shader = Resources.Load<Shader>("LastLightMenuBlur");
                if (shader && shader.isSupported) material = new Material(shader);
            }
            if (!material) { Graphics.Blit(source, destination); return; }

            var descriptor = source.descriptor;
            descriptor.width = Mathf.Max(1, source.width / 4);
            descriptor.height = Mathf.Max(1, source.height / 4);
            descriptor.depthBufferBits = 0;
            descriptor.msaaSamples = 1;
            var horizontal = RenderTexture.GetTemporary(descriptor);
            var vertical = RenderTexture.GetTemporary(descriptor);
            horizontal.filterMode = vertical.filterMode = FilterMode.Bilinear;
            try
            {
                Graphics.Blit(source, horizontal, material, 1);
                for (int pass = 0; pass < 2; pass++)
                {
                    material.SetVector("_Direction", new Vector4(1f / horizontal.width, 0f, 0f, 0f));
                    Graphics.Blit(horizontal, vertical, material, 0);
                    material.SetVector("_Direction", new Vector4(0f, 1f / vertical.height, 0f, 0f));
                    Graphics.Blit(vertical, horizontal, material, 0);
                }
                Graphics.Blit(horizontal, destination);
            }
            finally
            {
                RenderTexture.ReleaseTemporary(horizontal);
                RenderTexture.ReleaseTemporary(vertical);
            }
        }

        private void OnDestroy()
        {
            if (material) Destroy(material);
        }
    }
}
