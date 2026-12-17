using UnityEngine;

namespace CampusRx.MiniGames.ClassQuiz
{
    /// <summary>Rules, rewards, text keys and look of the class quiz (课堂提问). Sizes are reference pixels (1920x1080).</summary>
    [CreateAssetMenu(fileName = "QuizConfig", menuName = "Campus Rx/Mini Games/Quiz Config")]
    public sealed class QuizConfig : ScriptableObject
    {
        [Header("Rules")]
        [Tooltip("Questions per quiz (fewer if the course has fewer).")]
        [Min(1)] public int questionCount = 3;
        [Tooltip("Real seconds to answer each question.")]
        [Min(1f)] public float secondsPerQuestion = 15f;
        [Tooltip("Shuffle the order of the four options each time.")]
        public bool shuffleOptions = true;
        [Tooltip("Real seconds the teacher's opening line stays before the first question (or press continue).")]
        [Min(0.5f)] public float introSeconds = 4f;
        [Tooltip("Real seconds the right/wrong feedback stays (or press continue).")]
        [Min(0.5f)] public float feedbackSeconds = 6f;
        [Tooltip("Real seconds the summary stays (or press continue).")]
        [Min(0.5f)] public float summarySeconds = 6f;
        [Tooltip("Continue / answer presses are ignored this long after a screen appears (avoids skipping by accident).")]
        [Min(0f)] public float inputLockSeconds = 0.4f;
        [Tooltip("Timer turns to the warning colour at or below this many seconds.")]
        [Min(0f)] public float timerWarningSeconds = 5f;

        [Header("Rewards")]
        [Min(0)] public int creditsPerCorrect = 1;
        public float moodPerCorrect = 1f;
        [Tooltip("Mood change per wrong or timed-out answer (negative = embarrassed).")]
        public float moodPerWrong = -1f;
        [Tooltip("Extra mood when every question is answered correctly.")]
        public float moodPerfectBonus = 2f;
        [Tooltip("Energy spent by the quiz (on top of the class itself).")]
        [Min(0f)] public float energyCost = 0f;
        [Tooltip("At least this fraction correct (but not all) counts as a 'good' result for the teacher's comment.")]
        [Range(0f, 1f)] public float goodFraction = 0.5f;

        [Header("Text keys (quiz.csv)")]
        [Tooltip("One is picked at random before the first question.")]
        public string[] teacherIntroKeys = { "quiz.teacher_intro.0", "quiz.teacher_intro.1", "quiz.teacher_intro.2" };
        public string commentPerfectKey = "quiz.comment_perfect";
        public string commentGoodKey = "quiz.comment_good";
        public string commentPoorKey = "quiz.comment_poor";

        [Header("Canvas")]
        public Vector2 referenceResolution = new Vector2(1920f, 1080f);
        [Range(0f, 1f)] public float matchWidthOrHeight = 0.5f;
        [Tooltip("Above the HUD (100) so the quiz also shows over the class blackout.")]
        public int sortingOrder = 200;

        [Header("Font")]
        [Tooltip("OS fonts tried in order; must cover Chinese on Mac and Windows.")]
        public string[] fontNames = { "PingFang SC", "Hiragino Sans GB", "Microsoft YaHei", "Noto Sans CJK SC", "Arial Unicode MS", "Arial" };
        [Min(8)] public int fontBaseSize = 32;
        [Min(8)] public int titleFontSize = 28;
        [Min(8)] public int timerFontSize = 30;
        [Min(8)] public int bodyFontSize = 38;
        [Min(8)] public int optionFontSize = 32;
        [Min(8)] public int feedbackFontSize = 28;
        [Min(8)] public int hintFontSize = 22;
        [Tooltip("Single-line text boxes are this many times their font size tall.")]
        [Min(1f)] public float lineHeight = 1.5f;
        [Tooltip("Line spacing inside wrapped text (question, options, feedback).")]
        [Min(0.5f)] public float wrappedLineSpacing = 1.1f;

        [Header("Colours")]
        [Tooltip("Full-screen tint behind the board.")]
        public Color backdropColor = new Color(0f, 0f, 0f, 0.55f);
        public Color frameColor = new Color(0.45f, 0.30f, 0.18f, 1f);
        public Color boardColor = new Color(0.12f, 0.24f, 0.19f, 0.98f);
        public Color chalkColor = new Color(0.95f, 0.95f, 0.9f, 1f);
        public Color accentColor = new Color(1f, 0.87f, 0.45f, 1f);
        public Color correctColor = new Color(0.55f, 0.95f, 0.55f, 1f);
        public Color wrongColor = new Color(1f, 0.55f, 0.5f, 1f);
        public Color dimColor = new Color(0.95f, 0.95f, 0.9f, 0.4f);
        public Color hintColor = new Color(0.95f, 0.95f, 0.9f, 0.65f);
        public Color timerBackColor = new Color(0f, 0f, 0f, 0.35f);
        public Color timerColor = new Color(0.55f, 0.85f, 0.95f, 1f);
        public Color timerWarningColor = new Color(1f, 0.5f, 0.4f, 1f);

        [Header("Layout (inside the board, measured from its top-left)")]
        public Vector2 boardSize = new Vector2(1500f, 860f);
        [Min(0f)] public float frameThickness = 18f;
        [Min(0f)] public float padding = 60f;
        [Min(0f)] public float titleTop = 40f;
        [Min(0f)] public float bodyTop = 110f;
        [Min(10f)] public float bodyHeight = 180f;
        [Min(0f)] public float optionsTop = 310f;
        [Min(10f)] public float optionSpacing = 80f;
        [Min(0f)] public float feedbackTop = 640f;
        [Min(10f)] public float feedbackHeight = 140f;
        [Tooltip("Distance of the hint line from the board's bottom edge.")]
        [Min(0f)] public float hintBottom = 24f;
        [Min(2f)] public float timerBarHeight = 10f;
        [Tooltip("Gap between the title line and the timer bar below it.")]
        [Min(0f)] public float timerBarGap = 46f;
    }
}
