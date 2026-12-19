using CampusRx.Core;
using CampusRx.Phone;
using UnityEngine;

namespace CampusRx.Events
{
    /// <summary>
    /// 周末活动: announces the weekend's activities in the class chat (Friday evening by default) and keeps which
    /// ones the player has done this week (once per event per day). Spots: <see cref="WeekendEventSpot"/>.
    /// </summary>
    public sealed class WeekendEvents : MonoBehaviour
    {
        [SerializeField] GameSession session;
        [SerializeField] WeekendEventsConfig config;
        [SerializeField] PhoneService phone;
        [Tooltip("Optional: market finds with old notes add weekly-test hints.")]
        [SerializeField] CampusRx.Exams.WeeklyTest weeklyTest;

        int announcedWeek = -1;

        public WeekendEventsConfig Config => config;
        public CampusRx.Exams.WeeklyTest WeeklyTest => weeklyTest;
        public int Announcements { get; private set; }

        void Update()
        {
            if (session == null || session.Clock == null || config == null || phone == null) return;
            var now = session.Clock.Now;
            if (now.Weekday != config.announceDay || now.MinuteOfDay < config.announceAt.Minutes || announcedWeek == now.Week) return;
            announcedWeek = now.Week;
            var sb = new System.Text.StringBuilder();
            foreach (var e in config.events)
            {
                if (e == null) continue;
                if (sb.Length > 0) sb.Append('\n');
                sb.Append(Loc.Get("weekend.announce_line", Loc.Get("weekday." + (int)e.day), e.start.ToString(), e.end.ToString(), Loc.Get(e.nameKey)));
            }
            phone.Post(PhoneThreads.Class, config.announceSenderKey, "weekend.announce", new object[] { sb.ToString() });
            Announcements++;
        }

#if UNITY_EDITOR
        public void Configure(GameSession owner, WeekendEventsConfig settings, PhoneService phoneService, CampusRx.Exams.WeeklyTest test)
        { session = owner; config = settings; phone = phoneService; weeklyTest = test; }
#endif
    }
}
