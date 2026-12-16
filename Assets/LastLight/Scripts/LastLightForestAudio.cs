using UnityEngine;

namespace LastLight
{
    internal sealed class LastLightForestAudio
    {
        private readonly AudioSource[] air = new AudioSource[2];
        private readonly AudioSource cicada;
        private readonly AudioSource gust, water;
        private static readonly Vector3 Crossing = new Vector3(1263f, 0f, 1655f);
        private float nextWind, nextWater, gustDuration, waterDuration, gustStart, waterStart;
        private Vector3 windPosition, riverPosition;
        private float windExposure, windGain;
        private readonly AudioClip call;
        private readonly Terrain terrain;
        private Vector3 callPosition;
        private int current;
        private float gain, cover, nextCoverCheck, nextCall, callStarted, callDuration;

        internal LastLightForestAudio(Transform owner, Terrain ground)
        {
            terrain = ground;
            var breeze = Resources.Load<AudioClip>("LastLightAmbience/breeze");
            for (int i = 0; i < air.Length; i++)
            {
                air[i] = Make(owner, "Forest ambience", false);
                air[i].clip = breeze;
            }
            cicada = Make(owner, "Forest cicada", true);
            call = Resources.Load<AudioClip>("LastLightAmbience/cicada");
            gust = Make(owner, "林梢过风", true);
            gust.clip = Resources.Load<AudioClip>("LastLightAmbience/gust-take");
            gust.minDistance = 8f;
            water = Make(owner, "浅湾水声", true);
            water.clip = Resources.Load<AudioClip>("LastLightAmbience/river");
            riverPosition = Crossing;
            if (ground) riverPosition.y = ground.SampleHeight(Crossing) + ground.transform.position.y + .7f;
            nextCall = Time.unscaledTime + 4f;
            nextWind = Time.unscaledTime + 8f;
        }

        private static AudioSource Make(Transform owner, string name, bool spatial)
        {
            var emitter = new GameObject(name);
            emitter.transform.SetParent(owner, false);
            var source = emitter.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.volume = 0f;
            source.spatialBlend = spatial ? 1f : 0f;
            source.dopplerLevel = 0f;
            source.minDistance = 4f;
            source.maxDistance = 31f;
            source.rolloffMode = AudioRolloffMode.Linear;
            return source;
        }

        internal void Tick(Vector3 listener, bool playing, bool combat, float dt)
        {
            float now = Time.unscaledTime;
            if (playing && now >= nextCoverCheck)
            {
                nextCoverCheck = now + .32f;
                float height = terrain ? listener.y - terrain.SampleHeight(listener) - terrain.transform.position.y : 1.5f;
                bool indoors = Physics.Raycast(listener, Vector3.up, 4.5f, ~0, QueryTriggerInteraction.Ignore);
                float high = Mathf.InverseLerp(5f, 19f, height);
                cover = indoors ? .24f : Mathf.Lerp(1f, .43f, high);
                windExposure = indoors ? .14f : Mathf.Lerp(.73f, 1.15f, high);
            }
            gain = Mathf.MoveTowards(gain, playing ? cover * (combat ? .18f : .34f) : 0f, dt * .33f);
            float breezeGain = gain * (.91f + .09f * Mathf.Sin(.29f * now) + .06f * Mathf.Sin(.61f * now));
            windGain = Mathf.MoveTowards(windGain, playing ? windExposure * (combat ? .13f : .28f) : 0f, dt * .29f);
            TickLandscape(listener, playing, combat, now);
            AudioSource active = air[current];
            AudioSource alternate = air[1 - current];
            if (active.clip && playing && !active.isPlaying && !alternate.isPlaying) active.Play();
            if (active.clip && active.isPlaying)
            {
                float blend = Mathf.InverseLerp(active.clip.length - 1.25f, active.clip.length - .07f, active.time);
                if (playing && blend > 0f && !alternate.isPlaying) alternate.Play();
                active.volume = breezeGain * (1f - blend);
                alternate.volume = breezeGain * blend;
                if (alternate.isPlaying && blend > .97f)
                {
                    active.Stop();
                    current = 1 - current;
                }
            }
            else if (alternate.isPlaying) current = 1 - current;
            if (!playing && gain < .002f)
            {
                air[0].Stop();
                air[1].Stop();
            }

            if (cicada.isPlaying)
            {
                cicada.transform.position = callPosition;
                float elapsed = now - callStarted;
                cicada.volume = gain * 1.03f * Mathf.Min(Mathf.InverseLerp(0f, .55f, elapsed),
                    1f - Mathf.InverseLerp(callDuration - 1.35f, callDuration, elapsed));
                if (elapsed >= callDuration || !playing && gain < .003f) cicada.Stop();
            }
            if (!playing || combat || cover < .55f || now < nextCall || !call) return;

            nextCall = now + Random.Range(9f, 20f);
            Vector2 direction = Random.insideUnitCircle.normalized;
            Vector3 point = listener + new Vector3(direction.x, 0f, direction.y) * Random.Range(7f, 15f);
            if (terrain) point.y = terrain.SampleHeight(point) + terrain.transform.position.y + Random.Range(3f, 5f);
            callPosition = point;
            cicada.transform.position = point;
            cicada.clip = call;
            callDuration = Random.Range(4.8f, 7.2f);
            cicada.time = Random.Range(.3f, Mathf.Max(.3f, call.length - callDuration - .25f));
            callStarted = now;
            cicada.volume = 0f;
            cicada.Play();
        }

        private static void Excerpt(AudioSource source, Vector3 point, float duration)
        {
            source.transform.position = point;
            source.time = Random.Range(.1f, Mathf.Max(.1f, source.clip.length - duration - .2f));
            source.volume = 0f;
            source.Play();
        }

        private static void Shape(AudioSource source, Vector3 point, float age, float duration, float level)
        {
            if (!source.isPlaying) return;
            source.transform.position = point; // Keep the emitter at its world anchor while the listener walks.
            float edge = Mathf.Clamp01(Mathf.Min(age / 1.9f, (duration - age) / 2.8f));
            source.volume = level * Mathf.SmoothStep(0f, 1f, edge);
            if (age >= duration || level < .001f) source.Stop();
        }

        private void TickLandscape(Vector3 listener, bool playing, bool combat, float now)
        {
            if (playing && !combat && gust.clip && windExposure > .4f && now >= nextWind)
            {
                gustStart = now;
                gustDuration = Random.Range(7.5f, 12f);
                nextWind = now + gustDuration + Random.Range(9f, 22f);
                windPosition = listener + new Vector3(Random.value > .5f ? 8f : -8f, 5f, Random.Range(-5f, 5f));
                Excerpt(gust, windPosition, gustDuration);
            }
            if (playing && !combat && water.clip && now >= nextWater && (riverPosition - listener).sqrMagnitude < 27f * 27f)
            {
                waterStart = now;
                waterDuration = Random.Range(14f, 23f);
                nextWater = now + waterDuration + Random.Range(2f, 6f);
                Excerpt(water, riverPosition, waterDuration);
            }
            Shape(gust, windPosition, now - gustStart, gustDuration, windGain);
            Shape(water, riverPosition, now - waterStart, waterDuration, gain * 1.17f);
        }
    }
}
