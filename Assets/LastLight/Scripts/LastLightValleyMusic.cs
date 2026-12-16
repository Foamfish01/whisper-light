using UnityEngine;

namespace LastLight
{
    // A shuffled deck keeps a whole round between repeats, including across round boundaries.
    internal sealed class LastLightValleyMusic
    {
        private static readonly string[] Tracks = { "Forest", "Scarlet", "Solemn", "Tranquility" };
        private readonly int[] order = { 0, 1, 2, 3 };
        private readonly System.Random rng = new System.Random();
        private readonly AudioSource voice;
        private ResourceRequest loading;
        private int cursor = Tracks.Length, last = -1;
        private float rest, envelope, attention = 1f, startup;
        private bool running, suspended, heard;
        private int choice;

        internal LastLightValleyMusic(Transform parent)
        {
            var holder = new GameObject("谷中行歌");
            holder.transform.SetParent(parent, false);
            voice = holder.AddComponent<AudioSource>();
            voice.spatialBlend = 0f;
            voice.playOnAwake = voice.loop = false;
            voice.priority = 104;
            voice.volume = 0;
            rest = 10f + (float)rng.NextDouble() * 6f;
        }

        private int Take()
        {
            if(choice>0)return last=choice-1;
            if (cursor == order.Length)
            {
                for (int i = order.Length - 1; i > 0; --i)
                {
                    int j = rng.Next(i + 1);
                    (order[i], order[j]) = (order[j], order[i]);
                }
                if (order[0] == last)
                {
                    int swap = rng.Next(1, order.Length);
                    (order[0], order[swap]) = (order[swap], order[0]);
                }
                cursor = 0;
            }
            return last = order[cursor++];
        }

        private void Finish()
        {
            voice.Stop();
            voice.clip = null;
            voice.volume = 0f;
            rest = 38f + 37f * (float)rng.NextDouble();
            running = suspended = heard = false;
            startup = 0f;
        }

        internal void Tick(bool play, bool combat, float volume, float dt, int pick)
        {
            if (!voice) return;
            if(choice!=pick)
            {
                voice.volume=Mathf.MoveTowards(voice.volume,0f,dt*1.15f);
                if(voice.volume>0f)return;
                // Do not let a slow previous async request take over a later selection.
                loading=null;
                Finish();
                choice=pick;
                rest=.15f;
                cursor=order.Length;
            }
            bool listen = play && volume > 0f;
            if (!running)
            {
                if (!listen || (combat && choice==0)) return;
                rest -= dt;
                if (rest > 0) return;
                if (loading == null)
                {
                    loading = Resources.LoadAsync<AudioClip>("ValleySongs/" + Tracks[Take()]);
                    return;
                }
                if (!loading.isDone) return;
                var clip = loading.asset as AudioClip;
                loading = null;
                if (!clip || clip.loadState == AudioDataLoadState.Failed) { Finish(); return; }
                voice.clip = clip;
                voice.volume = 0f;
                envelope = 0f;
                voice.Play();
                running = true;
            }
            if (suspended)
            {
                if (!listen) return;
                voice.UnPause();
                suspended = false;
            }
            if (!voice.isPlaying)
            {
                startup += dt;
                if (heard || startup >= 5f || voice.clip.loadState == AudioDataLoadState.Failed) Finish();
                return;
            }
            heard = true;
            envelope = Mathf.MoveTowards(envelope, listen ? 1f : 0f, dt * (listen ? .78f : 2.15f));
            attention = Mathf.MoveTowards(attention, combat ? .27f : 1f, dt * (combat ? 1.5f : .32f));
            float position = voice.time;
            float edge = Mathf.Min(position / (choice>0?1.25f:4.5f), (voice.clip.length - position) / 6f);
            float level = .34f * volume * attention * envelope * Mathf.SmoothStep(0, 1, edge);
            voice.volume = Mathf.MoveTowards(voice.volume, level, dt * .7f);
            if (!listen && envelope <= 0 && voice.volume <= 0)
            {
                voice.Pause();
                suspended = true;
            }
        }

        internal void Stop()
        {
            if (voice) Finish();
            loading = null;
        }
    }
}
