using System;

namespace CampusRx.Editor.Story
{
    /// <summary>
    /// Music for the new-game prologue: a slow, soft (felt) piano in B minor over Bm–G–D–A with a string pad that comes in at the
    /// office panel and swells through the rain. It ends on A so the WarmChord (D major) of the petal panel resolves it.
    /// Pure math with no Unity calls, so it can render on a worker thread; build the AudioClip on the main thread
    /// (stereo, interleaved, <see cref="SampleRate"/>).
    /// </summary>
    public static class PrologueScore
    {
        public const int SampleRate = 32000;
        public const int Bars = 12;

        // Arpeggio voicings (MIDI): bass, fifth, octave, third, fifth above.
        static readonly int[][] Chords =
        {
            new[] { 35, 42, 47, 50, 54 }, // Bm
            new[] { 31, 38, 43, 47, 50 }, // G
            new[] { 38, 45, 50, 54, 57 }, // D
            new[] { 33, 40, 45, 49, 52 }, // A
            new[] { 28, 35, 40, 43, 47 }, // Em
            new[] { 33, 40, 45, 50, 52 }, // Asus4
        };
        static readonly int[] Progression = { 0, 1, 2, 3, 0, 1, 2, 3, 4, 1, 5, 3 };

        // Melody: bar, beat, MIDI note, length in beats. Silent over the city; enters on the subway.
        static readonly float[,] Melody =
        {
            { 2, 0, 78, 2 }, { 2, 2, 76, 1 }, { 2, 3, 74, 1 },
            { 3, 0, 73, 3 }, { 3, 3, 69, 1 },
            { 4, 0, 74, 1 }, { 4, 1, 76, 1 }, { 4, 2, 78, 2 },
            { 5, 0, 79, 2 }, { 5, 2, 78, 1 }, { 5, 3, 76, 1 },
            { 6, 0, 78, 3 }, { 6, 3, 74, 1 },
            { 7, 0, 76, 2 }, { 7, 2, 73, 2 },
            { 8, 0, 71, 1 }, { 8, 1, 74, 1 }, { 8, 2, 79, 2 },
            { 9, 0, 78, 1 }, { 9, 1, 76, 1 }, { 9, 2, 74, 2 },
            { 10, 0, 74, 2 }, { 10, 2, 76, 2 },
            { 11, 0, 73, 4 },
        };

        static float Midi(int n) => 440f * (float)Math.Pow(2.0, (n - 69) / 12.0);

        /// <summary>Total length in seconds for a given bar length (the last chord rings on for a few seconds).</summary>
        public static float Length(float barSeconds) => Bars * barSeconds + 5f;

