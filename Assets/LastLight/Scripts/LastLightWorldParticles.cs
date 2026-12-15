using UnityEngine;

namespace LastLight
{
    internal static class LastLightWorldParticles
    {
        private static Material particleMaterial;

        internal static ParticleSystem Create(Transform parent, string name)
        {
            if (!particleMaterial)
            {
                var shader = Resources.Load<Shader>("LastLightWorldParticle");
                if (!shader || !shader.isSupported) return null;
                particleMaterial = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            }

            var holder = new GameObject(name);
            holder.transform.SetParent(parent, false);
            var system = holder.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = system.main;
            main.playOnAwake = false;
            main.loop = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = .2f;
            main.maxParticles = 84;
            var emission = system.emission;
            emission.enabled = false;
            var shape = system.shape;
            shape.enabled = false;
            var transparency = system.colorOverLifetime;
            transparency.enabled = true;
            transparency.color = new Gradient
            {
                colorKeys = new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                alphaKeys = new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(.6f, .42f), new GradientAlphaKey(0, 1) }
            };
            var drawing = holder.GetComponent<ParticleSystemRenderer>();
            drawing.sharedMaterial = particleMaterial;
            drawing.renderMode = ParticleSystemRenderMode.Billboard;
            return system;
        }

        internal static ParticleSystem CreateImpactSparks(Transform parent)
        {
            var system = Create(parent, "命中火星");
            if (!system) return null;
            var drawing = system.GetComponent<ParticleSystemRenderer>();
            drawing.renderMode = ParticleSystemRenderMode.Stretch;
            drawing.lengthScale = 1.25f;
            drawing.velocityScale = .20f;
            var main = system.main;
            main.gravityModifier = .38f;
            return system;
        }

        internal static void Strike(ParticleSystem fragments, ParticleSystem sparks, Vector3 point,
            Vector3 normal, LastLightSurface surface, bool heavy, bool killed)
        {
            if (!fragments || !sparks) return;
            fragments.Play();
            sparks.Play();
            Vector3 outward = normal.sqrMagnitude > .001f ? normal.normalized : Vector3.up;
            Color flash, debris;
            switch (surface)
            {
                case LastLightSurface.Stone:
                    flash = new Color(1f, .72f, .39f, .86f);
                    debris = new Color(.65f, .50f, .33f, .71f);
                    break;
                case LastLightSurface.Metal:
                    flash = new Color(1f, .83f, .45f, .99f);
                    debris = new Color(.61f, .69f, .74f, .62f);
                    break;
                case LastLightSurface.Water:
                    flash = new Color(.66f, .96f, 1f, .85f);
                    debris = new Color(.31f, .65f, .77f, .55f);
                    break;
                default:
                    flash = new Color(.96f, .81f, 1f, .87f);
                    debris = new Color(.61f, .48f, .79f, .61f);
                    break;
            }

            // Tangential streaks accent the initial contact, distinct from the outward debris.
            Vector3 tangent = Vector3.Cross(outward, Mathf.Abs(outward.y) < .9f ? Vector3.up : Vector3.right).normalized;
            Vector3 across = Vector3.Cross(outward, tangent);
            int rays = killed ? 12 : heavy ? 9 : 5;
            float angle = Random.Range(0f, 6.283f);
            for (int j = 0; j < rays; j++)
            {
                float a = angle + j * 6.283185f / rays;
                Vector3 arc = tangent * Mathf.Cos(a) + across * Mathf.Sin(a);
                sparks.Emit(new ParticleSystem.EmitParams
                {
                    position = point + outward * .065f + arc * .028f,
                    velocity = arc * Random.Range(2.25f, heavy ? 5.8f : 3.7f) + outward * .45f,
                    startColor = Color.Lerp(flash, Color.white, .32f),
                    startSize = heavy ? .056f : .037f,
                    startLifetime = heavy ? .155f : .102f
                }, 1);
            }
            int count = killed ? 29 : heavy ? 22 : 14;
            float force = heavy ? 1.25f : 1f;
            for (int i = 0; i < count; i++)
            {
                bool sharp = i < count * .55f;
                Vector3 cone = (outward * (sharp ? .97f : .56f) + Random.insideUnitSphere * .86f +
                    Vector3.up * (surface == LastLightSurface.Water ? .54f : .17f)).normalized;
                var particle = new ParticleSystem.EmitParams
                {
                    position = point + outward * .04f + Random.insideUnitSphere * .035f,
                    velocity = cone * Random.Range(sharp ? 2.15f : .31f, sharp ? 5.7f : 1.75f) * force,
                    startColor = sharp ? flash : debris,
                    startSize = Random.Range(sharp ? .034f : .11f, sharp ? .068f : .24f) * force,
                    startLifetime = Random.Range(sharp ? .10f : .23f, sharp ? .27f : .53f)
                };
                (sharp ? sparks : fragments).Emit(particle, 1);
            }
            var core = new ParticleSystem.EmitParams
            {
                position = point + outward * .035f,
                startColor = flash,
                startSize = heavy ? .44f : .27f,
                startLifetime = .13f,
                velocity = outward * .17f
            };
            fragments.Emit(core, 1);
        }

        internal static void Burst(ParticleSystem system, Vector3 origin, Vector3 normal, bool strong)
        {
            if (!system) return;
            system.Play();
            int count = strong ? 24 : 15;
            for (int i = 0; i < count; i++)
            {
                bool spark = i % 3 != 0;
                Vector3 heading = (normal * (spark ? .95f : .4f) + Random.insideUnitSphere * .86f
                    + Vector3.up * .24f).normalized;
                var particle = new ParticleSystem.EmitParams
                {
                    position = origin + normal * .035f + Random.insideUnitSphere * .045f,
                    velocity = heading * Random.Range(spark ? 1.6f : .45f, spark ? 4.5f : 1.35f),
                    startColor = spark ? new Color(1f, .68f, .38f, .95f) : new Color(.55f, .59f, .54f, .67f),
                    startSize = spark ? Random.Range(.038f, .076f) : Random.Range(.085f, .16f),
                    startLifetime = spark ? Random.Range(.16f, .32f) : Random.Range(.25f, .48f)
                };
                system.Emit(particle, 1);
            }
        }
    }
}
