using System;
using UnityEngine;

namespace CampusRx.MiniGames.DrugSort
{
    /// <summary>A drug class bin (text: drugsort.class.&lt;id&gt;).</summary>
    [Serializable]
    public sealed class DrugClass
    {
        public string id;
        public string nameKey;
    }

    /// <summary>One drug card: its class and name / note keys (drugsort.drug.&lt;id&gt; / .note).</summary>
    [Serializable]
    public sealed class DrugCard
    {
        public string id;
        public string classId;
        public string nameKey;
        [Tooltip("Shown after sorting it: how it works, in one line.")]
        public string noteKey;
    }

    /// <summary>药理学 · 药物归类 (pharmacology class): classes, drugs, pace and look. Seeded by the scene builder only when empty.</summary>
    [CreateAssetMenu(fileName = "DrugSortConfig", menuName = "Campus Rx/Mini Games/Drug Sort Config")]
    public sealed class DrugSortConfig : ScriptableObject
    {
        public DrugClass[] classes = Array.Empty<DrugClass>();
        public DrugCard[] drugs = Array.Empty<DrugCard>();

        [Header("Round")]
        [Tooltip("Bins (drug classes) per round, picked at random.")]
        [Range(2, 4)] public int bins = 4;
        [Min(1)] public int cardsPerClass = 3;
        [Tooltip("Seconds for the first card to fall to the bins; later cards speed up to endFallSeconds.")]
        [Min(1f)] public float startFallSeconds = 7f;
        [Min(1f)] public float endFallSeconds = 3.5f;
        [Tooltip("Sorted right while the card is still in this top fraction of its fall = 2 points.")]
        [Range(0.1f, 1f)] public float fastFraction = 0.5f;
        [Min(0f)] public float feedbackSeconds = 1.8f;
        [Min(0.5f)] public float introSeconds = 8f;
        [Min(0.5f)] public float summarySeconds = 6f;

        [Header("Rewards")]
        [Min(0)] public int credits = 1;
        [Range(0f, 1f)] public float creditsMinRatio = 0.6f;
        public float moodPerPoint = 0.35f;
        public float moodPerfectBonus = 4f;
        [Min(0f)] public float energyCost = 3f;

        [Header("Look")]
        public Vector2 referenceResolution = new Vector2(1920f, 1080f);
        [Range(0f, 1f)] public float matchWidthOrHeight = 0.5f;
        public int sortingOrder = 200;
        public string[] fontNames = { "PingFang SC", "Hiragino Sans GB", "Microsoft YaHei", "Noto Sans CJK SC", "Arial Unicode MS", "Arial" };
        [Min(8)] public int fontBaseSize = 32;
        [Min(8)] public int titleFontSize = 40;
        [Min(8)] public int bodyFontSize = 32;
        [Min(8)] public int cardFontSize = 34;
        [Min(8)] public int binFontSize = 28;
        [Min(8)] public int smallFontSize = 26;
        public Vector2 boardSize = new Vector2(1500f, 940f);
        public Vector2 areaSize = new Vector2(1320f, 470f);
        public Vector2 cardSize = new Vector2(300f, 84f);
        public Vector2 binSize = new Vector2(310f, 110f);
        public Color backdropColor = new Color(0f, 0f, 0f, 0.55f);
        public Color boardColor = new Color(0.96f, 0.96f, 0.94f, 0.98f);
        public Color areaColor = new Color(1f, 1f, 1f, 1f);
        public Color laneColor = new Color(0.93f, 0.94f, 0.95f, 1f);
        public Color cardColor = new Color(1f, 0.93f, 0.70f, 1f);
        public Color[] binColors =
        {
            new Color(0.70f, 0.84f, 0.95f, 1f), new Color(0.78f, 0.90f, 0.74f, 1f),
            new Color(0.97f, 0.80f, 0.72f, 1f), new Color(0.86f, 0.78f, 0.94f, 1f),
        };
        public Color rightColor = new Color(0.72f, 0.90f, 0.72f, 1f);
        public Color wrongColor = new Color(0.98f, 0.76f, 0.74f, 1f);
        public Color textColor = new Color(0.14f, 0.14f, 0.16f, 1f);
        public Color mutedColor = new Color(0.42f, 0.44f, 0.48f, 1f);
        public Color accentColor = new Color(0.18f, 0.36f, 0.52f, 1f);
        public Color goodColor = new Color(0.16f, 0.58f, 0.28f, 1f);
        public Color badColor = new Color(0.80f, 0.24f, 0.20f, 1f);
    }
}
