using System.Collections.Generic;
using UnityEngine;

namespace LastLight
{
    internal static class LastLightSfx
    {
        private sealed class Sounds
        {
            internal readonly List<AudioClip> clips = new List<AudioClip>();
            internal int last = -1;
        }

        private static GameObject holder;
        private static Dictionary<string, Sounds> bank;
        private static readonly AudioSource[] local = new AudioSource[8];
        private static readonly AudioSource[] spatial = new AudioSource[10];
        private static int nextLocal, nextVoice;

        internal static void Play(string key, float volume = 1f, float pitchSpread = .045f) =>
            PlayClip(key, volume, pitchSpread, local, nextLocal++, Vector3.zero, false);

        internal static void PlayAt(string key, Vector3 point, float volume, float pitchSpread = .045f) =>
            PlayClip(key, volume, pitchSpread, spatial, nextVoice++, point, true);

        internal static void PlayAfter(string key, float delay, float volume, Vector3? at = null)
        {
            bool world = at.HasValue;
            PlayClip(key, volume, .016f, world ? spatial : local, world ? nextVoice++ : nextLocal++,
                at ?? Vector3.zero, world, delay);
        }

        internal static bool Has(string key) => Find(key) != null;
        internal static AudioClip Clip(string key) => Find(key)?.clips[0];

        private static void PlayClip(string key, float volume, float pitchSpread,
            AudioSource[] voices, int cursor, Vector3 point, bool world, float delay = 0f)
        {
            Sounds set = Find(key);
            if (set == null) return;
            int count = set.clips.Count;
            int choice = Random.Range(0, count > 1 && set.last >= 0 ? count - 1 : count);
            if (count > 1 && set.last >= 0 && choice >= set.last) choice++;
            set.last = choice;
            if (!holder) holder = new GameObject("Last Light SFX");
            int index = (int)((uint)cursor % (uint)voices.Length);
            AudioSource voice = voices[index];
            if (!voice)
            {
                var child = new GameObject(world ? "Spatial foley" : "Player foley");
                child.transform.SetParent(holder.transform, false);
                voice = voices[index] = child.AddComponent<AudioSource>();
                voice.playOnAwake = false;
                voice.spatialBlend = world ? .86f : 0f;
                voice.minDistance = 1.75f;
                voice.maxDistance = 22f;
                voice.rolloffMode = AudioRolloffMode.Linear;
                voice.dopplerLevel = 0f;
            }
            if (world) voice.transform.position = point;
            voice.Stop();
            voice.clip = set.clips[choice];
            voice.pitch = 1f + Random.Range(-pitchSpread, pitchSpread);
            voice.volume = Mathf.Clamp01(volume);
            if (delay > 0f) voice.PlayDelayed(delay);
            else voice.Play();
        }

        private static Sounds Find(string key)
        {
            if (bank == null)
            {
                bank = ReadFolder("LastLightSFX");
                foreach (var pair in ReadFolder("LastLightFoley")) bank[pair.Key] = pair.Value;
            }
            return bank.TryGetValue(key, out Sounds sounds) ? sounds : null;
        }

        private static Dictionary<string, Sounds> ReadFolder(string folder)
        {
            var clips = new Dictionary<string, Sounds>();
            foreach (AudioClip clip in Resources.LoadAll<AudioClip>(folder))
            {
                if (!clip) continue;
                string name = clip.name;
                int cut = name.LastIndexOf('_');
                if (cut <= 0 || !int.TryParse(name.Substring(cut + 1), out _)) cut = name.Length;
                string key = name.Substring(0, cut);
                if (!clips.TryGetValue(key, out Sounds set)) clips[key] = set = new Sounds();
                set.clips.Add(clip);
            }
            return clips;
        }
    }
}
