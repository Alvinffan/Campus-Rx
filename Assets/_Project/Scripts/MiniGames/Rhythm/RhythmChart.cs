using System;
using System.Collections.Generic;

namespace CampusRx.MiniGames.Rhythm
{
    /// <summary>One note: when (seconds from the song start), which lane, and for dubbing the text it carries.</summary>
    public struct RhythmNote
    {
        public float time;
        public int lane;
        public string text;
        /// <summary>Dub: index of the script line, and of the token within it.</summary>
        public int line;
        public int token;
    }

    /// <summary>Builds charts from a <see cref="RhythmSong"/>. Deterministic for a given song (and line text).</summary>
    public static class RhythmChart
    {
        public const int BandLanes = 4;

        /// <summary>Four-lane chart on a half-beat grid. Returns the song length in beats (count-in and tail included).</summary>
        public static int Band(RhythmSong song, int leadInBeats, List<RhythmNote> notes)
        {
            notes.Clear();
            var rng = new Random(song.seed);
            float beat = 60f / song.bpm;
            int steps = song.bars * 8;
            int lane = rng.Next(BandLanes);
            for (int k = 0; k < steps - 4; k++)
            {
                if (k % 32 >= 29)
                    continue; // breathe at the end of every 4-bar phrase
                bool onBeat = k % 2 == 0;
                bool downbeat = k % 8 == 0;
                double p = onBeat ? 0.3 + 0.6 * song.density : 0.5 * song.density * song.density;
                if (downbeat)
                    p = 1.0;
                if (rng.NextDouble() >= p)
                    continue;
                int stepLane = rng.Next(3) - 1;
                if (rng.NextDouble() < 0.25)
                    stepLane *= 2;
                lane = Math.Clamp(lane + (stepLane == 0 ? 1 : stepLane), 0, BandLanes - 1);
                float t = (leadInBeats + k * 0.5f) * beat;
                notes.Add(new RhythmNote { time = t, lane = lane });
                if (downbeat && k % 16 == 0 && rng.NextDouble() < song.density * 0.5)
                    notes.Add(new RhythmNote { time = t, lane = (lane + 2) % BandLanes }); // two-key chord
            }
            return leadInBeats + song.bars * 4 + 2;
        }

        /// <summary>
        /// One lane, one note per character (CJK) or word (text with spaces), on a half-beat grid; punctuation adds a
        /// half-beat pause and each new line starts after a two-beat rest. Returns the length in beats.
        /// </summary>
        public static int Dub(IReadOnlyList<string> lines, int leadInBeats, float bpm, List<RhythmNote> notes, List<List<string>> tokensPerLine)
        {
            notes.Clear();
            tokensPerLine.Clear(); // filled with the display form (token + following punctuation)
            float beat = 60f / bpm;
            float pos = leadInBeats;
            for (int li = 0; li < lines.Count; li++)
            {
                var tokens = Tokenize(lines[li] ?? "", out var pauses, out var display);
                tokensPerLine.Add(display);
                for (int ti = 0; ti < tokens.Count; ti++)
                {
                    notes.Add(new RhythmNote { time = pos * beat, lane = 0, text = tokens[ti], line = li, token = ti });
                    pos += 0.5f + (pauses[ti] ? 0.5f : 0f);
                }
                pos = (float)Math.Ceiling(pos) + 2f;
            }
            return (int)Math.Ceiling(pos) + 1;
        }

        /// <summary>
        /// Tokens to hit in a line, and per token whether a pause follows it. Text with spaces splits into words
        /// (punctuation stays attached), otherwise into single characters (punctuation dropped, but it adds a pause).
        /// </summary>
        public static List<string> Tokenize(string line, out List<bool> pauseAfter) => Tokenize(line, out pauseAfter, out _);

        /// <summary>As above, plus <paramref name="display"/>: each token with the punctuation that follows it (for subtitles).</summary>
        public static List<string> Tokenize(string line, out List<bool> pauseAfter, out List<string> display)
        {
            var tokens = new List<string>();
            pauseAfter = new List<bool>();
            display = tokens;
            if (line.IndexOf(' ') >= 0)
            {
                foreach (var w in line.Split(' ', StringSplitOptions.RemoveEmptyEntries))
                {
                    tokens.Add(w);
                    char last = w[w.Length - 1];
                    pauseAfter.Add(char.IsPunctuation(last));
                }
                return tokens;
            }
            display = new List<string>();
            foreach (char c in line)
            {
                if (char.IsWhiteSpace(c))
                    continue;
                if (char.IsPunctuation(c) || char.IsSymbol(c))
                {
                    if (pauseAfter.Count > 0)
                    {
                        pauseAfter[pauseAfter.Count - 1] = true;
                        display[display.Count - 1] += c;
                    }
                    continue;
                }
                tokens.Add(c.ToString());
                display.Add(c.ToString());
                pauseAfter.Add(false);
            }
            return tokens;
        }
    }
}
