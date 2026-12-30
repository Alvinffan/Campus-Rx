using CampusRx.Core;
using CampusRx.Exams;
using CampusRx.Phone;
using CampusRx.Quests;
using UnityEngine;

namespace CampusRx.Events
{
    /// <summary>
    /// 体测: every autumn semester, week 2 Thursday. The class monitor reminds at noon; from 15:00 the first time the
    /// player is free the PE teacher calls the class to the track: one card (sprint all out / jog with roommates /
    /// get the PE rep to "help" with the stopwatch), instant random grade. Flavour only.
    /// Flags "fitness.done=<semester>"; world events fitness.test / fitness.good.
    /// </summary>
    public sealed class FitnessTest : MonoBehaviour
    {
        const string Flag = "fitness.done=";

        [SerializeField] GameSession session;
        [SerializeField] FitnessTestConfig config;
        [SerializeField] FinalExamService exams;
        [SerializeField] PhoneService phone;
        [SerializeField] HomeBreakView view;
        [SerializeField] SaveService save;
        [SerializeField] Color back = new Color(0.14f, 0.3f, 0.2f, 1f);
        [SerializeField] Color text = new Color(0.94f, 0.95f, 0.97f);

        int doneSemester, remindedSemester;
        float nextCheck;

        public bool IsRunning { get; private set; }
        public bool DebugSuspended { get; set; }
        public HomeBreakView View => view;
        public string LastGrade { get; private set; }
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

        public int TestDay => (exams.SemesterStartWeek - 1) * 7 + config.dayOfSemester;

        void Update()
        {
            if (DebugSuspended || IsRunning || session == null || config == null || exams == null || Time.unscaledTime < nextCheck) return;
            nextCheck = Time.unscaledTime + 0.5f;
            int sem = exams.Semester;
            if (sem % 2 != config.semesterParity || doneSemester >= sem) return;
            var now = session.Clock.Now;
            if (now.Day != TestDay) return;
            if (remindedSemester < sem && now.MinuteOfDay >= config.reminderMinute && phone != null)
            {
                remindedSemester = sem;
                phone.Post(PhoneThreads.Class, "phone.sender.monitor", "fit.remind");
            }
            if (now.MinuteOfDay >= config.openMinute && !session.InputLocked && (view == null || !view.IsShowing)) Begin();
        }

        object[] Names(string grade) => new object[] { Loc.Get("phone.sender.roommate1"), Loc.Get("phone.sender.roommate2"), Loc.Get("phone.sender.roommate3"), grade };

        /// <summary>Opens the card (tests call it directly).</summary>
        public void Begin()
        {
            if (view == null || IsRunning) return;
            IsRunning = true;
            doneSemester = exams.Semester;
            session.SetBusy(true);
            session.Clock.Paused = true;
            view.Open(back, text, "fit.glyph", false);
            var labels = new string[config.options.Length];
            for (int i = 0; i < labels.Length; i++) labels[i] = Loc.Get("fit." + config.options[i].id, Names(""));
            view.ShowCard(Loc.Get("fit.header"), Loc.Get("fit.title"), Loc.Get("fit.text", Names("")), labels, Pick);
        }

        void Pick(int k)
        {
            var o = config.options[Mathf.Clamp(k, 0, config.options.Length - 1)];
            LastGood = Random.value < o.goodChance;
            LastGrade = LastGood ? Loc.Get("fit.grade.good." + Random.Range(0, config.goodGrades)) : Loc.Get("fit.grade.bad." + Random.Range(0, config.badGrades));
            view.ShowResult(Loc.Get($"fit.{o.id}.{(LastGood ? "good" : "bad")}", Names(LastGrade)), () =>
            {
                view.Close();
                session.Clock.Paused = false;
                session.SetBusy(false);
                IsRunning = false;
                session.ModifyStats(mood: LastGood ? o.goodMood : o.badMood, energy: o.energy, favor: o.favor, notify: false);
                QuestEvents.Raise("fitness.test");
                if (LastGood) QuestEvents.Raise("fitness.good");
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
        public void Configure(GameSession s, FitnessTestConfig c, FinalExamService e, PhoneService p, HomeBreakView v, SaveService sv)
        {
            session = s; config = c; exams = e; phone = p; view = v; save = sv;
        }
        public void DebugReset() { doneSemester = 0; remindedSemester = 0; IsRunning = false; }
#endif
    }
}
