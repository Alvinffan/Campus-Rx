using CampusRx.Core;
using CampusRx.Events;
using UnityEngine;

namespace CampusRx.Exams
{
    /// <summary>
    /// 大学英语四六级 (CET-4 / CET-6): sign-up in the class chat, a Sunday-morning exam told in three story cards,
    /// the score (out of 710) in the next semester. Card text: cet.csv (cet.&lt;card&gt;.title / .text / .&lt;option&gt; / .&lt;option&gt;.result).
    /// </summary>
    [CreateAssetMenu(menuName = "Campus Rx/Exams/CET Config", fileName = "CetConfig")]
    public sealed class CetConfig : ScriptableObject
    {
        [Header("Calendar")]
        [Tooltip("CET-4 can be taken from this semester (2 = 大一下); no sittings after lastSemester (大四 is busy with 考研 / 秋招).")]
        [Min(1)] public int firstSemester = 2;
        [Min(1)] public int lastSemester = 6;
        [Tooltip("Sign-up: the monitor posts in the class chat in this week, weekday and time.")]
        [Min(1)] public int registerWeek = 1;
        public Weekday registerDay = Weekday.Wednesday;
        public ClockTime registerAt = new ClockTime(12, 0);
        public int fee = 30;
        [Tooltip("The exam: week, weekday, time; the cards start when the player is free, until examAt + lateMinutes (then it counts as missed).")]
        [Min(1)] public int examWeek = 3;
        public Weekday examDay = Weekday.Sunday;
        public ClockTime examAt = new ClockTime(9, 0);
        [Min(0)] public int lateMinutes = 90;
        [Tooltip("After the cards the clock moves on this many minutes from the start (the real paper is 2 h 20 min).")]
        [Min(0)] public int durationMinutes = 140;
        [Tooltip("Reminder from a roommate the evening before.")]
        public ClockTime eveAt = new ClockTime(21, 0);
        [Tooltip("Scores: the next semester, this week / weekday / time.")]
        [Min(1)] public int resultWeek = 1;
        public Weekday resultDay = Weekday.Friday;
        public ClockTime resultAt = new ClockTime(10, 0);

        [Header("Score (out of 710)")]
        [Tooltip("Score = base + English classes since the last sitting (0..englishPoints, full at englishTarget) + library sessions (0..studyPoints at studyTarget) + cards + random (0..luck); CET-6 minus cet6Harder.")]
        public int scoreBase = 255;
        public int englishPoints = 110;
        [Min(1)] public int englishTarget = 8;
        public int studyPoints = 50;
        [Min(1)] public int studyTarget = 8;
        public int luck = 40;
        public int cet6Harder = 25;
        public int passLine = 425;
        [Tooltip("Mood when the score arrives.")]
        public float passMood = 10f;
        public float failMood = -4f;

        [Header("Cards (option.points add to the score)")]
        public HomeBreakCard[] cards =
        {
            new HomeBreakCard("listening", 1, P("focus", 0, 35), P("guess", 1, 18), P("doze", 2, 5)),
            new HomeBreakCard("reading", 1, P("skim", 0, 35), P("detail", -1, 20), P("vocab", 0, 28)),
            new HomeBreakCard("writing", 1, P("template", 0, 26), P("own", 1, 32), P("chinglish", 2, 12)),
        };

        static HomeBreakOption P(string id, float mood, int points) => new HomeBreakOption(id, 0, 0, mood, 0f) { points = points };
    }
}
