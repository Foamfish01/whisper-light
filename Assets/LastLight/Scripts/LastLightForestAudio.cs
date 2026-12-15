using UnityEngine;

namespace LastLight
{
    internal sealed class LastLightForestAudio
    {
        private readonly AudioSource[] air = new AudioSource[2];
        private readonly AudioSource cicada;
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
            nextCall = Time.unscaledTime + 4f;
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
                cover = Physics.Raycast(listener, Vector3.up, 4.5f, ~0, QueryTriggerInteraction.Ignore)
                    ? .24f : Mathf.Lerp(1f, .43f, Mathf.InverseLerp(5f, 19f, height));
            }
            gain = Mathf.MoveTowards(gain, playing ? cover * (combat ? .18f : .34f) : 0f, dt * .33f);
            AudioSource active = air[current];
            AudioSource alternate = air[1 - current];
            if (active.clip && playing && !active.isPlaying && !alternate.isPlaying) active.Play();
            if (active.clip && active.isPlaying)
            {
                float blend = Mathf.InverseLerp(active.clip.length - 1.25f, active.clip.length - .07f, active.time);
                if (playing && blend > 0f && !alternate.isPlaying) alternate.Play();
                active.volume = gain * (1f - blend);
                alternate.volume = gain * blend;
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

            nextCall = now + Random.Range(11f, 25f);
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
    }
}
