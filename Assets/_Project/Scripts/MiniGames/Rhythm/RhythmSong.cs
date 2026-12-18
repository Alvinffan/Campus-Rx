using System;
using UnityEngine;

namespace CampusRx.MiniGames.Rhythm
{
    public enum RhythmMode
    {
        /// <summary>Band: four lanes (D F J K), notes from a seeded pattern over a synthesised backing track.</summary>
        Band,
        /// <summary>Dubbing (配音): one lane; each note is one character (or English word) of the script lines.</summary>
        Dub,
    }

    /// <summary>A song / script. The chart and the audio are generated from these numbers (no audio files).</summary>
    [Serializable]
    public sealed class RhythmSong
    {
        public string id;
        public string titleKey;
        public RhythmMode mode = RhythmMode.Band;
        [Range(60f, 200f)] public float bpm = 100f;
        [Tooltip("Band: length in bars (4 beats). Dub: ignored (the lines set the length).")]
        [Min(2)] public int bars = 24;
        [Tooltip("Band: how busy the chart is, 0..1.")]
        [Range(0f, 1f)] public float density = 0.5f;
        [Tooltip("Chart seed (same seed = same chart).")]
        public int seed = 1;
        [Tooltip("Key of the song: MIDI note of the tonic (60 = C4).")]
        public int tonic = 60;
        [Tooltip("Chord roots as scale degrees 0..6, one per bar, looped (0 3 4 0 = I IV V I).")]
        public int[] progression = { 0, 4, 5, 3 };
        [Tooltip("Drum kit on (rock / pop) or soft pad only (ballad, dubbing).")]
        public bool drums = true;
        [Tooltip("Dub: localization keys of the script lines, in order.")]
        public string[] lineKeys = Array.Empty<string>();
        [Tooltip("Dub: who speaks each line (localization key), shown before the line.")]
        public string[] speakerKeys = Array.Empty<string>();
    }
}
