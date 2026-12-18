using System;
using UnityEngine;

namespace CampusRx.MiniGames.Rhythm
{
    /// <summary>
    /// Tiny software synth so the rhythm game needs no audio files: a backing track (kick / snare / hats, bass on
    /// the chord root, soft pad chords) following the song's progression, plus short hit sounds.
    /// </summary>
    public static class RhythmSynth
    {
        static readonly int[] Major = { 0, 2, 4, 5, 7, 9, 11 };

        public static float Midi(int note) => 440f * Mathf.Pow(2f, (note - 69) / 12f);

        /// <summary>Semitone offset of scale degree <paramref name="degree"/> (may exceed 6: next octave).</summary>
        public static int Degree(int degree) => Major[((degree % 7) + 7) % 7] + 12 * Mathf.FloorToInt(degree / 7f);

        public static AudioClip Backing(RhythmSong song, int totalBeats, int leadInBeats, int sampleRate)
        {
            float beat = 60f / song.bpm;
            int length = Mathf.CeilToInt(totalBeats * beat * sampleRate);
            var data = new float[length];
            var rng = new System.Random(song.seed * 7919 + 1);
            int[] prog = song.progression != null && song.progression.Length > 0 ? song.progression : new[] { 0 };

            for (int b = 0; b < totalBeats; b++)
            {
                float t = b * beat;
                bool counting = b < leadInBeats;
                if (counting)
                {
                    Click(data, sampleRate, t, b == 0 ? 1500f : 1100f, 0.35f);
                    continue;
                }
                int bar = (b - leadInBeats) / 4;
                int inBar = (b - leadInBeats) % 4;
                int root = song.tonic + Degree(prog[bar % prog.Length]);
                bool last = b >= totalBeats - 2;

                if (song.drums && !last)
                {
                    if (inBar == 0 || inBar == 2) Kick(data, sampleRate, t, 0.9f);
                    if (inBar == 1 || inBar == 3) Snare(data, sampleRate, t, 0.45f, rng);
                    Hat(data, sampleRate, t, 0.18f, rng);
                    Hat(data, sampleRate, t + beat * 0.5f, 0.12f, rng);
                }
                else if (!song.drums && !last)
                {
                    Hat(data, sampleRate, t + beat * 0.5f, 0.06f, rng);
                }
                if (!last)
                    Pluck(data, sampleRate, t, beat * 0.9f, Midi(root - 24), song.drums ? 0.45f : 0.3f, 0.5f);
                if (inBar == 0 || last)
                {
                    int degree = prog[bar % prog.Length];
                    float dur = last ? beat * 2f : beat * 4f;
                    for (int v = 0; v < 3; v++)
                        Pad(data, sampleRate, t, dur, Midi(song.tonic - 12 + Degree(degree + v * 2)), 0.09f);
                }
            }
            Normalize(data, 0.9f);
            var clip = AudioClip.Create("Rhythm_" + song.id, length, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>Plucked note for a lane hit (band) or a short "voice" blip (dub).</summary>
        public static AudioClip Hit(string name, float frequency, bool voice, int sampleRate)
        {
            float dur = voice ? 0.12f : 0.35f;
            int length = Mathf.CeilToInt(dur * sampleRate);
            var data = new float[length];
            if (voice)
            {
                for (int i = 0; i < length; i++)
                {
                    float t = i / (float)sampleRate;
                    float env = Mathf.Min(1f, t * 200f) * Mathf.Exp(-t * 22f);
                    float vib = 1f + 0.03f * Mathf.Sin(t * 2f * Mathf.PI * 30f);
                    float ph = 2f * Mathf.PI * frequency * vib * t;
                    data[i] = env * (0.6f * Mathf.Sin(ph) + 0.3f * Mathf.Sin(ph * 2f) + 0.15f * Mathf.Sin(ph * 3.02f));
                }
            }
            else
            {
                Pluck(data, sampleRate, 0f, dur, frequency, 1f, 1f);
            }
            Normalize(data, 0.8f);
            var clip = AudioClip.Create(name, length, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        // ------------------------------------------------------------------ voices

        static void Kick(float[] d, int sr, float start, float amp)
        {
            int s0 = (int)(start * sr), n = (int)(0.25f * sr);
            float phase = 0f;
            for (int i = 0; i < n && s0 + i < d.Length; i++)
            {
                float t = i / (float)sr;
                float f = Mathf.Lerp(45f, 130f, Mathf.Exp(-t * 30f));
                phase += 2f * Mathf.PI * f / sr;
                d[s0 + i] += amp * Mathf.Sin(phase) * Mathf.Exp(-t * 14f);
            }
        }

        static void Snare(float[] d, int sr, float start, float amp, System.Random rng)
        {
            int s0 = (int)(start * sr), n = (int)(0.18f * sr);
            for (int i = 0; i < n && s0 + i < d.Length; i++)
            {
                float t = i / (float)sr;
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                d[s0 + i] += amp * (0.7f * noise * Mathf.Exp(-t * 22f) + 0.4f * Mathf.Sin(2f * Mathf.PI * 190f * t) * Mathf.Exp(-t * 30f));
            }
        }

        static void Hat(float[] d, int sr, float start, float amp, System.Random rng)
        {
            int s0 = (int)(start * sr), n = (int)(0.05f * sr);
            float prev = 0f;
            for (int i = 0; i < n && s0 + i < d.Length; i++)
            {
                float t = i / (float)sr;
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                d[s0 + i] += amp * (noise - prev) * 0.5f * Mathf.Exp(-t * 90f); // crude high-pass
                prev = noise;
            }
        }

        static void Click(float[] d, int sr, float start, float freq, float amp)
        {
            int s0 = (int)(start * sr), n = (int)(0.04f * sr);
            for (int i = 0; i < n && s0 + i < d.Length; i++)
            {
                float t = i / (float)sr;
                d[s0 + i] += amp * Mathf.Sin(2f * Mathf.PI * freq * t) * Mathf.Exp(-t * 120f);
            }
        }

        /// <summary>Plucked string-ish tone: a few harmonics with a fast attack and exponential decay.</summary>
        static void Pluck(float[] d, int sr, float start, float dur, float freq, float amp, float bright)
        {
            int s0 = (int)(start * sr), n = (int)(dur * sr);
            float decay = 4f / Mathf.Max(0.05f, dur);
            for (int i = 0; i < n && s0 + i < d.Length; i++)
            {
                float t = i / (float)sr;
                float ph = 2f * Mathf.PI * freq * t;
                float env = Mathf.Min(1f, t * 400f) * Mathf.Exp(-t * decay);
                float v = Mathf.Sin(ph) + bright * (0.5f * Mathf.Sin(2f * ph) * Mathf.Exp(-t * decay) + 0.25f * Mathf.Sin(3f * ph) * Mathf.Exp(-t * decay * 2f));
                d[s0 + i] += amp * env * v * 0.6f;
            }
        }

        static void Pad(float[] d, int sr, float start, float dur, float freq, float amp)
        {
            int s0 = (int)(start * sr), n = (int)(dur * sr);
            float attack = Mathf.Min(0.15f, dur * 0.3f);
            for (int i = 0; i < n && s0 + i < d.Length; i++)
            {
                float t = i / (float)sr;
                float env = Mathf.Min(1f, t / attack) * Mathf.Min(1f, (dur - t) / 0.2f);
                float ph = 2f * Mathf.PI * freq * t;
                d[s0 + i] += amp * env * (Mathf.Sin(ph) + 0.3f * Mathf.Sin(ph * 1.003f + 1f) + 0.15f * Mathf.Sin(2f * ph));
            }
        }

        static void Normalize(float[] d, float peak)
        {
            float max = 0f;
            foreach (float v in d)
                max = Math.Max(max, Math.Abs(v));
            if (max < 1e-5f)
                return;
            float k = peak / max;
            for (int i = 0; i < d.Length; i++)
                d[i] *= k;
        }
    }
}
