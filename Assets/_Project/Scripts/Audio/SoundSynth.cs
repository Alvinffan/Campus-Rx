using UnityEngine;

namespace CampusRx.Audio
{
    /// <summary>
    /// Procedural placeholder sounds (no audio files needed): a four-note school chime, bird chirps, a cricket loop,
    /// footstep scuffs and two UI blips. Replace with recordings via <see cref="AudioConfig"/> when available.
    /// </summary>
    public static class SoundSynth
    {
        static float Midi(int n) => 440f * Mathf.Pow(2f, (n - 69) / 12f);

        static AudioClip Make(string name, float[] data, int sr)
        {
            float max = 0f;
            foreach (float v in data) max = Mathf.Max(max, Mathf.Abs(v));
            if (max > 1e-5f)
                for (int i = 0; i < data.Length; i++) data[i] *= 0.9f / max;
            var clip = AudioClip.Create(name, data.Length, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>School bell: two phrases of a four-note chime on a bell-like tone (inharmonic partials).</summary>
        public static AudioClip Bell(int sr)
        {
            int[] notes = { 76, 72, 74, 67, 67, 74, 76, 72 }; // E C D G | G D E C
            float step = 0.62f;
            float len = notes.Length * step + 2.5f;
            var d = new float[Mathf.CeilToInt(len * sr)];
            for (int k = 0; k < notes.Length; k++)
            {
                float f = Midi(notes[k]);
                int s0 = Mathf.RoundToInt((k * step + (k >= 4 ? 0.3f : 0f)) * sr);
                int n = Mathf.Min(d.Length - s0, Mathf.CeilToInt(2.4f * sr));
                for (int i = 0; i < n; i++)
                {
                    float t = i / (float)sr;
                    float env = Mathf.Min(1f, t * 300f);
                    float v = Mathf.Sin(2f * Mathf.PI * f * t) * Mathf.Exp(-t * 1.6f)
                            + 0.5f * Mathf.Sin(2f * Mathf.PI * f * 2.0f * t) * Mathf.Exp(-t * 2.5f)
                            + 0.25f * Mathf.Sin(2f * Mathf.PI * f * 2.76f * t) * Mathf.Exp(-t * 4f)
                            + 0.12f * Mathf.Sin(2f * Mathf.PI * f * 5.4f * t) * Mathf.Exp(-t * 7f);
                    d[s0 + i] += env * v;
                }
            }
            return Make("Synth_Bell", d, sr);
        }

        /// <summary>A bird call: a few fast up/down frequency sweeps. <paramref name="variant"/> picks the song.</summary>
        public static AudioClip Bird(int variant, int sr)
        {
            var rng = new System.Random(variant * 31 + 7);
            int chirps = 2 + rng.Next(4);
            float gap = 0.06f + (float)rng.NextDouble() * 0.08f;
            float chirp = 0.07f + (float)rng.NextDouble() * 0.08f;
            float baseF = 2600f + (float)rng.NextDouble() * 2200f;
            float sweep = ((float)rng.NextDouble() - 0.3f) * 2400f;
            float len = chirps * (chirp + gap) + 0.1f;
            var d = new float[Mathf.CeilToInt(len * sr)];
            float phase = 0f;
            for (int c = 0; c < chirps; c++)
            {
                int s0 = Mathf.RoundToInt(c * (chirp + gap) * sr);
                int n = Mathf.CeilToInt(chirp * sr);
                float fc = baseF * (1f + 0.08f * c * (variant % 2 == 0 ? 1f : -1f));
                for (int i = 0; i < n && s0 + i < d.Length; i++)
                {
                    float u = i / (float)n;
                    float f = fc + sweep * (u - 0.5f) + 300f * Mathf.Sin(u * Mathf.PI * 6f);
                    phase += 2f * Mathf.PI * f / sr;
                    float env = Mathf.Sin(u * Mathf.PI);
                    d[s0 + i] += env * env * Mathf.Sin(phase);
                }
            }
            return Make("Synth_Bird" + variant, d, sr);
        }

        /// <summary>Seamless 4 s loop of crickets: pulsed high tones from a few insects at different rates.</summary>
        public static AudioClip NightLoop(int sr)
        {
            float len = 4f;
            int n = Mathf.CeilToInt(len * sr);
            var d = new float[n];
            float[] freqs = { 4300f, 4700f, 5100f, 3900f };
            float[] rates = { 2.0f, 2.5f, 1.75f, 3.0f }; // chirp trains per second (divide 4 s evenly)
            for (int k = 0; k < freqs.Length; k++)
            {
                float offset = k * 0.137f;
                for (int i = 0; i < n; i++)
                {
                    float t = i / (float)sr;
                    float train = Mathf.Repeat((t + offset) * rates[k], 1f);
                    // three quick pulses at the start of each train
                    float pulse = train < 0.24f ? Mathf.Max(0f, Mathf.Sin(train / 0.24f * 3f * Mathf.PI)) : 0f;
                    d[i] += 0.3f * pulse * Mathf.Sin(2f * Mathf.PI * freqs[k] * t);
                }
            }
            return Make("Synth_Night", d, sr);
        }

        /// <summary>A footstep scuff: low thump plus a short burst of filtered noise.</summary>
        public static AudioClip Footstep(int variant, int sr)
        {
            var rng = new System.Random(variant * 17 + 3);
            int n = Mathf.CeilToInt(0.14f * sr);
            var d = new float[n];
            float lp = 0f;
            float k = 0.18f + 0.05f * variant;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)sr;
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += (noise - lp) * k; // one-pole low-pass
                d[i] = (lp * 1.4f * Mathf.Exp(-t * 45f) + 0.6f * Mathf.Sin(2f * Mathf.PI * (90f + 15f * variant) * t) * Mathf.Exp(-t * 60f)) * Mathf.Min(1f, t * 800f);
            }
            return Make("Synth_Step" + variant, d, sr);
        }

        /// <summary>Two-note rising ping (phone message).</summary>
        public static AudioClip Notify(int sr) => TwoTone("Synth_Notify", Midi(84), Midi(91), 0.09f, sr);

        /// <summary>Soft single pop (toasts).</summary>
        public static AudioClip Toast(int sr) => TwoTone("Synth_Toast", Midi(79), 0f, 0.07f, sr);

        static AudioClip TwoTone(string name, float f1, float f2, float noteLen, int sr)
        {
            float len = (f2 > 0f ? 2f : 1f) * noteLen + 0.25f;
            var d = new float[Mathf.CeilToInt(len * sr)];
            for (int k = 0; k < (f2 > 0f ? 2 : 1); k++)
            {
                float f = k == 0 ? f1 : f2;
                int s0 = Mathf.RoundToInt(k * noteLen * sr);
                for (int i = 0; s0 + i < d.Length; i++)
                {
                    float t = i / (float)sr;
                    d[s0 + i] += Mathf.Min(1f, t * 600f) * Mathf.Exp(-t * 18f) * (Mathf.Sin(2f * Mathf.PI * f * t) + 0.2f * Mathf.Sin(4f * Mathf.PI * f * t));
                }
            }
            return Make(name, d, sr);
        }
    }
}
