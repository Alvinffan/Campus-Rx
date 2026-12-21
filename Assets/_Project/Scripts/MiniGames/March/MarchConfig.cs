using UnityEngine;

namespace CampusRx.MiniGames.March
{
    /// <summary>踢正步 (军训 march) rhythm game: tempo, timing windows, chart length and the look.</summary>
    [CreateAssetMenu(fileName = "MarchConfig", menuName = "Campus Rx/Mini Games/March Config")]
    public sealed class MarchConfig : ScriptableObject
    {
        [Header("Tempo and chart")]
        [Min(40f)] public float bpm = 100f;
        [Tooltip("Tempo of the 汇报表演 (request.mode = review).")]
        [Min(40f)] public float reviewBpm = 108f;
        [Min(0)] public int leadInBeats = 4;
        [Tooltip("Beats of commands in a normal drill (sections are added until this is reached).")]
        [Min(8)] public int drillBeats = 40;
        [Min(8)] public int reviewBeats = 64;
        [Tooltip("跑步走 (double time) sections appear from this difficulty (1 + drills attended).")]
        [Min(1)] public int doubleTimeFromDifficulty = 3;

        [Header("Judging (seconds from the beat)")]
        [Min(0.01f)] public float perfectWindow = 0.075f;
        [Min(0.01f)] public float goodWindow = 0.15f;
        [Min(0.01f)] public float missWindow = 0.22f;
        [Tooltip("Points lost for moving during 立定 / 礼毕 (a press with no step due).")]
        [Min(0)] public int fidgetPenalty = 1;

        [Header("Flow")]
        [Min(0.5f)] public float introSeconds = 9f;
        [Min(0.5f)] public float summarySeconds = 6f;
        [Range(0f, 1f)] public float praiseRatio = 0.85f;
        [Range(0f, 1f)] public float okRatio = 0.5f;
        [Range(0f, 1f)] public float volume = 0.8f;
        [Min(8000)] public int sampleRate = 44100;

        [Header("Look")]
        public Vector2 referenceResolution = new Vector2(1920f, 1080f);
        [Range(0f, 1f)] public float matchWidthOrHeight = 0.5f;
        public int sortingOrder = 200;
        public string[] fontNames = { "PingFang SC", "Hiragino Sans GB", "Microsoft YaHei", "Noto Sans CJK SC", "Arial Unicode MS", "Arial" };
        [Min(8)] public int fontBaseSize = 32;
        [Min(8)] public int commandFontSize = 64;
        [Min(8)] public int noteFontSize = 34;
        [Min(8)] public int smallFontSize = 26;
        [Tooltip("Note travel speed on the track, UI pixels per second.")]
        [Min(50f)] public float pixelsPerSecond = 520f;
        [Tooltip("Height of the track band at the bottom of the screen.")]
        [Min(60f)] public float trackHeight = 150f;
        [Tooltip("Distance of the hit marker from the left edge of the screen.")]
        [Min(40f)] public float hitX = 260f;
        public Vector2 noteSize = new Vector2(104f, 104f);
        public Color panelColor = new Color(0.06f, 0.08f, 0.06f, 0.78f);
        public Color trackColor = new Color(0.16f, 0.20f, 0.14f, 0.92f);
        public Color hitColor = new Color(1f, 0.92f, 0.55f, 0.95f);
        public Color leftColor = new Color(0.42f, 0.72f, 0.40f, 1f);
        public Color rightColor = new Color(0.32f, 0.58f, 0.86f, 1f);
        public Color saluteColor = new Color(0.92f, 0.36f, 0.30f, 1f);
        public Color restColor = new Color(1f, 1f, 1f, 0.12f);
        public Color textColor = new Color(0.96f, 0.96f, 0.92f, 1f);
        public Color commandColor = new Color(1f, 0.86f, 0.36f, 1f);
        public Color mutedColor = new Color(0.78f, 0.80f, 0.74f, 1f);
        public Color perfectColor = new Color(1f, 0.86f, 0.30f, 1f);
        public Color goodColor = new Color(0.55f, 0.90f, 0.55f, 1f);
        public Color missColor = new Color(0.95f, 0.42f, 0.38f, 1f);
    }
}
