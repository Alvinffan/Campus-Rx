using CampusRx.Core;
using UnityEngine;

namespace CampusRx.Events
{
    /// <summary>期中周 (DESIGN.md 学期事件): when it is, the library seat rush, exam stress and the all-nighter desk.</summary>
    [CreateAssetMenu(fileName = "MidtermWeekConfig", menuName = "Campus Rx/Events/Midterm Week Config")]
    public sealed class MidtermWeekConfig : ScriptableObject
    {
        [Header("When")]
        [Tooltip("Week of the semester (1 = its first week) that is 期中周.")]
        [Min(1)] public int weekOfSemester = 2;
        public ClockTime announceAt = new ClockTime(8, 0);
        public string announceSenderKey = "phone.sender.counselor";

        [Header("图书馆抢座 (during 期中周)")]
        [Tooltip("Before this time a seat is always free.")]
        public ClockTime seatsFreeUntil = new ClockTime(8, 30);
        [Tooltip("From this time on the chance of a free seat is at its lowest.")]
        public ClockTime seatsFullFrom = new ClockTime(10, 30);
        [Range(0f, 1f)] public float lateSeatChance = 0.25f;
        [Tooltip("Game minutes before you may look for a seat again after finding none.")]
        [Min(0)] public int seatRetryMinutes = 30;

        [Header("Stress")]
        [Tooltip("Mood lost per in-game hour (natural time only) during 期中周.")]
        public float moodPerHour = -0.6f;

        [Header("期中考试 (the week's 周测)")]
        [Min(1)] public int examQuestions = 8;
        [Min(1)] public int creditMultiplier = 2;

        [Header("通宵复习 (dorm desk)")]
        [Range(0, 23)] public int allNighterFromHour = 22;
        [Tooltip("Hour after midnight until which an all-nighter can still start.")]
        [Range(0, 12)] public int allNighterUntilHour = 2;
        public ClockTime allNighterEndsAt = new ClockTime(6, 30);
        [Min(0f)] public float allNighterMinEnergy = 30f;
        public float allNighterEnergy = -40f;
        public float allNighterMood = -6f;
        [Tooltip("Counts as this many library study sessions (周测 hints, 期末 revision, thesis progress).")]
        [Min(1)] public int allNighterStudySessions = 2;
    }
}
