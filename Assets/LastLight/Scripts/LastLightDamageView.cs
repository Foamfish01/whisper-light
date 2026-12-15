using UnityEngine;

namespace LastLight
{
    [RequireComponent(typeof(Camera))]
    internal sealed class LastLightDamageView : MonoBehaviour
    {
        private Material material;
        private float amount;
        private bool gentle;

        internal void Refresh(float strength, bool headset)
        {
            amount = strength;
            gentle = headset;
            enabled = amount > .005f;
        }

        private void OnRenderImage(RenderTexture source, RenderTexture destination)
        {
            if (!material)
            {
                var shader = Resources.Load<Shader>("LastLightDamageView");
                if (shader && shader.isSupported) material = new Material(shader);
            }
            if (!material)
            {
                Graphics.Blit(source, destination);
                return;
            }
            material.SetVector("_Damage", new Vector4(amount, Time.unscaledTime, gentle ? .24f : 1f, 0f));
            Graphics.Blit(source, destination, material);
        }

        private void OnDestroy()
        {
            if (material) Destroy(material);
        }
    }
}
