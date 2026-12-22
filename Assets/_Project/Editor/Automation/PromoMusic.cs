using System.IO;
using CampusRx.MiniGames.Rhythm;
using UnityEngine;

namespace CampusRx.Editor.Automation
{
    /// <summary>
    /// Background music for the promo video, made with the game's own synth (<see cref="RhythmSynth"/>): the club-stage
    /// backing track (drums, bass, pad chords) plus a plucked arpeggio melody, faded in and out.
    /// EditorBridge: <c>call CampusRx.Editor.Automation.PromoMusic.Render</c> → Recordings/promo/bgm.wav.
    /// </summary>
    public static class PromoMusic
    {
        const int SampleRate = 44100;
        // Length: Recordings/promo/length.txt (seconds, written next to the cut), else 56 s.
        static float Seconds = 56f;
        const float FadeIn = 1.5f, FadeOut = 3.5f;

        public static void Render()
        {
            Seconds = 56f;
            string lengthFile = Path.GetFullPath("Recordings/promo/length.txt");
            if (File.Exists(lengthFile) && float.TryParse(File.ReadAllText(lengthFile).Trim(), System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out var len) && len > 5f)
                Seconds = len;
            var song = new RhythmSong
            {
                id = "promo", bpm = 100f, tonic = 62, seed = 7, drums = true,
                progression = new[] { 0, 4, 5, 3 }, // I V vi IV, in D major
            };
            float beat = 60f / song.bpm;
            int beats = Mathf.CeilToInt(Seconds / beat) + 2;
            var backing = RhythmSynth.Backing(song, beats, 0, SampleRate);
            var data = new float[backing.samples];
            backing.GetData(data, 0);
            Object.DestroyImmediate(backing);

            // Arpeggio over the chords from bar 3: chord tones on eighth notes, one octave up.
            int[] pattern = { 0, 2, 4, 7, 4, 2, 4, 2 };
            var cache = new System.Collections.Generic.Dictionary<int, float[]>();
            int bars = beats / 4;
            for (int bar = 2; bar < bars - 1; bar++)
            {
                int degree = song.progression[bar % song.progression.Length];
                for (int i = 0; i < 8; i++)
                {
                    if (bar % 4 == 3 && i >= 6) continue; // breathe at the end of each phrase
                    int note = song.tonic + 12 + RhythmSynth.Degree(degree + pattern[i]);
                    if (!cache.TryGetValue(note, out var hit))
                    {
                        var clip = RhythmSynth.Hit("promo_" + note, RhythmSynth.Midi(note), false, SampleRate);
                        hit = new float[clip.samples];
                        clip.GetData(hit, 0);
                        Object.DestroyImmediate(clip);
                        cache[note] = hit;
                    }
                    float amp = i % 2 == 0 ? 0.22f : 0.15f;
                    int start = Mathf.RoundToInt((bar * 4 + i * 0.5f) * beat * SampleRate);
                    for (int s = 0; s < hit.Length && start + s < data.Length; s++) data[start + s] += hit[s] * amp;
                }
            }

            int length = Mathf.Min(data.Length, Mathf.RoundToInt(Seconds * SampleRate));
            float peak = 0f;
            for (int s = 0; s < length; s++) peak = Mathf.Max(peak, Mathf.Abs(data[s]));
            float gain = peak > 0f ? 0.85f / peak : 1f;
            for (int s = 0; s < length; s++)
            {
                float t = s / (float)SampleRate;
                float env = Mathf.Clamp01(t / FadeIn) * Mathf.Clamp01((Seconds - t) / FadeOut);
                data[s] *= gain * env * env * (3f - 2f * env); // smoothstep-shaped fades
            }

            string path = Path.GetFullPath("Recordings/promo/bgm.wav");
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            WriteWav(path, data, length);
            Debug.Log($"[PromoMusic] wrote {path} ({length / (float)SampleRate:0.0} s)");
        }

        static void WriteWav(string path, float[] data, int length)
        {
            using var w = new BinaryWriter(File.Create(path));
            int bytes = length * 2;
            w.Write(System.Text.Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + bytes);
            w.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt ")); w.Write(16); w.Write((short)1); w.Write((short)1);
            w.Write(SampleRate); w.Write(SampleRate * 2); w.Write((short)2); w.Write((short)16);
            w.Write(System.Text.Encoding.ASCII.GetBytes("data")); w.Write(bytes);
            for (int s = 0; s < length; s++) w.Write((short)Mathf.Clamp(Mathf.RoundToInt(data[s] * 32767f), -32768, 32767));
        }
    }
}
