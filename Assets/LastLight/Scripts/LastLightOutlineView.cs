using UnityEngine;

namespace LastLight
{
    [RequireComponent(typeof(Camera))]
    internal sealed class LastLightOutlineView : MonoBehaviour
    {
        private Camera view;
        private LastLightPlayer player;

        internal void Initialize(LastLightPlayer owner)
        {
            view = GetComponent<Camera>();
            player = owner;
        }

        private void OnRenderImage(RenderTexture source, RenderTexture destination)
        {
            var material = LastLightInteractionHalo.OutlineMaterial;
            if (!player || !view || !material || !LastLightInteractionHalo.HasNearby(player))
            {
                Graphics.Blit(source, destination);
                return;
            }

            var descriptor = source.descriptor;
            descriptor.depthBufferBits = 0;
            descriptor.msaaSamples = 1;
            var outlined = RenderTexture.GetTemporary(descriptor);
            try
            {
                Graphics.Blit(source, outlined);
                RenderTexture.active = outlined;
                GL.PushMatrix();
                GL.LoadOrtho();
                if (material.SetPass(0))
                {
                    GL.Begin(GL.TRIANGLES);
                    LastLightInteractionHalo.DrawNearby(view, player, source.width, source.height);
                    GL.End();
                }
                GL.PopMatrix();
                Graphics.Blit(outlined, destination);
            }
            finally
            {
                RenderTexture.ReleaseTemporary(outlined);
            }
        }
    }
}
