using UnityEngine;

namespace CampusRx.Audio
{
    /// <summary>
    /// Procedural placeholder sounds (no audio files needed): a four-note school chime, bird chirps, a cricket loop, a canteen murmur,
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

        /// <summary>
        /// Seamless 8 s canteen murmur: a dozen "voices" (noise through two formant resonators, gated into syllables
        /// and phrases) plus occasional dish and tray clinks. The tail is cross-faded into the head so it loops.
        /// </summary>
        public static AudioClip CanteenLoop(int sr)
        {
            float len = 8f, fade = 1f;
            int n = Mathf.CeilToInt(len * sr), total = n + Mathf.CeilToInt(fade * sr);
            var d = new float[total];
            var rng = new System.Random(4242);
            float R() => (float)rng.NextDouble();
            for (int v = 0; v < 12; v++)
            {
                float f1 = 350f + 500f * R(), f2 = 1100f + 1100f * R();
                float syl = 3.5f + 2.5f * R();            // syllables per second
                float gain = 0.4f + 0.6f * R();
                float y1 = 0, y2 = 0, z1 = 0, z2 = 0;
                float r = 0.985f;
                float c1 = 2f * r * Mathf.Cos(2f * Mathf.PI * f1 / sr), c2 = 2f * r * Mathf.Cos(2f * Mathf.PI * f2 / sr), rr = r * r;
                float phraseEnd = 0f, pauseEnd = R() * 2f;
                bool speaking = false;
                for (int i = 0; i < total; i++)
                {
                    float t = i / (float)sr;
                    if (speaking && t > phraseEnd) { speaking = false; pauseEnd = t + 0.3f + 1.5f * R(); }
                    else if (!speaking && t > pauseEnd) { speaking = true; phraseEnd = t + 0.8f + 2.2f * R(); }
                    float env = speaking ? Mathf.Pow(Mathf.Abs(Mathf.Sin(Mathf.PI * syl * t + v)), 1.5f) : 0f;
                    float x = (R() * 2f - 1f) * env;
                    float y = x + c1 * y1 - rr * y2; y2 = y1; y1 = y;
                    float z = x + c2 * z1 - rr * z2; z2 = z1; z1 = z;
                    d[i] += gain * (y * 0.06f + z * 0.03f);
                }
            }
            // Dish / tray clinks.
            for (int k = 0; k < 14; k++)
            {
                int start = (int)(R() * (total - sr * 0.4f));
                float f = 1800f + 2600f * R(), amp = 0.25f + 0.4f * R(), decay = 18f + 20f * R();
                for (int i = 0; i < (int)(0.4f * sr); i++)
                {
                    float t = i / (float)sr;
                    float e = Mathf.Exp(-t * decay);
                    d[start + i] += amp * e * (Mathf.Sin(2f * Mathf.PI * f * t) + 0.5f * Mathf.Sin(2f * Mathf.PI * f * 2.76f * t));
                }
            }
            // Fold the extra second back over the start so the loop point is seamless.
            int fn = total - n;
            var outp = new float[n];
            for (int i = 0; i < n; i++) outp[i] = d[i];
            for (int i = 0; i < fn; i++)
            {
                float a = i / (float)fn;
                outp[i] = d[i] * a + d[n + i] * (1f - a);
            }
            return Make("Synth_Canteen", outp, sr);
        }