        /// <summary>Render the piece; returns interleaved stereo samples at <see cref="SampleRate"/>.</summary>
        public static float[] Render(float barSeconds)
        {
            int sr = SampleRate;
            int n = (int)(Length(barSeconds) * sr);
            var piano = new float[n];
            var pad = new float[n];
            var rng = new Random(7);
            float beat = barSeconds / 4f;

            for (int bar = 0; bar < Bars; bar++)
            {
                var c = Chords[Progression[bar]];
                float t0 = bar * barSeconds;
                bool last = bar == Bars - 1;
                if (last)
                {
                    // a slowly rolled chord left to ring
                    for (int k = 0; k < c.Length; k++)
                        Piano(piano, sr, t0 + k * 0.09f, c[k], k == 0 ? 0.6f : 0.42f, barSeconds + 3.5f, rng);
                    continue;
                }
                // Bars 1–2 (city): quarter notes only; then a flowing eighth-note arpeggio.
                int[] pattern = { 0, 1, 2, 3, 4, 3, 2, 1 };
                bool sparse = bar < 2;
                float hold = barSeconds - 0.05f; // sustain pedal, lifted at the chord change
                for (int k = 0; k < 8; k++)
                {
                    if (sparse && (k & 1) == 1) continue;
                    float tt = t0 + k * beat * 0.5f + (float)(rng.NextDouble() - 0.5) * 0.02f;
                    float vel = k == 0 ? 0.62f : 0.34f + (float)rng.NextDouble() * 0.08f;
                    if (sparse) vel *= 0.85f;
                    Piano(piano, sr, tt, c[pattern[k]], vel, hold - k * beat * 0.5f, rng);
                }
            }

            for (int i = 0; i < Melody.GetLength(0); i++)
            {
                float t = Melody[i, 0] * barSeconds + Melody[i, 1] * beat + (float)(rng.NextDouble() - 0.5) * 0.03f;
                float len = Melody[i, 3] * beat;
                Piano(piano, sr, t, (int)Melody[i, 2], 0.5f + (float)rng.NextDouble() * 0.06f, len + 0.15f, rng);
            }

            // String pad from bar 5 (office), growing through the rain.
            for (int bar = 5; bar < Bars; bar++)
            {
                var c = Chords[Progression[bar]];
                float level = Math.Min(1f, 0.35f + 0.13f * (bar - 5));
                float len = bar == Bars - 1 ? barSeconds + 3.5f : barSeconds + 0.6f;
                for (int k = 1; k < c.Length; k++)
                    Strings(pad, sr, bar * barSeconds, c[k] + 12, len, level * (k == 1 ? 0.8f : 0.55f));
                Strings(pad, sr, bar * barSeconds, c[0] + 12, len, level * 0.5f); // cello-ish bass line
            }

            var dry = new float[n];
            for (int i = 0; i < n; i++) dry[i] = piano[i] + pad[i] * 0.55f;
            var send = new float[n];
            for (int i = 0; i < n; i++) send[i] = piano[i] * 0.5f + pad[i] * 0.6f;
            var wetL = Reverb(send, sr, 0);
            var wetR = Reverb(send, sr, 23);

            var outp = new float[n * 2];
            float max = 1e-5f;
            for (int i = 0; i < n; i++)
            {
                float l = dry[i] * 0.85f + wetL[i] * 0.5f;
                float r = dry[i] * 0.85f + wetR[i] * 0.5f;
                outp[2 * i] = l; outp[2 * i + 1] = r;
                max = Math.Max(max, Math.Max(Math.Abs(l), Math.Abs(r)));
            }
            float g = 0.85f / max;
            // fade the very end so the clip never stops on a click
            int fade = sr * 2;
            for (int i = 0; i < n; i++)
            {
                float f = i > n - fade ? (n - i) / (float)fade : 1f;
                outp[2 * i] *= g * f; outp[2 * i + 1] *= g * f;
            }
            return outp;
        }

        /// <summary>A soft felt-piano note: slightly stretched partials, two-stage decay, a small hammer thump, damper at <paramref name="hold"/>.</summary>
        static void Piano(float[] d, int sr, float start, int midi, float vel, float hold, Random rng)
        {
            if (start < 0f) start = 0f;
            int s0 = (int)(start * sr);
            float f = Midi(midi);
            float tail = Math.Max(0.05f, hold) + 0.6f;
            int len = Math.Min(d.Length - s0, (int)(tail * sr));
            if (len <= 0) return;
            float bright = 0.3f + 0.45f * vel;
            float baseDecay = 0.35f + f / 900f;
            const double B = 0.00035;
            for (int p = 1; p <= 8; p++)
            {
                double fp = f * p * Math.Sqrt(1.0 + B * p * p);
                if (fp > 7000.0) break;
                float amp = vel * (float)(Math.Pow(p, -1.5) * Math.Pow(bright, p - 1));
                float k = baseDecay * (1f + 0.55f * (p - 1));
                double w = 2.0 * Math.PI * fp / sr;
                double cw = Math.Cos(w), sw = Math.Sin(w), cs = 1.0, sn = 0.0;
                // slight detune of a second string for warmth (on the fundamental and 2nd partial)
                double w2 = p <= 2 ? 2.0 * Math.PI * fp * 1.0012 / sr : 0.0;
                double cw2 = Math.Cos(w2), sw2 = Math.Sin(w2), cs2 = 1.0, sn2 = 0.0;
                double e1 = 0.55, e2 = 0.45, m1 = Math.Exp(-k * 4.0 / sr), m2 = Math.Exp(-k / (double)sr), md = Math.Exp(-9.0 / sr), damper = 1.0;
                int holdI = (int)(Math.Max(0.05f, hold) * sr), attackI = sr / 250;
                for (int i = 0; i < len; i++)
                {
                    double env = (e1 + e2) * damper;
                    if (i < attackI) env *= i / (double)attackI;
                    if (i > attackI && env < 1e-5) break;
                    float v = (float)sn;
                    if (p <= 2)
                    {
                        v = 0.6f * v + 0.4f * (float)sn2;
                        double nc2 = cs2 * cw2 - sn2 * sw2; sn2 = sn2 * cw2 + cs2 * sw2; cs2 = nc2;
                    }
                    d[s0 + i] += amp * (float)env * v;
                    double nc = cs * cw - sn * sw; sn = sn * cw + cs * sw; cs = nc;
                    e1 *= m1; e2 *= m2;
                    if (i > holdI) damper *= md;
                }
            }
            // felt hammer: a very short, dull thump
            float lp = 0f;
            int hn = Math.Min(len, sr / 60);
            for (int i = 0; i < hn; i++)
            {
                lp += ((float)(rng.NextDouble() * 2.0 - 1.0) - lp) * 0.15f;
                d[s0 + i] += lp * vel * 0.12f * (1f - i / (float)hn);
            }
        }

