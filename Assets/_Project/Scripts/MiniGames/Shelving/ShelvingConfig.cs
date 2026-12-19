using System;
using UnityEngine;

namespace CampusRx.MiniGames.Shelving
{
    /// <summary>One shelf section, by 中图法 class letter (R 医药卫生, Q 生物科学 ...).</summary>
    [Serializable]
    public sealed class ShelfSection
    {
        public string letter;
        public string nameKey;
        public Color color = Color.grey;
    }

    /// <summary>A returned book: its title and the class letter of its call number.</summary>
    [Serializable]
    public sealed class ShelvingBook
    {
        public string titleKey;
        public string letter;
    }

    /// <summary>整理书籍 (勤工助学 at the library): shelve the returned books by call number before time runs out.</summary>
    [CreateAssetMenu(menuName = "Campus Rx/Mini Games/Shelving Config", fileName = "ShelvingConfig")]
    public sealed class ShelvingConfig : ScriptableObject
    {
        public ShelfSection[] sections = Array.Empty<ShelfSection>();
        public ShelvingBook[] books = Array.Empty<ShelvingBook>();

        [Header("Round")]
        [Min(1)] public int booksPerRound = 12;
        [Tooltip("Real seconds for the whole cart.")]
        [Min(5f)] public float timeLimit = 45f;
        [Tooltip("Seconds lost for a book put on the wrong shelf.")]
        [Min(0f)] public float wrongPenaltySeconds = 3f;
        [Tooltip("Every this many books the label is smudged: only the title tells the class (0 = never).")]
        [Min(0)] public int smudgeEvery = 3;
        [Min(0.5f)] public float introSeconds = 10f;
        [Min(0.5f)] public float summarySeconds = 6f;
        [Min(0f)] public float feedbackSeconds = 0.9f;

        [Header("Look")]
        public Vector2 referenceResolution = new Vector2(1920f, 1080f);
        [Range(0f, 1f)] public float matchWidthOrHeight = 0.5f;
        public int sortingOrder = 200;
        public string[] fontNames = { "PingFang SC", "Hiragino Sans GB", "Microsoft YaHei", "Noto Sans CJK SC", "Arial Unicode MS", "Arial" };
        [Min(8)] public int fontBaseSize = 32;
        [Min(8)] public int titleFontSize = 40;
        [Min(8)] public int bookFontSize = 46;
        [Min(8)] public int callFontSize = 36;
        [Min(8)] public int shelfFontSize = 30;
        [Min(8)] public int smallFontSize = 26;
        public Vector2 boardSize = new Vector2(1560f, 880f);
        public Vector2 bookCardSize = new Vector2(620f, 230f);
        public Vector2 shelfSize = new Vector2(210f, 300f);
        [Min(0f)] public float shelfSpacing = 24f;
        public Color backdropColor = new Color(0f, 0f, 0f, 0.55f);
        public Color boardColor = new Color(0.96f, 0.94f, 0.89f, 0.98f);
        public Color cardColor = new Color(1f, 1f, 1f, 1f);
        public Color textColor = new Color(0.16f, 0.14f, 0.12f, 1f);
        public Color mutedColor = new Color(0.45f, 0.42f, 0.38f, 1f);
        public Color accentColor = new Color(0.36f, 0.24f, 0.14f, 1f);
        public Color selectedColor = new Color(1f, 0.82f, 0.35f, 1f);
        public Color goodColor = new Color(0.16f, 0.58f, 0.28f, 1f);
        public Color badColor = new Color(0.80f, 0.24f, 0.20f, 1f);
    }
}
