using UnityEngine;

namespace LastLight
{
    [DisallowMultipleComponent]
    internal sealed class LastLightFireSound : MonoBehaviour
    {
        private Light flame;
        private AudioSource voice;
        private float nextCheck;
        private const float AudibleRadius = 13f;

        internal static void Attach(Light light)
        {
            if (!light || light.TryGetComponent<LastLightFireSound>(out _)) return;
            var sound = light.gameObject.AddComponent<LastLightFireSound>();
            sound.flame = light;
        }

        private void Update()
        {
            if (Time.unscaledTime < nextCheck) return;
            nextCheck = Time.unscaledTime + .28f;
            Camera camera = Camera.main;
            bool close = camera && (camera.transform.position - transform.position).sqrMagnitude <= AudibleRadius * AudibleRadius;
            if (!close || !flame || !flame.isActiveAndEnabled || Time.timeScale == 0f)
            {
                if (voice && voice.isPlaying) voice.Stop();
                return;
            }
            if (!voice)
            {
                var clip = Resources.Load<AudioClip>("LastLightAmbience/wood-fire");
                if (!clip) { enabled = false; return; }
                voice = gameObject.AddComponent<AudioSource>();
                voice.clip = clip;
                voice.loop = true;
                voice.playOnAwake = false;
                voice.spatialBlend = 1f;
                voice.rolloffMode = AudioRolloffMode.Linear;
                voice.minDistance = 1.6f;
                voice.maxDistance = AudibleRadius;
                voice.dopplerLevel = 0f;
            }
            voice.volume = Mathf.Lerp(.32f, .57f, Mathf.InverseLerp(.5f, 2.2f, flame.intensity));
            if (!voice.isPlaying)
            {
                voice.time = Random.Range(0f, voice.clip.length);
                voice.Play();
            }
        }

        private void OnDisable()
        {
            if (voice) voice.Stop();
        }
    }
}
