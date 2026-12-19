using System;
using UnityEngine;

namespace CampusRx.MiniGames.Vocab
{
    /// <summary>One card pair: an English pharmacy term and its meaning (Chinese; a short definition in the en table).</summary>
    [Serializable]
    public sealed class VocabPair
    {
        public string id;
        [Tooltip("Card text: the English term (same text in both columns of vocab.csv).")]
        public string termKey;
        [Tooltip("Card text: its meaning.")]
        public string meaningKey;
    }

    /// <summary>药学英语 · 词卡配对 (english class): data and look. Pairs are seeded by the scene builder only when empty.</summary>
    [CreateAssetMenu(fileName = "VocabConfig", menuName = "Campus Rx/Mini Games/Vocab Config")]
    public sealed class VocabConfig : ScriptableObject
    {
        public VocabPair[] pairs = Array.Empty<VocabPair>();

        [Header("Round")]
        [Min(2)] public int columns = 4;
        [Tooltip("Pairs dealt per class (columns × rows / 2); picked at random from the list.")]
        [Min(2)] public int pairsPerRound = 8;
        [Min(10f)] public float timeLimit = 75f;
        [Tooltip("Seconds a wrong pair stays face up.")]
        [Min(0.1f)] public float mismatchSeconds = 0.9f;
        [Tooltip("Mismatches that cost nothing; each one after that costs a point.")]
        [Min(0)] public int freeMistakes = 6;
        [Min(0.5f)] public float introSeconds = 8f;
        [Min(0.5f)] public float summarySeconds = 6f;

        [Header("Rewards")]
        [Min(0)] public int credits = 1;
        [Range(0f, 1f)] public float creditsMinRatio = 0.6f;
        public float moodPerPoint = 0.4f;
        public float moodPerfectBonus = 4f;
        [Min(0f)] public float energyCost = 3f;

        [Header("Look")]
        public Vector2 referenceResolution = new Vector2(1920f, 1080f);
        [Range(0f, 1f)] public float matchWidthOrHeight = 0.5f;
        public int sortingOrder = 200;
        public string[] fontNames = { "PingFang SC", "Hiragino Sans GB", "Microsoft YaHei", "Noto Sans CJK SC", "Arial Unicode MS", "Arial" };
        [Min(8)] public int fontBaseSize = 32;
        [Min(8)] public int titleFontSize = 40;
        [Min(8)] public int cardFontSize = 30;
        [Min(8)] public int bodyFontSize = 30;
        [Min(8)] public int smallFontSize = 26;
        public Vector2 boardSize = new Vector2(1500f, 960f);
        public Vector2 cardSize = new Vector2(300f, 160f);
        [Min(0f)] public float cardSpacing = 22f;
        public Color backdropColor = new Color(0f, 0f, 0f, 0.55f);
        public Color boardColor = new Color(0.93f, 0.95f, 0.97f, 0.98f);
        public Color cardBackColor = new Color(0.22f, 0.36f, 0.58f, 1f);
        public Color cardBackMarkColor = new Color(0.36f, 0.52f, 0.76f, 1f);
        public Color termFaceColor = new Color(1f, 0.98f, 0.92f, 1f);
        public Color meaningFaceColor = new Color(0.92f, 0.97f, 1f, 1f);
        public Color matchedColor = new Color(0.80f, 0.93f, 0.80f, 1f);
        public Color wrongColor = new Color(0.98f, 0.82f, 0.80f, 1f);
        public Color textColor = new Color(0.14f, 0.16f, 0.20f, 1f);
        public Color mutedColor = new Color(0.42f, 0.45f, 0.50f, 1f);
        public Color accentColor = new Color(0.16f, 0.32f, 0.60f, 1f);
        public Color selectedColor = new Color(1f, 0.78f, 0.25f, 1f);
        public Color goodColor = new Color(0.16f, 0.58f, 0.28f, 1f);
        public Color badColor = new Color(0.80f, 0.24f, 0.20f, 1f);
    }
}
