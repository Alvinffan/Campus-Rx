using CampusRx.Core;
using CampusRx.Exams;
using CampusRx.Phone;
using CampusRx.Quests;
using UnityEngine;

namespace CampusRx.Events
{
    /// <summary>
    /// 抢课: from semester 2, on the first Monday of each semester the class monitor warns at 19:00 that course
    /// selection opens at 20:00; the first time the player is free after that, one card (HomeBreakView): refresh like
    /// mad / let the fastest-fingered roommate do it / don't bother. The result is instant and random: a legendary
    /// easy elective (《中药与养生美食》…) or a Saturday-8am one. Flavour only, no timetable change.
    /// Flags "rush.done=<semester>"; world events course.rush / course.rush.good.
    /// </summary>
    public sealed class CourseRush : MonoBehaviour
    {
        const string Flag = "rush.done=";

        [SerializeField] GameSession session;
        [SerializeField] CourseRushConfig config;
        [SerializeField] FinalExamService exams;
        [SerializeField] PhoneService phone;
        [SerializeField] HomeBreakView view;
        [SerializeField] SaveService save;
        [SerializeField] Color back = new Color(0.12f, 0.2f, 0.32f, 1f);
        [SerializeField] Color text = new Color(0.94f, 0.95f, 0.97f);

        int doneSemester, remindedSemester;
        float nextCheck;

        public bool IsRunning { get; private set; }
        public bool DebugSuspended { get; set; }
        public HomeBreakView View => view;
        public string LastCourse { get; private set; }
        public bool LastGood { get; private set; }

        void OnEnable()
        {
            if (save == null) return;
            save.Saving += OnSaving;
            save.Loaded += OnLoaded;
        }

        void OnDisable()
        {
            if (save == null) return;
            save.Saving -= OnSaving;
            save.Loaded -= OnLoaded;
        }

        public int RushDay => (exams.SemesterStartWeek - 1) * 7 + config.dayOfSemester;

        void Update()
        {
            if (DebugSuspended || IsRunning || session == null || config == null || exams == null || Time.unscaledTime < nextCheck) return;
            nextCheck = Time.unscaledTime + 0.5f;
            int sem = exams.Semester;
            if (sem < config.firstSemester || doneSemester >= sem) return;
            var now = session.Clock.Now;
            if (now.Day != RushDay) return;
            if (remindedSemester < sem && now.MinuteOfDay >= config.reminderMinute && phone != null)
            {
                remindedSemester = sem;
                phone.Post(PhoneThreads.Class, "phone.sender.monitor", "rush.remind");
            }
            if (now.MinuteOfDay >= config.openMinute && !session.InputLocked && (view == null || !view.IsShowing)) Begin();
        }

        object[] Names(string course) => new object[] { Loc.Get("phone.sender.roommate1"), Loc.Get("phone.sender.roommate2"), Loc.Get("phone.sender.roommate3"), course };

        /// <summary>Opens the card (tests call it directly).</summary>
        public void Begin()
        {
            if (view == null || IsRunning) return;
            IsRunning = true;
            doneSemester = exams.Semester;
            session.SetBusy(true);
            session.Clock.Paused = true;
            view.Open(back, text, "rush.glyph", false);
            var labels = new string[config.options.Length];
            for (int i = 0; i < labels.Length; i++) labels[i] = Loc.Get("rush." + config.options[i].id, Names(""));
            view.ShowCard(Loc.Get("rush.header"), Loc.Get("rush.title"), Loc.Get("rush.text", Names("")), labels, Pick);
        }

        void Pick(int k)
        {
            var o = config.options[Mathf.Clamp(k, 0, config.options.Length - 1)];
            LastGood = Random.value < o.goodChance;
            LastCourse = LastGood ? Loc.Get("rush.course.good." + Random.Range(0, config.goodCourses)) : Loc.Get("rush.course.bad." + Random.Range(0, config.badCourses));
            view.ShowResult(Loc.Get($"rush.{o.id}.{(LastGood ? "good" : "bad")}", Names(LastCourse)), () =>
            {
                view.Close();
                session.Clock.Paused = false;
                session.SetBusy(false);
                IsRunning = false;
                session.ModifyStats(mood: LastGood ? o.goodMood : o.badMood, energy: o.energy, favor: o.favor, notify: false);
                QuestEvents.Raise("course.rush");
                if (LastGood) QuestEvents.Raise("course.rush.good");
            });
        }

        void OnSaving(SaveData data)
        {
            data.flags.RemoveAll(f => f.StartsWith(Flag));
            data.flags.Add(Flag + doneSemester);
        }

        void OnLoaded(SaveData data)
        {
            doneSemester = 0;
            foreach (var f in data.flags)
                if (f.StartsWith(Flag)) int.TryParse(f.Substring(Flag.Length), out doneSemester);
            remindedSemester = doneSemester;
        }

#if UNITY_EDITOR
        public void Configure(GameSession s, CourseRushConfig c, FinalExamService e, PhoneService p, HomeBreakView v, SaveService sv)
        {
            session = s; config = c; exams = e; phone = p; view = v; save = sv;
        }
        public void DebugReset() { doneSemester = 0; remindedSemester = 0; IsRunning = false; }
#endif
    }
}
