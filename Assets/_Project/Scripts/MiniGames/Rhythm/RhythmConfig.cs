using UnityEngine;

namespace CampusRx.MiniGames.Rhythm
{
    /// <summary>Songs, timing windows, rewards and look of the rhythm mini-game. Data/MiniGames/Rhythm/RhythmConfig.asset.</summary>
    [CreateAssetMenu(fileName = "RhythmConfig", menuName = "Campus Rx/Mini Games/Rhythm Config")]
    public sealed class RhythmConfig : ScriptableObject
    {
        [Header("Songs (seeded by Build Rhythm Scene when empty)")]
        public RhythmSong[] songs = System.Array.Empty<RhythmSong>();

        [Header("Timing (seconds)")]
        [Tooltip("Hit within this of the note: Perfect / Great / Good. Later than Good = Miss.")]
        [Min(0.01f)] public float perfectWindow = 0.05f;
        [Min(0.01f)] public float greatWindow = 0.10f;
        [Min(0.01f)] public float goodWindow = 0.16f;
        [Tooltip("How long a note is visible before it reaches the line.")]
        [Min(0.3f)] public float approachSeconds = 1.6f;
        [Tooltip("Beats of count-in before the first note.")]
        [Min(1)] public int leadInBeats = 4;
        [Tooltip("Shift all judgements (positive = notes count as later). For audio latency.")]
        public float inputOffset = 0f;
        [Min(0.5f)] public float introSeconds = 4f;
        [Min(0.5f)] public float summarySeconds = 10f;

        [Header("Scoring")]
        public int perfectPoints = 100;
        public int greatPoints = 70;
        public int goodPoints = 40;
        [Tooltip("Accuracy needed for grades S, A, B (else C).")]
        public float gradeS = 0.92f, gradeA = 0.8f, gradeB = 0.6f;

        [Header("Rewards")]
        [Tooltip("Mood at 0% and 100% accuracy (interpolated).")]
        public float moodAtZero = -2f;
        public float moodAtFull = 12f;
        [Min(0f)] public float energyCost = 6f;

        [Header("Audio")]
        [Range(8000, 48000)] public int sampleRate = 22050;
        [Range(0f, 1f)] public float musicVolume = 0.55f;
        [Range(0f, 1f)] public float hitVolume = 0.6f;

        [Header("Canvas")]
        public Vector2 referenceResolution = new Vector2(1920f, 1080f);
        [Range(0f, 1f)] public float matchWidthOrHeight = 0.5f;
        public int sortingOrder = 200;
        public string[] fontNames = { "PingFang SC", "Hiragino Sans GB", "Microsoft YaHei", "Noto Sans CJK SC", "Arial Unicode MS", "Arial" };
        [Min(8)] public int fontBaseSize = 32;

        [Header("Look")]
        public Color backdropColor = new Color(0.03f, 0.02f, 0.08f, 0.82f);
        public Color laneColor = new Color(1f, 1f, 1f, 0.06f);
        public Color laneFlashColor = new Color(1f, 1f, 1f, 0.28f);
        public Color judgeLineColor = new Color(1f, 0.9f, 0.6f, 0.9f);
        public Color[] laneNoteColors =
        {
            new Color(0.98f, 0.48f, 0.55f), new Color(1f, 0.78f, 0.40f),
            new Color(0.45f, 0.85f, 0.70f), new Color(0.50f, 0.68f, 1f),
        };
        public Color dubNoteColor = new Color(0.98f, 0.92f, 0.80f);
        public Color textColor = new Color(0.97f, 0.96f, 0.93f);
        public Color perfectColor = new Color(1f, 0.85f, 0.35f);
        public Color greatColor = new Color(0.55f, 0.95f, 0.75f);
        public Color goodColor = new Color(0.60f, 0.78f, 1f);
        public Color missColor = new Color(1f, 0.45f, 0.45f);
        public Color sungColor = new Color(1f, 0.85f, 0.35f);
        public Color unsungColor = new Color(0.97f, 0.96f, 0.93f, 0.55f);

        [Header("Layout")]
        [Min(40f)] public float laneWidth = 130f;
        [Min(200f)] public float highwayHeight = 820f;
        [Min(0f)] public float judgeLineY = 110f;
        public Vector2 noteSize = new Vector2(118f, 34f);
        public Vector2 dubNoteSize = new Vector2(96f, 96f);
    }
}
