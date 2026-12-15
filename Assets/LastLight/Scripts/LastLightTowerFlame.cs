using UnityEngine;

namespace LastLight
{
    internal sealed class LastLightTowerFlame : MonoBehaviour
    {
        private Light flame;
        private float targetRange;
        private float peakIntensity;
        private ParticleSystem fireflies;
        private ParticleSystem flameBody;
        private float litAt = float.PositiveInfinity;
        private float nextEmber;
        private float nextFlame;
        private const float RiseSeconds = 3.2f;

        internal void Initialize(Light point, float intensity = 2.35f)
        {
            flame = point;
            targetRange = flame.range;
            peakIntensity = intensity;
            fireflies = LastLightWorldParticles.Create(transform, "塔顶萤火");
            flameBody = LastLightWorldParticles.Create(transform, "塔顶火焰");
            if (flameBody)
            {
                var main = flameBody.main;
                main.gravityModifier = -.10f;
                var size = flameBody.sizeOverLifetime;
                size.enabled = true;
                size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                    new Keyframe(0f, .6f), new Keyframe(.23f, 1f), new Keyframe(1f, .12f)));
            }
            if (fireflies)
            {
                var main = fireflies.main;
                main.gravityModifier = -.025f;
            }
        }

        internal void Ignite(bool restored = false)
        {
            if (!float.IsPositiveInfinity(litAt) || !flame) return;
            litAt = restored ? Time.time - RiseSeconds : Time.time;
            nextEmber = nextFlame = Time.time;
            flame.intensity = restored ? peakIntensity : 0f;
            if (restored)
            {
                flame.color = new Color(1f, .78f, .49f);
                flame.range = targetRange;
            }
            flame.enabled = true;
            LastLightFireSound.Attach(flame);
            if (!restored) LastLightSfx.PlayAt("fire_ignite", flame.transform.position, .83f);
            if (fireflies) fireflies.Play();
            if (flameBody) flameBody.Play();
        }

        private void Update()
        {
            if (float.IsPositiveInfinity(litAt) || !flame || Time.deltaTime <= 0f) return;
            float elapsed = Time.time - litAt;
            float t = Mathf.SmoothStep(0f, 1f, elapsed / RiseSeconds);
            float flicker = .87f + Mathf.PerlinNoise(elapsed * 1.15f, .46f) * .19f;
            flame.color = Color.Lerp(new Color(.98f, .42f, .16f), new Color(1f, .78f, .49f), t);
            flame.range = Mathf.Lerp(2.6f, targetRange, t);
            flame.intensity = peakIntensity * t * flicker;
            if (flameBody && Time.time >= nextFlame && t > .012f)
            {
                var baseOffset = Random.insideUnitCircle * .17f;
                var tongue = new ParticleSystem.EmitParams
                {
                    position = flame.transform.position + new Vector3(baseOffset.x, -.18f, baseOffset.y),
                    velocity = new Vector3(.13f, Random.Range(.56f, 1.06f), .06f),
                    startColor = Color.Lerp(new Color(1f, .31f, .055f, .75f),
                        new Color(1f, .68f, .33f, .83f), Random.value),
                    startSize = Random.Range(.48f, .88f) * Mathf.Lerp(.35f, 1f, t),
                    startLifetime = Random.Range(.54f, .91f)
                };
                flameBody.Emit(tongue, 1);
                nextFlame = Time.time + Mathf.Lerp(.16f, .056f, t);
            }
            if (!fireflies || Time.time < nextEmber) return;

            var offset = Random.insideUnitCircle * Mathf.Lerp(.18f, .42f, t);
            var seed = Random.insideUnitCircle * .30f;
            var color = Color.Lerp(new Color(1f, .47f, .19f, .38f), new Color(1f, .85f, .52f, .8f), Random.value);
            var ember = new ParticleSystem.EmitParams
            {
                position = flame.transform.position + new Vector3(offset.x, -.12f, offset.y),
                velocity = new Vector3(seed.x, Random.Range(.45f, 1.35f), seed.y),
                startColor = color,
                startSize = Random.Range(.07f, .16f) * Mathf.Lerp(.58f, 1f, t),
                startLifetime = Random.Range(.86f, 1.8f)
            };
            fireflies.Emit(ember, 1);
            nextEmber = Time.time + (elapsed < RiseSeconds ? .10f : .22f);
        }
    }
}
