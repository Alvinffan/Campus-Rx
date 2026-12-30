using System.Collections.Generic;
using CampusRx.Core;
using UnityEngine;

namespace CampusRx.Audio
{
    /// <summary>
    /// Procedural one-shot sounds for events (no audio files): 发令枪, crowd cheer, 鞭炮, applause and a page swish for
    /// story cards. Played 2D through one hidden AudioSource (created on first use), scaled by the effects volume.
    /// </summary>
    public static class EventSfx
    {
        public enum Kind { Pistol, Cheer, Firecrackers, Applause, Page }

        const int Sr = 22050;
        static AudioSource source;
        static readonly Dictionary<Kind, AudioClip> clips = new Dictionary<Kind, AudioClip>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { source = null; clips.Clear(); }

        public static void Play(Kind kind, float volume = 1f)
        {
            if (!Application.isPlaying) return;
            if (source == null)
            {
                var go = new GameObject("EventSfx") { hideFlags = HideFlags.HideInHierarchy };
                Object.DontDestroyOnLoad(go);
                source = go.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.spatialBlend = 0f;
                source.ignoreListenerPause = true;
            }
            if (!clips.TryGetValue(kind, out var clip) || clip == null) clips[kind] = clip = Make(kind);
            source.PlayOneShot(clip, volume * GameSettings.MasterVolume * GameSettings.EffectsVolume);
        }

        static AudioClip Make(Kind kind)
        {
            switch (kind)
            {
                case Kind.Pistol: return Pistol();
                case Kind.Cheer: return Cheer();
                case Kind.Firecrackers: return Firecrackers();
                case Kind.Applause: return Applause(1.6f, 40);
                default: return Page();
            }
        }

        static AudioClip Clip(string name, float[] d)
        {
            float max = 0f;
            foreach (float v in d) max = Mathf.Max(max, Mathf.Abs(v));
            if (max > 1e-5f) for (int i = 0; i < d.Length; i++) d[i] *= 0.9f / max;
            var c = AudioClip.Create(name, d.Length, 1, Sr, false);
            c.SetData(d, 0);
            return c;
        }

        /// <summary>A sharp crack: white noise with a very fast attack and a short echoing tail.</summary>
        static AudioClip Pistol()
        {
            var rng = new System.Random(3);
            var d = new float[(int)(1.2f * Sr)];
            float lp = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Sr;
                float n = (float)(rng.NextDouble() * 2 - 1);
                lp += (n - lp) * 0.5f;
                float env = Mathf.Exp(-t * 28f) + 0.25f * Mathf.Exp(-(t - 0.18f) * 9f) * (t > 0.18f ? 1f : 0f);
                d[i] = (t < 0.004f ? t / 0.004f : 1f) * env * (n * 0.6f + lp * 0.4f);
            }
            return Clip("Sfx_Pistol", d);
        }

        /// <summary>Crowd cheer: band-limited noise swelling and fading, with a few whoops.</summary>
        static AudioClip Cheer()
        {
            var rng = new System.Random(8);
            float len = 2.8f;
            var d = new float[(int)(len * Sr)];
            float a = 0f, b = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Sr;
                float n = (float)(rng.NextDouble() * 2 - 1);
                a += (n - a) * 0.18f; b += (a - b) * 0.18f; // ~ voice band
                float swell = Mathf.SmoothStep(0f, 1f, t / 0.5f) * Mathf.SmoothStep(0f, 1f, (len - t) / 1.4f);
                float flutter = 0.75f + 0.25f * Mathf.Sin(t * 13f) * Mathf.Sin(t * 5.3f);
                d[i] = (a - b) * 3f * swell * flutter;
            }
            for (int w = 0; w < 6; w++) // whoops
            {
                float t0 = 0.3f + (float)rng.NextDouble() * 1.6f, f0 = 500f + (float)rng.NextDouble() * 400f;
                int s0 = (int)(t0 * Sr), n = (int)(0.35f * Sr);
                for (int i = 0; i < n && s0 + i < d.Length; i++)
                {
                    float t = i / (float)Sr, f = f0 * (1f + t * 1.2f);
                    d[s0 + i] += 0.18f * Mathf.Sin(2f * Mathf.PI * f * t) * Mathf.Sin(Mathf.PI * t / 0.35f);
                }
            }
            return Clip("Sfx_Cheer", d);
        }

        /// <summary>鞭炮: a rapid irregular string of pops, then a few big bangs.</summary>
        static AudioClip Firecrackers()
        {
            var rng = new System.Random(15);
            float len = 3f;
            var d = new float[(int)(len * Sr)];
            float t = 0.05f;
            while (t < 2.2f)
            {
                Pop(d, t, 0.4f + (float)rng.NextDouble() * 0.6f, 0.02f, rng);
                t += 0.025f + (float)rng.NextDouble() * 0.05f;
            }
            for (int k = 0; k < 3; k++) Pop(d, 2.3f + k * 0.22f, 1.4f, 0.06f, rng);
            return Clip("Sfx_Firecrackers", d);
        }

        static void Pop(float[] d, float at, float amp, float decay, System.Random rng)
        {
            int s0 = (int)(at * Sr), n = (int)(decay * 6f * Sr);
            for (int i = 0; i < n && s0 + i < d.Length; i++)
            {
                float t = i / (float)Sr;
                d[s0 + i] += amp * Mathf.Exp(-t / decay) * (float)(rng.NextDouble() * 2 - 1);
            }
        }

        /// <summary>Applause: many short claps at random times, swelling then thinning.</summary>
        static AudioClip Applause(float len, int clappers)
        {
            var rng = new System.Random(21);
            var d = new float[(int)(len * Sr)];
            for (int c = 0; c < clappers; c++)
            {
                float rate = 3.5f + (float)rng.NextDouble() * 2f, t = (float)rng.NextDouble() * 0.3f;
                float stop = len * (0.55f + (float)rng.NextDouble() * 0.4f);
                while (t < stop)
                {
                    Pop(d, t, 0.25f + (float)rng.NextDouble() * 0.2f, 0.008f, rng);
                    t += 1f / rate * (0.85f + (float)rng.NextDouble() * 0.3f);
                }
            }
            return Clip("Sfx_Applause", d);
        }

        /// <summary>Page turn: a soft filtered noise swish.</summary>
        static AudioClip Page()
        {
            var rng = new System.Random(5);
            float len = 0.32f;
            var d = new float[(int)(len * Sr)];
            float lp = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)Sr;
                float n = (float)(rng.NextDouble() * 2 - 1);
                lp += (n - lp) * (0.15f + 0.5f * t / len);
                d[i] = (n - lp) * Mathf.Sin(Mathf.PI * t / len) * 0.5f;
            }
            return Clip("Sfx_Page", d);
        }
    }
}
