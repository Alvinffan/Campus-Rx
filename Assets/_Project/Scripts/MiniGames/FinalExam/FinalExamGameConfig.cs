using UnityEngine;

namespace CampusRx.MiniGames.FinalExam
{
    /// <summary>
    /// 期末考试 mini-game: where its questions come from (the other class games' data — what you practised in class)
    /// and how hard it is.
    /// </summary>
    [CreateAssetMenu(fileName = "FinalExamGameConfig", menuName = "Campus Rx/Mini Games/Final Exam Config")]
    public sealed class FinalExamGameConfig : ScriptableObject
    {
        [Header("Question sources")]
        public ClassQuiz.QuestionBank questionBank;
        public DrugSort.DrugSortConfig drugs;
        public Vocab.VocabConfig vocab;
        public Dispensary.DispensaryConfig dispensary;
        [Min(0)] public int bankQuestions = 8;
        [Min(0)] public int drugQuestions = 4;
        [Min(0)] public int vocabQuestions = 4;
        [Min(0)] public int herbQuestions = 4;

        [Header("Rules")]
        [Tooltip("Seconds for the whole paper.")]
        [Min(10f)] public float timeLimit = 300f;
        [Tooltip("Chance that a peek at the cheat sheet gets you caught by the invigilator.")]
        [Range(0f, 1f)] public float catchChance = 0.3f;
        [Min(0f)] public float feedbackSeconds = 0.9f;
        [Min(0.5f)] public float introSeconds = 10f;
        [Min(0.5f)] public float summarySeconds = 7f;
        [Min(0f)] public float energyCost = 15f;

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
        public Vector2 optionSize = new Vector2(620f, 84f);
        public Color backdropColor = new Color(0f, 0f, 0f, 0.6f);
        public Color boardColor = new Color(0.97f, 0.96f, 0.92f, 0.99f);
        public Color optionColor = new Color(0.90f, 0.90f, 0.88f, 1f);
        public Color selectedColor = new Color(1f, 0.82f, 0.35f, 1f);
        public Color peekColor = new Color(0.80f, 0.88f, 1f, 1f);
        public Color rightColor = new Color(0.72f, 0.90f, 0.72f, 1f);
        public Color wrongColor = new Color(0.98f, 0.76f, 0.74f, 1f);
        public Color textColor = new Color(0.14f, 0.14f, 0.16f, 1f);
        public Color mutedColor = new Color(0.42f, 0.44f, 0.48f, 1f);
        public Color accentColor = new Color(0.55f, 0.16f, 0.14f, 1f);
        public Color goodColor = new Color(0.16f, 0.58f, 0.28f, 1f);
        public Color badColor = new Color(0.80f, 0.24f, 0.20f, 1f);
    }
}
