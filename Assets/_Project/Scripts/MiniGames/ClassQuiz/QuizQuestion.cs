using System;
using UnityEngine;

namespace CampusRx.MiniGames.ClassQuiz
{
    /// <summary>
    /// One multiple-choice question. Text is not stored here: it lives in Localization/quiz_questions.csv under
    /// quiz.&lt;id&gt;.q (question), .a/.b/.c/.d (options) and .explain (short explanation).
    /// </summary>
    [Serializable]
    public sealed class QuizQuestion
    {
        public const int OptionCount = 4;
        static readonly string[] OptionSuffixes = { ".a", ".b", ".c", ".d" };

        [Tooltip("Stable id, <courseId>.<nnn>, e.g. pharmacology.001. Also the localization key stem.")]
        public string id;
        [Tooltip("ClassSession.courseId this question belongs to.")]
        public string courseId;
        [Tooltip("Correct option: 0 = a, 1 = b, 2 = c, 3 = d.")]
        [Range(0, OptionCount - 1)] public int correctIndex;
        [Tooltip("1 = easy, 2 = medium, 3 = hard.")]
        [Range(1, 3)] public int difficulty = 1;

        public QuizQuestion() { }

        public QuizQuestion(string id, string courseId, int correctIndex, int difficulty)
        {
            this.id = id;
            this.courseId = courseId;
            this.correctIndex = correctIndex;
            this.difficulty = difficulty;
        }

        string Stem => "quiz." + id;
        public string QuestionTextKey() => Stem + ".q";
        public string OptionTextKey(int option) => Stem + OptionSuffixes[Mathf.Clamp(option, 0, OptionCount - 1)];
        public string ExplanationTextKey() => Stem + ".explain";
    }
}
