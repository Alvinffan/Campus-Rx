using UnityEngine;

namespace CampusRx.MiniGames.Lab
{
    /// <summary>Rules, rewards, experiments and look of the lab mini-game (药剂实验). Data/MiniGames/Lab/LabConfig.asset.</summary>
    [CreateAssetMenu(fileName = "LabConfig", menuName = "Campus Rx/Mini Games/Lab Config")]
    public sealed class LabConfig : ScriptableObject
    {
        [Header("Experiments (seeded by Build Lab Scene when empty)")]
        public LabExperiment[] experiments = System.Array.Empty<LabExperiment>();

        [Header("Timing")]
        [Min(0.5f)] public float introSeconds = 8f;
        [Min(0.5f)] public float feedbackSeconds = 5f;
        [Min(0.5f)] public float summarySeconds = 8f;
        [Min(0f)] public float inputLockSeconds = 0.4f;

        [Header("Rewards (points: perfect step 2, acceptable 1, miss 0)")]
        [Min(0)] public int creditsPerPoint = 1;
        public float moodPerPoint = 0.5f;
        [Tooltip("Extra mood when every step is perfect.")]
        public float moodPerfectBonus = 4f;
        [Tooltip("Mood change when fewer than half the points are earned.")]
        public float moodPoorPenalty = -3f;
        [Min(0f)] public float energyCost = 4f;

        [Header("Canvas")]
        public Vector2 referenceResolution = new Vector2(1920f, 1080f);
        [Range(0f, 1f)] public float matchWidthOrHeight = 0.5f;
        public int sortingOrder = 200;

        [Header("Font")]
        public string[] fontNames = { "PingFang SC", "Hiragino Sans GB", "Microsoft YaHei", "Noto Sans CJK SC", "Arial Unicode MS", "Arial" };
        [Min(8)] public int fontBaseSize = 32;
        [Min(8)] public int titleFontSize = 30;
        [Min(8)] public int bodyFontSize = 34;
        [Min(8)] public int readingFontSize = 56;
        [Min(8)] public int optionFontSize = 32;
        [Min(8)] public int feedbackFontSize = 28;
        [Min(8)] public int hintFontSize = 22;

        [Header("Colours")]
        public Color backdropColor = new Color(0f, 0f, 0f, 0.55f);
        public Color frameColor = new Color(0.62f, 0.66f, 0.68f, 1f);
        public Color boardColor = new Color(0.95f, 0.96f, 0.95f, 0.98f);
        public Color textColor = new Color(0.14f, 0.17f, 0.19f, 1f);
        public Color accentColor = new Color(0.10f, 0.45f, 0.55f, 1f);
        public Color goodColor = new Color(0.16f, 0.58f, 0.28f, 1f);
        public Color okColor = new Color(0.78f, 0.55f, 0.10f, 1f);
        public Color badColor = new Color(0.80f, 0.24f, 0.20f, 1f);
        public Color dimColor = new Color(0.14f, 0.17f, 0.19f, 0.35f);
        public Color hintColor = new Color(0.14f, 0.17f, 0.19f, 0.6f);
        public Color gaugeBackColor = new Color(0.80f, 0.83f, 0.85f, 1f);
        public Color gaugeFillColor = new Color(0.35f, 0.62f, 0.80f, 1f);
        public Color targetBandColor = new Color(0.30f, 0.75f, 0.40f, 0.45f);
        public Color vesselColor = new Color(0.86f, 0.92f, 0.96f, 1f);

        [Header("Layout")]
        public Vector2 boardSize = new Vector2(1500f, 860f);
        [Min(0f)] public float frameThickness = 14f;
        [Min(0f)] public float padding = 60f;
        public Vector2 gaugeSize = new Vector2(1000f, 46f);
        [Min(0f)] public float gaugeTop = 330f;
        public Vector2 vesselSize = new Vector2(150f, 190f);
        [Min(10f)] public float optionSpacing = 74f;
        [Min(0f)] public float optionsTop = 300f;
        [Min(0f)] public float feedbackTop = 600f;
    }
}
