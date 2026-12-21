using CampusRx.Core;
using CampusRx.Exams;
using CampusRx.Phone;
using CampusRx.Quests;
using UnityEngine;

namespace CampusRx.Events
{
    /// <summary>
    /// 期中周 (DESIGN.md 学期事件: 图书馆抢座、通宵复习，心情和体力压力上升): one week each semester
    /// (<see cref="MidtermWeekConfig.weekOfSemester"/>). The counselor announces it on Monday morning; the library's
    /// reading hall fills up (<see cref="TryTakeSeat"/>: come early or you may find no seat, a seat once found is
    /// yours for the day); mood slowly drains with exam stress; that week's 周测 is the 期中考试 (more questions,
    /// credits multiplied — <see cref="WeeklyTest"/> asks <see cref="IsMidtermWeek"/>). The all-nighter desk
    /// (<see cref="AllNighterDesk"/>) uses <see cref="Config"/> too. Saved as SaveData.flags "midterm.*".
    /// </summary>
    public sealed class MidtermWeek : MonoBehaviour
    {
        const string Prefix = "midterm.";

        [SerializeField] GameSession session;
        [SerializeField] MidtermWeekConfig config;
        [SerializeField] PhoneService phone;
        [SerializeField] SaveService save;
        [SerializeField] FinalExamService semester;

        int seatDay = -1, announcedWeek = -1;
        GameTime retryAfter;

        public MidtermWeekConfig Config => config;
        /// <summary>Tests: replaces Random.value for the seat roll when set.</summary>
        public System.Func<float> DebugRandom { get; set; }
        public int SeatsFound { get; private set; }
        public int SeatsMissed { get; private set; }

        /// <summary>1-based game week of this semester's 期中周.</summary>
        public int MidtermWeekNumber => (semester != null ? semester.SemesterStartWeek : 1) + (config != null ? config.weekOfSemester : 2) - 1;

        public bool IsMidtermWeek(int day) => config != null && day / 7 + 1 == MidtermWeekNumber;
        public bool IsMidtermNow => session != null && session.Clock != null && IsMidtermWeek(session.Clock.Now.Day);
        public bool HasSeatToday => session != null && session.Clock != null && seatDay == session.Clock.Now.Day;

        void OnEnable()
        {
            if (session != null && session.Clock != null) session.Clock.MinuteChanged += OnMinute;
            if (save == null) return;
            save.Saving += OnSaving;
            save.Loaded += OnLoaded;
        }

        void OnDisable()
        {
            if (session != null && session.Clock != null) session.Clock.MinuteChanged -= OnMinute;
            if (save == null) return;
            save.Saving -= OnSaving;
            save.Loaded -= OnLoaded;
        }

        void OnMinute(GameTime now)
        {
            if (config == null || now.Minute != 0 || !IsMidtermWeek(now.Day) || session.IsBusy) return;
            if (now.Hour < 7) return; // asleep, nobody frets
            session.ModifyStats(mood: config.moodPerHour, notify: false);
        }

        void Update()
        {
            if (config == null || session == null || session.Clock == null || phone == null) return;
            var now = session.Clock.Now;
            int week = now.Day / 7 + 1;
            if (week != MidtermWeekNumber || announcedWeek == week || now.MinuteOfDay < config.announceAt.Minutes) return;
            announcedWeek = week;
            phone.Post(PhoneThreads.Counselor, config.announceSenderKey, "midterm.announce", new object[] { config.examQuestions, config.creditMultiplier });
        }

        /// <summary>
        /// Library study during 期中周: find a seat (always early in the morning, less likely later; one roll per
        /// <see cref="MidtermWeekConfig.seatRetryMinutes"/>). Toasts the outcome. True outside 期中周.
        /// </summary>
        public bool TryTakeSeat(GameSession s)
        {
            if (config == null || s == null || s.Clock == null) return true;
            var now = s.Clock.Now;
            if (!IsMidtermWeek(now.Day) || seatDay == now.Day) return true;
            if (now < retryAfter && retryAfter.Day == now.Day)
            {
                s.Toast("midterm.no_seat_wait", retryAfter.Hour, retryAfter.Minute.ToString("00"));
                return false;
            }
            float chance = SeatChance(now.MinuteOfDay);
            float roll = DebugRandom != null ? DebugRandom() : Random.value;
            if (roll < chance)
            {
                seatDay = now.Day;
                SeatsFound++;
                s.Toast(now.MinuteOfDay <= config.seatsFreeUntil.Minutes ? "midterm.seat_early" : "midterm.seat_lucky");
                QuestEvents.Raise("midterm.seat");
                return true;
            }
            SeatsMissed++;
            retryAfter = now.AddMinutes(config.seatRetryMinutes);
            s.Toast("midterm.no_seat", config.seatsFreeUntil.ToString());
            return false;
        }

        public float SeatChance(int minuteOfDay)
        {
            if (config == null) return 1f;
            if (minuteOfDay <= config.seatsFreeUntil.Minutes) return 1f;
            float t = Mathf.InverseLerp(config.seatsFreeUntil.Minutes, config.seatsFullFrom.Minutes, minuteOfDay);
            return Mathf.Lerp(1f, config.lateSeatChance, t);
        }

        void OnSaving(SaveData data)
        {
            data.flags.RemoveAll(f => f.StartsWith(Prefix));
            data.flags.Add(Prefix + "seat=" + seatDay);
            data.flags.Add(Prefix + "announced=" + announcedWeek);
        }

        void OnLoaded(SaveData data)
        {
            seatDay = -1; announcedWeek = -1; retryAfter = default;
            bool any = false;
            if (data.flags != null)
                foreach (var f in data.flags)
                {
                    if (!f.StartsWith(Prefix)) continue;
                    int eq = f.LastIndexOf('=');
                    if (eq < 0 || !int.TryParse(f.Substring(eq + 1), out int v)) continue;
                    any = true;
                    string key = f.Substring(Prefix.Length, eq - Prefix.Length);
                    if (key == "seat") seatDay = v;
                    else if (key == "announced") announcedWeek = v;
                }
            // A save from before 期中周 existed, already in that week: don't announce in the middle of it.
            if (!any && IsMidtermNow) announcedWeek = MidtermWeekNumber;
        }

#if UNITY_EDITOR
        public void Configure(GameSession owner, MidtermWeekConfig settings, PhoneService phoneService, SaveService saveService, FinalExamService semesterService)
        { session = owner; config = settings; phone = phoneService; save = saveService; semester = semesterService; }
        public void DebugReset() { seatDay = -1; announcedWeek = -1; retryAfter = default; SeatsFound = SeatsMissed = 0; }
#endif
    }
}
