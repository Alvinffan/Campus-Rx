using System;
using UnityEngine;

namespace CampusRx.MiniGames.Defense
{
    /// <summary>One defence question: text defense.q.&lt;id&gt; ({0} = the topic's subject), answers .a/.b/.c with points.</summary>
    [Serializable]
    public sealed class DefenseQuestion
    {
        public string id;
        [Tooltip("Points for answers a, b, c (2 = convincing, 1 = so-so, 0 = oh no).")]
        public int[] points = { 2, 1, 0 };
    }

    /// <summary>毕业答辩 mini-game: the panel's questions and the look.</summary>
    [CreateAssetMenu(fileName = "DefenseConfig", menuName = "Campus Rx/Mini Games/Defense Config")]
    public sealed class DefenseConfig : ScriptableObject
    {
        public DefenseQuestion[] questions = Array.Empty<DefenseQuestion>();
        [Min(1)] public int asked = 5;
        [Min(0f)] public float feedbackSeconds = 2.2f;
        [Min(0.5f)] public float introSeconds = 10f;
        [Min(0.5f)] public float summarySeconds = 6f;
        [Min(0f)] public float energyCost = 10f;

        [Header("Look")]
        public Vector2 referenceResolution = new Vector2(1920f, 1080f);
        [Range(0f, 1f)] public float matchWidthOrHeight = 0.5f;
        public int sortingOrder = 200;
        public string[] fontNames = { "PingFang SC", "Hiragino Sans GB", "Microsoft YaHei", "Noto Sans CJK SC", "Arial Unicode MS", "Arial" };
        [Min(8)] public int fontBaseSize = 32;
        [Min(8)] public int titleFontSize = 40;
        [Min(8)] public int questionFontSize = 36;
        [Min(8)] public int optionFontSize = 30;
        [Min(8)] public int smallFontSize = 26;
        public Vector2 boardSize = new Vector2(1500f, 940f);
        public Vector2 optionSize = new Vector2(1200f, 84f);
        public Color backdropColor = new Color(0f, 0f, 0f, 0.6f);
        public Color boardColor = new Color(0.95f, 0.96f, 0.98f, 0.99f);
        public Color optionColor = new Color(0.88f, 0.90f, 0.93f, 1f);
        public Color selectedColor = new Color(1f, 0.82f, 0.35f, 1f);
        public Color textColor = new Color(0.14f, 0.14f, 0.16f, 1f);
        public Color mutedColor = new Color(0.42f, 0.44f, 0.48f, 1f);
        public Color accentColor = new Color(0.16f, 0.30f, 0.55f, 1f);
        public Color goodColor = new Color(0.16f, 0.58f, 0.28f, 1f);
        public Color okColor = new Color(0.70f, 0.52f, 0.12f, 1f);
        public Color badColor = new Color(0.80f, 0.24f, 0.20f, 1f);
    }
}
