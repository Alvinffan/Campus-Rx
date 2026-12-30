using CampusRx.Core;
using CampusRx.Events;
using UnityEngine;

namespace CampusRx.Exams
{
    /// <summary>
    /// 大三大四 · 考研 or 找工作: when the counselor asks, what counts towards each path and the card sequences
    /// (考研初试, 秋招面试). Card text: career.csv (career.&lt;card&gt;.title / .text / .&lt;option&gt; / .&lt;option&gt;.result).
    /// </summary>
    [CreateAssetMenu(menuName = "Campus Rx/Exams/Career Path Config", fileName = "CareerPathConfig")]
    public sealed class CareerPathConfig : ScriptableObject
    {
        [Header("Choosing (大三上)")]
        [Tooltip("The counselor asks from the first Monday of this semester (5 = 大三上).")]
        [Min(1)] public int chooseSemester = 5;
        public ClockTime askAt = new ClockTime(9, 30);
        [Tooltip("Still undecided when this semester starts: 找工作 by default.")]
        [Min(1)] public int defaultSemester = 7;

        [Header("考研")]
        [Tooltip("初试: in this semester, this many weeks before its final week, on examDay (real 初试 is a December weekend).")]
        [Min(1)] public int examSemester = 7;
        [Min(0)] public int examWeeksBeforeEnd = 1;
        public Weekday examDay = Weekday.Sunday;
        public ClockTime examAt = new ClockTime(8, 0);
        [Tooltip("Library sessions (and all-nighters ×2) since choosing that give the full study part of the score.")]
        [Min(1)] public int studyTarget = 24;
        [Tooltip("Score out of 500: base + study (0..studyPoints) + cards + GPA (0..gpaPoints) + random (0..luck).")]
        public int examBase = 230;
        public int studyPoints = 150;
        public int gpaPoints = 40;
        public int luck = 25;
        [Tooltip("初试 ≥ this: 上岸 at your own university; ≥ adjustLine: 调剂; else 落榜.")]
        public int admitLine = 380;
        public int adjustLine = 345;
        [Tooltip("Results: this semester (8), first week, on this weekday and time.")]
        public Weekday resultDay = Weekday.Tuesday;
        public ClockTime resultAt = new ClockTime(10, 0);

        [Header("找工作")]
        [Tooltip("秋招 interview: this semester, week, weekday, time.")]
        [Min(1)] public int interviewSemester = 7;
        [Min(1)] public int interviewWeek = 2;
        public Weekday interviewDay = Weekday.Wednesday;
        public ClockTime interviewAt = new ClockTime(14, 0);
        [Tooltip("Days after the interview that the offer arrives (10:00).")]
        [Min(1)] public int offerAfterDays = 2;
        [Tooltip("Job score (0–100) = GPA (0..40) + interview cards + internship bonus + credits (0..15).")]
        public int internBonus = 15;
        public int creditPoints = 15;
        [Tooltip("Credits that give the full credit part.")]
        public int creditTarget = 120;
        [Tooltip("Offer tiers by job score: ≥ goodOffer → career.offer.good, ≥ okOffer → .ok, else .basic.")]
        public int goodOffer = 70;
        public int okOffer = 50;

        [Header("Cards (option.points add to the score)")]
        public HomeBreakCard[] examCards =
        {
            new HomeBreakCard("exam_politics", 1,
                P("recite", 0, 15), P("feel", 1, 8), P("early", -2, 2)),
            new HomeBreakCard("exam_english", 1,
                P("template", 1, 10), P("own", 0, 14), P("words", -2, 4)),
            new HomeBreakCard("exam_major", 1,
                P("seen", 3, 20), P("minigame", 2, 15), P("mixed", -3, 5)),
        };

        public HomeBreakCard[] interviewCards =
        {
            new HomeBreakCard("iv_intro", 1,
                P("project", 1, 10), P("club", 2, 8), P("canteen", 3, 4)),
            new HomeBreakCard("iv_question", 1,
                P("gmp", 0, 10), P("honest", 1, 7), P("guess", -1, 2)),
            new HomeBreakCard("iv_salary", 1,
                P("ask", 0, 6), P("any", 1, 8), P("double", -2, 1)),
        };

        static HomeBreakOption P(string id, float mood, int points) => new HomeBreakOption(id, 0, 0, mood, 0f) { points = points };
    }
}
