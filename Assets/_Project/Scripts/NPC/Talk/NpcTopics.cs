using System.Collections.Generic;
using CampusRx.Core;
using UnityEngine;

namespace CampusRx.NPC
{
    /// <summary>
    /// What students gossip about right now: rain, the week's event (校运会 / 期中 / 期末 / 樱花季 / 百团大战), the
    /// weekend, the player looking ill or broke, 考研 and 秋招 in the senior years, or general campus gossip. NpcTalk asks
    /// for a topic line with <see cref="chance"/> before its usual context lines. Lines: npc.csv npc.topic.&lt;id&gt;.&lt;n&gt;
    /// (counted at first use, so adding a line is just a new CSV row). On Game Systems.
    /// </summary>
    public sealed class NpcTopics : MonoBehaviour
    {
        static NpcTopics instance;
        public static NpcTopics Instance => instance;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => instance = null;

        [SerializeField] GameSession session;
        [Tooltip("Chance that a chat uses a topical line instead of the activity line.")]
        [Range(0f, 1f)] [SerializeField] float chance = 0.5f;
        [Tooltip("Money below this: students notice you're broke.")]
        [SerializeField] int brokeBelow = 40;
        [SerializeField] CampusRx.Weather.WeatherService weather;
        [SerializeField] CampusRx.Events.MidtermWeek midterm;
        [SerializeField] CampusRx.Events.CherrySeason cherry;
        [SerializeField] CampusRx.Events.SportsMeet sports;
        [SerializeField] CampusRx.Events.ClubRecruit recruit;
        [SerializeField] CampusRx.Exams.FinalExamService final;
        [SerializeField] CampusRx.Health.SicknessService sickness;
        [SerializeField] CampusRx.Exams.CetExam cet;

        readonly Dictionary<string, int> counts = new Dictionary<string, int>();
        readonly List<string> eligible = new List<string>(12);

        void OnEnable() => instance = this;
        void OnDisable() { if (instance == this) instance = null; }

        int Count(string id)
        {
            if (counts.TryGetValue(id, out var n)) return n;
            n = 0;
            while (n < 50 && Loc.Has($"npc.topic.{id}.{n}")) n++;
            counts[id] = n;
            return n;
        }

        void Add(string id, int weight = 1)
        {
            if (Count(id) == 0) return;
            for (int i = 0; i < weight; i++) eligible.Add(id);
        }

        /// <summary>A topical line key for now, or null (no roll / nothing fits).</summary>
        public string Pick()
        {
            if (session == null || session.Clock == null || Random.value >= chance) return null;
            var now = session.Clock.Now;
            int week = now.Day / 7;
            eligible.Clear();
            if (weather != null && weather.IsRaining) Add("rain", 3);
            if (midterm != null && midterm.IsMidtermNow) Add("midterm", 3);
            if (final != null && final.Config != null && final.ExamDayIndex / 7 == week && final.ExamDayIndex >= now.Day) Add("final", 3);
            if (sports != null && sports.ThisSemester && sports.Config != null && sports.MeetDay / 7 == week && sports.MeetDay >= now.Day) Add("sports", 3);
            if (cherry != null && cherry.IsSeasonNow) Add("cherry", 2);
            if (recruit != null && recruit.IsOn) Add("clubfair", 3);
            if (cet != null && cet.IsExamWeek) Add("cet", 3);
            if (now.Weekday == Weekday.Saturday || now.Weekday == Weekday.Sunday) Add("weekend", 2);
            else if (now.Weekday == Weekday.Monday) Add("monday");
            else if (now.Weekday == Weekday.Friday) Add("friday");
            if (session.Stats != null && session.Stats.money < brokeBelow) Add("broke", 2);
            if (sickness != null && sickness.IsIll) Add("sick", 3);
            int sem = final != null ? final.Semester : 1;
            if (sem <= 2) Add("freshman");
            else if (sem >= 5) Add("senior", 2);
            Add("gossip", 2);
            if (eligible.Count == 0) return null;
            string id = eligible[Random.Range(0, eligible.Count)];
            return $"npc.topic.{id}.{Random.Range(0, Count(id))}";
        }

        public void Configure(GameSession s, CampusRx.Weather.WeatherService w, CampusRx.Events.MidtermWeek m, CampusRx.Events.CherrySeason c,
            CampusRx.Events.SportsMeet sp, CampusRx.Events.ClubRecruit r, CampusRx.Exams.FinalExamService f, CampusRx.Health.SicknessService sick)
        { session = s; weather = w; midterm = m; cherry = c; sports = sp; recruit = r; final = f; sickness = sick; }

        public void SetCet(CampusRx.Exams.CetExam c) => cet = c;
    }
}
