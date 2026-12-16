using System.Collections.Generic;
using UnityEngine;

namespace LastLight
{
    [RequireComponent(typeof(Camera))]
    internal sealed class LastLightOutlineView : MonoBehaviour
    {
        private Camera view;
        private LastLightPlayer player;
        private readonly Plane[] planes = new Plane[6];
        private readonly List<LastLightInteractionHalo> visible = new List<LastLightInteractionHalo>(16);

        internal void Initialize(LastLightPlayer owner)
        {
            view = GetComponent<Camera>();
            player = owner;
            Camera.onPreCull += Prepare;
        }

        private void OnDestroy() => Camera.onPreCull -= Prepare;

        // Only insert a full-screen image effect when a highlight could reach this eye.
        private void Prepare(Camera camera)
        {
            if (camera != view) return;
            bool needed = player && LastLightInteractionHalo.OutlineMaterial &&
                LastLightInteractionHalo.CollectVisible(view, player, planes, visible);
            if (enabled != needed) enabled = needed;
        }

        private void OnRenderImage(RenderTexture source, RenderTexture destination)
        {
            var material = LastLightInteractionHalo.OutlineMaterial;
            if (!player || !view || !material || visible.Count == 0)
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
                    foreach (var halo in visible)
                        if (halo) halo.Draw(view, player, source.width, source.height);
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
