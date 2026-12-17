using CampusRx.MiniGames.ClassQuiz;

namespace CampusRx.Editor.MiniGames
{
    /// <summary>
    /// The class-quiz question bank rows (id, course, correct option 0-3 = a-d, difficulty 1-3).
    /// Text lives in Localization/quiz_questions.csv under quiz.&lt;id&gt;.q / .a / .b / .c / .d / .explain.
    /// Copied into Data/MiniGames/ClassQuiz/QuestionBank.asset by <see cref="ClassQuizSceneBuilder"/>.
    /// </summary>
    internal static class ClassQuizQuestionSeed
    {
        public static QuizQuestion[] Create() => new[]
        {
            new QuizQuestion("pharmacology.001", "pharmacology", 0, 1),
            new QuizQuestion("pharmacology.002", "pharmacology", 2, 1),
            new QuizQuestion("pharmacology.003", "pharmacology", 1, 2),
            new QuizQuestion("pharmacology.004", "pharmacology", 3, 1),
            new QuizQuestion("pharmacology.005", "pharmacology", 2, 2),
            new QuizQuestion("pharmacology.006", "pharmacology", 0, 1),
            new QuizQuestion("pharmacology.007", "pharmacology", 2, 2),
            new QuizQuestion("pharmacology.008", "pharmacology", 1, 2),
            new QuizQuestion("pharmacology.009", "pharmacology", 3, 3),
            new QuizQuestion("pharmacology.010", "pharmacology", 0, 1),
            new QuizQuestion("pharmacology.011", "pharmacology", 0, 1),
            new QuizQuestion("organic_chem.001", "organic_chem", 0, 1),
            new QuizQuestion("organic_chem.002", "organic_chem", 2, 2),
            new QuizQuestion("organic_chem.003", "organic_chem", 1, 1),
            new QuizQuestion("organic_chem.004", "organic_chem", 3, 2),
            new QuizQuestion("organic_chem.005", "organic_chem", 2, 1),
            new QuizQuestion("organic_chem.006", "organic_chem", 0, 1),
            new QuizQuestion("organic_chem.007", "organic_chem", 1, 1),
            new QuizQuestion("organic_chem.008", "organic_chem", 3, 2),
            new QuizQuestion("organic_chem.009", "organic_chem", 1, 2),
            new QuizQuestion("organic_chem.010", "organic_chem", 0, 1),
            new QuizQuestion("tcm_basics.001", "tcm_basics", 0, 1),
            new QuizQuestion("tcm_basics.002", "tcm_basics", 3, 1),
            new QuizQuestion("tcm_basics.003", "tcm_basics", 1, 2),
            new QuizQuestion("tcm_basics.004", "tcm_basics", 1, 2),
            new QuizQuestion("tcm_basics.005", "tcm_basics", 1, 3),
            new QuizQuestion("tcm_basics.006", "tcm_basics", 3, 2),
            new QuizQuestion("tcm_basics.007", "tcm_basics", 3, 1),
            new QuizQuestion("tcm_basics.008", "tcm_basics", 0, 1),
            new QuizQuestion("tcm_basics.009", "tcm_basics", 2, 2),
            new QuizQuestion("tcm_basics.010", "tcm_basics", 2, 2),
            new QuizQuestion("pharmaceutics_lab.001", "pharmaceutics_lab", 1, 1),
            new QuizQuestion("pharmaceutics_lab.002", "pharmaceutics_lab", 2, 1),
            new QuizQuestion("pharmaceutics_lab.003", "pharmaceutics_lab", 0, 1),
            new QuizQuestion("pharmaceutics_lab.004", "pharmaceutics_lab", 1, 2),
            new QuizQuestion("pharmaceutics_lab.005", "pharmaceutics_lab", 3, 1),
            new QuizQuestion("pharmaceutics_lab.006", "pharmaceutics_lab", 1, 2),
            new QuizQuestion("pharmaceutics_lab.007", "pharmaceutics_lab", 0, 1),
            new QuizQuestion("pharmaceutics_lab.008", "pharmaceutics_lab", 2, 1),
            new QuizQuestion("pharmaceutics_lab.009", "pharmaceutics_lab", 2, 2),
            new QuizQuestion("pharmaceutics_lab.010", "pharmaceutics_lab", 0, 1),
            new QuizQuestion("english.001", "english", 0, 1),
            new QuizQuestion("english.002", "english", 1, 1),
            new QuizQuestion("english.003", "english", 3, 2),
            new QuizQuestion("english.004", "english", 1, 2),
            new QuizQuestion("english.005", "english", 2, 2),
            new QuizQuestion("english.006", "english", 2, 1),
            new QuizQuestion("english.007", "english", 1, 1),
            new QuizQuestion("english.008", "english", 0, 1),
            new QuizQuestion("english.009", "english", 3, 2),
            new QuizQuestion("english.010", "english", 0, 2),
        };
    }
}
