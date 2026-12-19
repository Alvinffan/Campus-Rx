using CampusRx.Core;
using UnityEngine;

namespace CampusRx.Exams
{
    /// <summary>期末考试 and the semester report card: when, where, how it is graded, what it pays.</summary>
    [CreateAssetMenu(menuName = "Campus Rx/Exams/Final Exam Config", fileName = "FinalExamConfig")]
    public sealed class FinalExamConfig : ScriptableObject
    {
        [Header("Calendar")]
        [Tooltip("Weeks per semester; the final exam is in the last one.")]
        [Min(1)] public int semesterWeeks = 4;
        public Weekday examDay = Weekday.Saturday;
        public ClockTime examStart = new ClockTime(9, 0);
        [Tooltip("Doors open this many minutes before the start …")]
        [Min(0)] public int openEarlyMinutes = 60;
        [Tooltip("… and late arrivals are let in for this many minutes after it.")]
        [Min(0)] public int lateMinutes = 30;
        [Tooltip("Game minutes the exam takes (the clock jumps by this).")]
        [Min(10)] public int durationMinutes = 120;
        public string placeId = "teaching";
        [Tooltip("Missing the exam schedules one retake this many days later.")]
        [Min(1)] public int retakeAfterDays = 7;

        [Header("Messages")]
        [Tooltip("The counselor announces the exam on this weekday of exam week at this time.")]
        public Weekday announceDay = Weekday.Monday;
        public ClockTime announceAt = new ClockTime(8, 0);
        [Tooltip("The night before, a roommate offers a cheat sheet (小抄) in the dorm chat at this time.")]
        public ClockTime cheatOfferAt = new ClockTime(22, 0);
        public string cheatOfferSenderKey = "phone.sender.roommate2";

        [Header("Grading (0–100)")]
        [Range(0f, 1f)] public float examWeight = 0.6f;
        [Range(0f, 1f)] public float attendanceWeight = 0.25f;
        [Tooltip("平时复习: library study sessions this semester, full marks at studyTarget.")]
        [Range(0f, 1f)] public float studyWeight = 0.15f;
        [Min(1)] public int studyTarget = 6;
        [Tooltip("Lowest total for A, B, C, D; below D is F.")]
        public int[] gradeFloors = { 90, 80, 70, 60 };
        [Tooltip("Grade points for A, B, C, D, F.")]
        public float[] gradePoints = { 4f, 3f, 2f, 1f, 0f };
        [Tooltip("Credits for A, B, C, D, F.")]
        public int[] gradeCredits = { 6, 5, 4, 3, 0 };
        [Tooltip("Mood for A, B, C, D, F.")]
        public float[] gradeMood = { 15f, 8f, 3f, -3f, -10f };
        [Tooltip("Scholarship (奖学金) for an A.")]
        [Min(0)] public int scholarship = 300;
    }
}
