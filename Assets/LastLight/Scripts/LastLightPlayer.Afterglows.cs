using UnityEngine;

namespace LastLight
{
    public sealed partial class LastLightPlayer
    {
        // At the normal 0.81 s cadence, seven 5.5 s embers can coexist.
        internal const int MaxAfterglows = 8;
        private struct Afterglow
        {
            internal Light lamp;
            internal float until;
            internal bool reflected;
        }

        private readonly Afterglow[] afterglows = new Afterglow[MaxAfterglows];
        private int glowCount;
        internal int AfterglowCount => glowCount;
        internal readonly Vector4[] FogEmbers = new Vector4[MaxAfterglows];

        private void AddAfterglow(Vector3 position, bool reflected)
        {
            int index = glowCount;
            if (index == MaxAfterglows)
            {
                index = 0;
                for (int i = 1; i < glowCount; i++)
                    if (afterglows[i].until < afterglows[index].until) index = i;
            }
            else glowCount++;

            ref Afterglow node = ref afterglows[index];
            if (!node.lamp)
            {
                node.lamp = new GameObject("灯矢余光").AddComponent<Light>();
                node.lamp.type = LightType.Point;
                node.lamp.range = 4.2f;
                node.lamp.shadows = LightShadows.None;
            }
            node.lamp.transform.position = position;
            node.lamp.color = reflected ? new Color(.57f,.89f,.94f) : new Color(1f,.76f,.51f);
            node.lamp.enabled = true;
            node.reflected = reflected;
            node.until = Time.time + AfterglowSeconds;
            UpdateAfterglows();
        }

        private int UpdateAfterglows()
        {
            for (int i = 0; i < glowCount;)
            {
                var node = afterglows[i];
                float remaining = node.until - Time.time;
                if (remaining <= 0f)
                {
                    node.lamp.enabled = false;
                    afterglows[i] = afterglows[--glowCount];
                    afterglows[glowCount] = node;
                    FogEmbers[glowCount] = Vector4.zero;
                    continue;
                }

                float fade = Mathf.Clamp01(remaining * .83f);
                var p = node.lamp.transform.position;
                FogEmbers[i] = new Vector4(p.x,p.y,p.z,4.8f * fade);
                // Overlapping pools clear the same mist, without burning the ground white.
                float overlap = 1f;
                for (int j = 0; j < glowCount; j++)
                    if (i != j) overlap += Mathf.Clamp01(1f - (afterglows[j].lamp.transform.position - p).sqrMagnitude * .35f)
                        * Mathf.Clamp01((afterglows[j].until - Time.time) * .83f);
                node.lamp.intensity = (.48f + .44f * Mathf.Exp(-7f * (AfterglowSeconds - remaining))) * fade / overlap;
                i++;
            }
            return glowCount;
        }
    }
}