        /// <summary>Campus radio jingle: four soft rising chime notes (C E G C), like a PA "ding-dong".</summary>
        /// <summary>Seamless 6 s rain: soft low rumble + bright hiss + scattered drop ticks, tail cross-faded into the head.</summary>
        public static AudioClip RainLoop(int sr)
        {
            float len = 6f, fade = 0.5f;
            int n = Mathf.CeilToInt(len * sr), f = Mathf.CeilToInt(fade * sr);
            var d = new float[n + f];
            var rng = new System.Random(777);
            float lp = 0f, lp2 = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float w = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += (w - lp) * 0.05f;            // low rumble
                lp2 += (w - lp2) * 0.5f;           // hiss (w - lp2 = high-passed)
                d[i] = lp * 0.9f + (w - lp2) * 0.18f;
            }
            for (int k = 0; k < 220; k++)          // drops on leaves and paving
            {
                int at = rng.Next(d.Length - 2000);
                float amp = 0.05f + (float)rng.NextDouble() * 0.12f, freq = 1800f + (float)rng.NextDouble() * 2600f;
                for (int j = 0; j < 600; j++)
                    d[at + j] += amp * Mathf.Exp(-j / 90f) * Mathf.Sin(2f * Mathf.PI * freq * j / sr);
            }
            var outp = new float[n];
            for (int i = 0; i < n; i++)
            {
                outp[i] = d[i];
                if (i < f) { float a = i / (float)f; outp[i] = d[i] * a + d[n + i] * (1f - a); }
            }
            return Make("Synth_Rain", outp, sr);
        }

        /// <summary>Seamless 8 s early-morning street: distant traffic rumble, two cars passing, faint footsteps; tail cross-faded into the head.</summary>
        public static AudioClip CityLoop(int sr)
        {
            float len = 8f, fade = 0.6f;
            int n = Mathf.CeilToInt(len * sr), f = Mathf.CeilToInt(fade * sr);
            var d = new float[n + f];
            var rng = new System.Random(1717);
            float lp = 0f, lp2 = 0f, bp = 0f, bpl = 0f;
            float[] cars = { 1.6f, 5.4f };
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)sr;
                float w = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += (w - lp) * 0.01f;            // far traffic: very low rumble
                lp2 += (lp - lp2) * 0.04f;
                bpl += (w - bpl) * 0.12f;          // tyre hiss band for passing cars
                bp += (bpl - bp) * 0.35f;
                float pass = 0f;
                foreach (float c in cars) { float x = (t - c) / 1.1f; pass += Mathf.Exp(-x * x * 2.2f); }
                d[i] = lp2 * 9f * (0.85f + 0.15f * Mathf.Sin(t * 0.9f)) + (bpl - bp) * 0.55f * pass + 0.02f * Mathf.Sin(2f * Mathf.PI * 62f * t) * pass;
            }
            for (int k = 0; k < 14; k++)           // scattered footsteps on pavement
            {
                int at = Mathf.RoundToInt((0.3f + k * 0.52f + (float)rng.NextDouble() * 0.08f) * sr);
                float amp = 0.07f + (float)rng.NextDouble() * 0.04f;
                float l = 0f;
                for (int j = 0; j < sr / 25 && at + j < d.Length; j++)
                {
                    l += ((float)(rng.NextDouble() * 2.0 - 1.0) - l) * 0.3f;
                    d[at + j] += amp * l * Mathf.Exp(-j / (sr * 0.008f));
                }
            }
            var outp = new float[n];
            for (int i = 0; i < n; i++)
            {
                outp[i] = d[i];
                if (i < f) { float a = i / (float)f; outp[i] = d[i] * a + d[n + i] * (1f - a); }
            }
            return Make("Synth_City", outp, sr);
        }

        public static AudioClip BroadcastJingle(int sr)
        {
            int[] notes = { 72, 76, 79, 84 };
            float step = 0.32f, len = notes.Length * step + 1.4f;
            var d = new float[Mathf.CeilToInt(len * sr)];
            for (int k = 0; k < notes.Length; k++)
            {
                float f = Midi(notes[k]);
                int start = Mathf.RoundToInt(k * step * sr);
                for (int i = start; i < d.Length; i++)
                {
                    float t = (i - start) / (float)sr;
                    float env = Mathf.Min(1f, t * 60f) * Mathf.Exp(-t * 2.6f);
                    d[i] += env * (Mathf.Sin(2f * Mathf.PI * f * t) + 0.25f * Mathf.Sin(4f * Mathf.PI * f * t));
                }
            }
            return Make("Synth_Broadcast", d, sr);
        }

        /// <summary>A footstep scuff: low thump plus a short burst of filtered noise.</summary>
        public static AudioClip Footstep(int variant, int sr)
        {
            var rng = new System.Random(variant * 17 + 3);
            int n = Mathf.CeilToInt(0.14f * sr);
            var d = new float[n];
            float lp = 0f;
            float k = 0.07f + 0.02f * variant; // darker: a soft scuff rather than a click
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)sr;
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += (noise - lp) * k; // one-pole low-pass
                d[i] = (lp * 1.4f * Mathf.Exp(-t * 38f) + 0.35f * Mathf.Sin(2f * Mathf.PI * (90f + 15f * variant) * t) * Mathf.Exp(-t * 60f)) * Mathf.Min(1f, t * 220f);
            }
            return Make("Synth_Step" + variant, d, sr);
        }

        /// <summary>Two-note rising ping (phone message).</summary>
        public static AudioClip Notify(int sr) => TwoTone("Synth_Notify", Midi(84), Midi(91), 0.09f, sr);

        /// <summary>Soft single pop (toasts).</summary>
        /// <summary>Black swan: two bugling honks (a rising nasal whistle, rich in harmonics), about 1.2 s.</summary>
        public static AudioClip SwanHonks(int sr)
        {
            float len = 1.25f;
            var d = new float[Mathf.CeilToInt(len * sr)];
            foreach (var (start, dur, f0, f1) in new[] { (0.02f, 0.34f, 560f, 760f), (0.62f, 0.42f, 600f, 820f) })
            {
                int s0 = Mathf.RoundToInt(start * sr), n = Mathf.CeilToInt(dur * sr);
                float phase = 0f;
                for (int i = 0; i < n && s0 + i < d.Length; i++)
                {
                    float u = i / (float)n;
                    float f = Mathf.Lerp(f0, f1, Mathf.Sqrt(u)) * (1f + 0.012f * Mathf.Sin(u * 60f));
                    phase += 2f * Mathf.PI * f / sr;
                    float env = Mathf.Min(1f, u * 18f) * Mathf.Pow(1f - u, 0.6f);
                    float v = Mathf.Sin(phase) + 0.7f * Mathf.Sin(2f * phase) + 0.55f * Mathf.Sin(3f * phase)
                            + 0.35f * Mathf.Sin(4f * phase) + 0.15f * Mathf.Sin(6f * phase);
                    d[s0 + i] += env * v;
                }
            }
            return Make("Synth_SwanHonks", d, sr);
        }

        /// <summary>A cat's "mi-aow": pitch rises then falls, vowel colour from bright to dark, about 0.7 s.</summary>
        public static AudioClip CatMeow(int sr)
        {
            float len = 0.75f;
            var d = new float[Mathf.CeilToInt(len * sr)];
            float phase = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float u = i / (float)d.Length;
                float f = 480f + 380f * Mathf.Sin(Mathf.Clamp01(u * 1.3f) * Mathf.PI) - 60f * u;
                phase += 2f * Mathf.PI * f / sr;
                float bright = Mathf.Lerp(1f, 0.25f, u);           // i -> a -> u
                float env = Mathf.Min(1f, u * 12f) * Mathf.Pow(1f - u, 1.2f);
                float v = Mathf.Sin(phase) + bright * 0.8f * Mathf.Sin(2f * phase) + bright * 0.6f * Mathf.Sin(3f * phase)
                        + bright * bright * 0.4f * Mathf.Sin(4f * phase);
                d[i] = env * v;
            }
            return Make("Synth_CatMeow", d, sr);
        }

        public static AudioClip Toast(int sr) => TwoTone("Synth_Toast", Midi(79), 0f, 0.07f, sr);

        // ------------------------------------------------------------------ prologue (开场动画)

        /// <summary>Phone alarm: three groups of four quick beeps.</summary>
        public static AudioClip Alarm(int sr)
        {
            float beep = 0.07f, gap = 0.06f, group = 4 * (beep + gap) + 0.35f;
            var d = new float[Mathf.CeilToInt((3 * group + 0.3f) * sr)];
            float f = Midi(93);
            for (int g = 0; g < 3; g++)
                for (int k = 0; k < 4; k++)
                {
                    int s0 = Mathf.RoundToInt((g * group + k * (beep + gap)) * sr), n = Mathf.RoundToInt(beep * sr);
                    for (int i = 0; i < n && s0 + i < d.Length; i++)
                    {
                        float t = i / (float)sr, env = Mathf.Min(1f, t * 400f) * Mathf.Min(1f, (beep - t) * 400f);
                        d[s0 + i] += env * (Mathf.Sign(Mathf.Sin(2f * Mathf.PI * f * t)) * 0.35f + Mathf.Sin(2f * Mathf.PI * f * t) * 0.65f);
                    }
                }
            return Make("Synth_Alarm", d, sr);
        }

        /// <summary>Seamless 4 s subway ride: low rumble with a slow swell and rail-joint clacks.</summary>
        public static AudioClip TrainLoop(int sr)
        {
            float len = 4f;
            int n = Mathf.CeilToInt(len * sr);
            var d = new float[n];
            var rng = new System.Random(4242);
            float lp = 0f, lp2 = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)sr;
                float w = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += (w - lp) * 0.02f;
                lp2 += (lp - lp2) * 0.05f;
                float swell = 0.75f + 0.25f * Mathf.Sin(2f * Mathf.PI * t / len);
                d[i] = (lp2 * 6f + lp * 1.2f) * swell + 0.05f * Mathf.Sin(2f * Mathf.PI * 55f * t);
            }
            float[] clacks = { 0.3f, 0.45f, 2.3f, 2.45f };
            foreach (float c in clacks)
            {
                int s0 = Mathf.RoundToInt(c * sr);
                for (int i = 0; i < sr / 8 && s0 + i < n; i++)
                {
                    float t = i / (float)sr;
                    d[s0 + i] += 0.5f * Mathf.Exp(-t * 40f) * (Mathf.Sin(2f * Mathf.PI * 120f * t) + 0.4f * (float)(rng.NextDouble() * 2.0 - 1.0));
                }
            }
            return Make("Synth_Train", d, sr);
        }

        /// <summary>Seamless 3 s of keyboard typing: short plastic clicks in irregular bursts.</summary>
        public static AudioClip TypingLoop(int sr)
        {
            int n = 8 * sr;
            var d = new float[n];
            var rng = new System.Random(99);
            float t0 = 0.05f;
            while (t0 < 7.6f)
            {
                int s0 = Mathf.RoundToInt(t0 * sr);
                float f = 1800f + (float)rng.NextDouble() * 1500f, amp = 0.4f + (float)rng.NextDouble() * 0.6f;
                bool space = rng.NextDouble() < 0.12;
                for (int i = 0; i < sr / 30 && s0 + i < n; i++)
                {
                    float t = i / (float)sr;
                    float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                    d[s0 + i] += amp * Mathf.Exp(-t * (space ? 120f : 260f)) * (noise * 0.6f + Mathf.Sin(2f * Mathf.PI * (space ? 400f : f) * t) * 0.4f);
                }
                // short, tired bursts of a few keys with long pauses in between
                t0 += rng.NextDouble() < 0.3 ? 0.9f + (float)rng.NextDouble() * 1.1f : 0.16f + (float)rng.NextDouble() * 0.14f;
            }
            return Make("Synth_Typing", d, sr);
        }

        /// <summary>One wall-clock tick.</summary>
        public static AudioClip ClockTick(int sr)
        {
            var d = new float[sr / 10];
            var rng = new System.Random(5);
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)sr;
                d[i] = Mathf.Exp(-t * 300f) * ((float)(rng.NextDouble() * 2.0 - 1.0) * 0.5f + Mathf.Sin(2f * Mathf.PI * 3200f * t) * 0.5f);
            }
            return Make("Synth_Tick", d, sr);
        }

        /// <summary>A soft, slowly rolled major-ninth chord (warm electric-piano tone): the moment the petal appears.</summary>
        public static AudioClip WarmChord(int sr)
        {
            int[] notes = { 50, 57, 62, 66, 69, 76 }; // D2 A2 D3 F#3 A3 E4
            float len = 7f;
            var d = new float[Mathf.CeilToInt(len * sr)];
            for (int k = 0; k < notes.Length; k++)
            {
                float f = Midi(notes[k]);
                int s0 = Mathf.RoundToInt(k * 0.22f * sr);
                for (int i = s0; i < d.Length; i++)
                {
                    float t = (i - s0) / (float)sr;
                    float env = Mathf.Min(1f, t * 30f) * Mathf.Exp(-t * 0.55f);
                    float v = Mathf.Sin(2f * Mathf.PI * f * t + 0.6f * Mathf.Sin(2f * Mathf.PI * f * 2f * t) * Mathf.Exp(-t * 2f));
                    d[i] += env * v * (k == 0 ? 0.7f : 0.5f);
                }
            }
            return Make("Synth_WarmChord", d, sr);
        }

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
