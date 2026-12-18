using CampusRx.Core;
using UnityEngine;

namespace CampusRx.Exams
{
    /// <summary>周测: which class is the weekly test, how long it is, how studying helps and what each grade gives.</summary>
    [CreateAssetMenu(fileName = "WeeklyTestConfig", menuName = "Campus Rx/Exams/Weekly Test Config")]
    public sealed class WeeklyTestConfig : ScriptableObject
    {
        [Header("When")]
        [Tooltip("The test is held in this course's class on this weekday (the class still counts as attended).")]
        public string courseId = "pharmacology";
        public Weekday weekday = Weekday.Friday;
        [Tooltip("No test before this game day (the first week is for settling in).")]
        [Min(0)] public int firstDay = 7;

        [Header("Test")]
        [Min(1)] public int questionCount = 5;
        [Tooltip("Question difficulty cap (higher = any).")]
        [Min(1)] public int difficulty = 9;

        [Header("Revision (图书馆自习)")]
        [Tooltip("Each library study session this week crosses out one wrong option on this many questions.")]
        [Min(0)] public int hintsPerStudy = 1;
        [Min(0)] public int maxHints = 3;

        [Header("Grades (fraction correct)")]
        [Range(0f, 1f)] public float gradeA = 0.8f;
        [Range(0f, 1f)] public float gradeB = 0.6f;
        public int creditsA = 3;
        public int creditsB = 1;
        public int creditsC = 0;
        public float moodA = 6f;
        public float moodB = 2f;
        public float moodC = -4f;
        [Tooltip("Missing the test day's class: credits lost (on top of the normal absence).")]
        public int missedCredits = -2;

        [Header("Announcement (班级群)")]
        [Tooltip("Hour on the day before the test when the class monitor reminds everyone.")]
        [Range(0, 23)] public int announceHour = 20;
    }
}
