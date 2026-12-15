using UnityEngine;

namespace LastLight
{
    internal sealed class LastLightGroundRing
    {
        private static Material material;
        private readonly Terrain terrain;
        private readonly LineRenderer line;
        internal float Lift = .13f;
        private const int Segments = 56;

        internal LastLightGroundRing(Transform parent, Terrain terrain, string name)
        {
            this.terrain = terrain;
            var effect = new GameObject(name);
            effect.transform.SetParent(parent, false);
            line = effect.AddComponent<LineRenderer>();
            if (!material) material = new Material(Shader.Find("Sprites/Default")) { hideFlags = HideFlags.HideAndDontSave };
            line.sharedMaterial = material;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.positionCount = Segments;
            line.loop = true;
            line.useWorldSpace = true;
            line.enabled = false;
        }

        internal void Show(Vector3 center, float radius, Color color, float width)
        {
            line.enabled = true;
            line.widthMultiplier = width;
            line.startColor = line.endColor = color;
            for (int i = 0; i < Segments; i++)
            {
                float angle = i * (Mathf.PI * 2f / Segments);
                var point = center + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;
                line.SetPosition(i, LastLightPlayer.ForestGround(terrain, point) + Vector3.up * Lift);
            }
        }

        internal void Hide() => line.enabled = false;
    }
}
