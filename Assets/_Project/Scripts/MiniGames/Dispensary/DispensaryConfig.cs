using System;
using UnityEngine;

namespace CampusRx.MiniGames.Dispensary
{
    /// <summary>One drawer of the 百子柜 (herb cabinet).</summary>
    [Serializable]
    public sealed class DispensaryHerb
    {
        public string id;
        public string nameKey;
    }

    /// <summary>One line of a prescription: which herb and how many grams.</summary>
    [Serializable]
    public sealed class DispensaryItem
    {
        public string herbId;
        [Min(1)] public int grams = 9;
    }

    /// <summary>A classical formula used as the practice prescription (teaching simulation only).</summary>
    [Serializable]
    public sealed class DispensaryFormula
    {
        public string id;
        public string nameKey;
        [Tooltip("One line about what the formula is classically used for (shown on the slip).")]
        public string noteKey;
        public DispensaryItem[] items = Array.Empty<DispensaryItem>();
    }

    /// <summary>中药调剂实训 · 抓药: read the slip, find each herb's drawer, weigh it on the 戥子.</summary>
    [CreateAssetMenu(menuName = "Campus Rx/Mini Games/Dispensary Config", fileName = "DispensaryConfig")]
    public sealed class DispensaryConfig : ScriptableObject
    {
        public DispensaryHerb[] herbs = Array.Empty<DispensaryHerb>();
        public DispensaryFormula[] formulas = Array.Empty<DispensaryFormula>();

        [Header("Cabinet")]
        [Min(2)] public int columns = 5;
        [Tooltip("Drawers are shuffled each class, so the cabinet has to be read, not memorised.")]
        public bool shuffleDrawers = true;

        [Header("Weighing (戥子)")]
        [Tooltip("Grams per second when Space is first held.")]
        [Min(0.1f)] public float weighStartRate = 3f;
        [Tooltip("Grams per second after holding for weighAccelSeconds.")]
        [Min(0.1f)] public float weighMaxRate = 14f;
        [Min(0.05f)] public float weighAccelSeconds = 1.4f;
        [Tooltip("Within this many grams of the target = perfect (2 points).")]
        [Min(0f)] public float perfectTolerance = 0.6f;
        [Tooltip("Within this many grams = acceptable (1 point).")]
        [Min(0f)] public float okTolerance = 1.5f;
        [Tooltip("The scale's end: weighing stops here (spilled, 0 points).")]
        [Min(5f)] public float scaleMax = 40f;

        [Header("Round")]
        [Tooltip("Real seconds for the whole prescription.")]
        [Min(10f)] public float timeLimit = 90f;
        [Tooltip("Seconds lost for opening a drawer that is not on the slip.")]
        [Min(0f)] public float wrongDrawerPenalty = 4f;
        [Min(0.5f)] public float introSeconds = 12f;
        [Min(0.5f)] public float summarySeconds = 6f;
        [Min(0f)] public float feedbackSeconds = 1.1f;

        [Header("Rewards")]
        [Tooltip("Credits for a score of at least creditsMinRatio of the maximum.")]
        [Min(0)] public int credits = 1;
        [Range(0f, 1f)] public float creditsMinRatio = 0.6f;
        public float moodPerPoint = 0.6f;
        public float moodPerfectBonus = 4f;
        [Min(0f)] public float energyCost = 4f;

        [Header("Look")]
        public Vector2 referenceResolution = new Vector2(1920f, 1080f);
        [Range(0f, 1f)] public float matchWidthOrHeight = 0.5f;
        public int sortingOrder = 200;
        public string[] fontNames = { "PingFang SC", "Hiragino Sans GB", "Microsoft YaHei", "Noto Sans CJK SC", "Arial Unicode MS", "Arial" };
        [Min(8)] public int fontBaseSize = 32;
        [Min(8)] public int titleFontSize = 40;
        [Min(8)] public int slipFontSize = 32;
        [Min(8)] public int drawerFontSize = 28;
        [Min(8)] public int scaleFontSize = 54;
        [Min(8)] public int smallFontSize = 26;
        public Vector2 boardSize = new Vector2(1640f, 900f);
        public Vector2 slipSize = new Vector2(480f, 640f);
        public Vector2 drawerSize = new Vector2(170f, 108f);
        [Min(0f)] public float drawerSpacing = 12f;
        public Color backdropColor = new Color(0f, 0f, 0f, 0.55f);
        public Color boardColor = new Color(0.95f, 0.92f, 0.85f, 0.98f);
        public Color slipColor = new Color(1f, 0.98f, 0.92f, 1f);
        public Color cabinetColor = new Color(0.42f, 0.25f, 0.14f, 1f);
        public Color drawerColor = new Color(0.62f, 0.40f, 0.22f, 1f);
        public Color drawerLabelColor = new Color(0.98f, 0.94f, 0.84f, 1f);
        public Color handleColor = new Color(0.86f, 0.70f, 0.30f, 1f);
        public Color textColor = new Color(0.16f, 0.14f, 0.12f, 1f);
        public Color mutedColor = new Color(0.45f, 0.42f, 0.38f, 1f);
        public Color accentColor = new Color(0.55f, 0.16f, 0.12f, 1f);
        public Color selectedColor = new Color(1f, 0.82f, 0.35f, 1f);
        public Color goodColor = new Color(0.16f, 0.58f, 0.28f, 1f);
        public Color badColor = new Color(0.80f, 0.24f, 0.20f, 1f);
        public Color scaleBarColor = new Color(0.30f, 0.30f, 0.32f, 1f);
        public Color scaleFillColor = new Color(0.86f, 0.70f, 0.30f, 1f);
        public Color scaleTargetColor = new Color(0.16f, 0.58f, 0.28f, 0.8f);
    }
}