        /// <summary>Soft ensemble strings: a few detuned band-limited saws with slow attack and gentle vibrato.</summary>
        static void Strings(float[] d, int sr, float start, int midi, float len, float level)
        {
            int s0 = (int)(start * sr);
            int n = Math.Min(d.Length - s0, (int)((len + 1.2f) * sr));
            if (n <= 0) return;
            float f = Midi(midi);
            float[] detune = { 0.996f, 1f, 1.0045f };
            float attack = 1.4f, release = 1.2f;
            foreach (float dt in detune)
            {
                for (int p = 1; p <= 6; p++)
                {
                    double fp = f * dt * p;
                    if (fp > 5000.0) break;
                    float amp = level * 0.12f / p * (p > 3 ? 0.5f : 1f);
                    double w = 2.0 * Math.PI * fp / sr, cs = 1.0, sn = 0.0, cw = 1.0, sw = 0.0;
                    for (int i = 0; i < n; i++)
                    {
                        if ((i & 63) == 0)
                        {
                            double t64 = i / (double)sr;
                            double wv = w * (1.0 + 0.0025 * Math.Sin(2.0 * Math.PI * 5.1 * t64 + dt * 40.0));
                            cw = Math.Cos(wv); sw = Math.Sin(wv);
                        }
                        float t = i / (float)sr;
                        float env = Math.Min(1f, t / attack);
                        env *= env;
                        if (t > len) env *= Math.Max(0f, 1f - (t - len) / release);
                        d[s0 + i] += amp * env * (float)sn;
                        double nc = cs * cw - sn * sw; sn = sn * cw + cs * sw; cs = nc;
                    }
                }
            }
        }

        /// <summary>Freeverb-style room: 8 damped combs + 4 allpasses; <paramref name="spread"/> offsets the delays for the right channel.</summary>
        static float[] Reverb(float[] x, int sr, int spread)
        {
            float scale = sr / 44100f;
            int[] combs = { 1116, 1188, 1277, 1356, 1422, 1491, 1557, 1617 };
            int[] alls = { 556, 441, 341, 225 };
            int n = x.Length;
            var y = new float[n];
            const float feedback = 0.86f, damp = 0.35f;
            foreach (int c in combs)
            {
                int len = (int)((c + spread) * scale);
                var buf = new float[len];
                int idx = 0;
                float store = 0f;
                for (int i = 0; i < n; i++)
                {
                    float o = buf[idx];
                    store = o * (1f - damp) + store * damp;
                    buf[idx] = x[i] * 0.015f + store * feedback;
                    if (++idx >= len) idx = 0;
                    y[i] += o;
                }
            }
            foreach (int a in alls)
            {
                int len = (int)((a + spread) * scale);
                var buf = new float[len];
                int idx = 0;
                for (int i = 0; i < n; i++)
                {
                    float b = buf[idx];
                    float o = -y[i] + b;
                    buf[idx] = y[i] + b * 0.5f;
                    if (++idx >= len) idx = 0;
                    y[i] = o;
                }
            }
            return y;
        }
    }
}
