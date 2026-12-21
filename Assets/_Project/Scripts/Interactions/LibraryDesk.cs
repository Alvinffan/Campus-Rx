using System.Collections.Generic;
using CampusRx.Core;
using UnityEngine;

namespace CampusRx.Interactions
{
    /// <summary>
    /// In the library's reading hall: <see cref="Mode.Study"/> (自习 at a reading table: time passes, energy and mood
    /// down, every few sessions a credit) or <see cref="Mode.Job"/> (勤工助学 at the returned-books cart: the 整理书籍
    /// mini-game, then the shift's time passes and the pay scales with the score; once a day). Totals are saved in
    /// SaveData.flags.
    /// </summary>
    public sealed class LibraryDesk : ScriptedInteractable
    {
        public enum Mode { Study, Job }

        [SerializeField] Mode mode;
        [SerializeField] LibraryConfig config;
        [SerializeField] SaveService save;
        [Tooltip("Job only: runs the shelving mini-game (without it the shift is paid in full behind a blackout).")]
        [SerializeField] CampusRx.MiniGames.MiniGameRunner miniGames;
        [SerializeField] CampusRx.MiniGames.MiniGameDefinition shelvingGame;
        [Tooltip("Study only: 期中周 seat rush (no seat → no study).")]
        [SerializeField] CampusRx.Events.MidtermWeek midterm;

        int jobScore = -1, jobMax;

        const string StudyFlag = "library.study=", JobFlag = "library.job=";

        /// <summary>Study sessions so far, and job shifts on <see cref="jobDay"/>.</summary>
        static int studySessions, jobShifts, jobDay = -1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { studySessions = 0; jobShifts = 0; jobDay = -1; }

        public static int StudySessions => studySessions;
        /// <summary>Tests: what the last shift paid.</summary>
        public int LastJobPay { get; private set; }
        public Mode DeskMode => mode;

        public override string PromptKey => mode == Mode.Study ? "interact.study" : "interact.library_job";

        protected override void OnEnable()
        {
            base.OnEnable();
            if (save == null || mode != Mode.Study) return; // one desk owns the save data
            save.Saving += OnSaving;
            save.Loaded += OnLoaded;
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            if (save == null || mode != Mode.Study) return;
            save.Saving -= OnSaving;
            save.Loaded -= OnLoaded;
        }

        void OnSaving(SaveData data)
        {
            data.flags.RemoveAll(f => f.StartsWith(StudyFlag) || f.StartsWith(JobFlag));
            data.flags.Add(StudyFlag + studySessions);
            data.flags.Add(JobFlag + jobDay + ":" + jobShifts);
        }

        void OnLoaded(SaveData data)
        {
            studySessions = 0; jobShifts = 0; jobDay = -1;
            if (data.flags == null) return;
            foreach (var f in data.flags)
            {
                if (f.StartsWith(StudyFlag)) int.TryParse(f.Substring(StudyFlag.Length), out studySessions);
                else if (f.StartsWith(JobFlag))
                {
                    var parts = f.Substring(JobFlag.Length).Split(':');
                    if (parts.Length == 2) { int.TryParse(parts[0], out jobDay); int.TryParse(parts[1], out jobShifts); }
                }
            }
        }

        public override void Interact(GameSession session)
        {
            if (!CanStart(session) || config == null) return;
            var now = session.Clock.Now;
            if (!config.IsOpenAt(now.MinuteOfDay))
            {
                session.Toast("library.closed", config.open.hour, config.open.minute, config.close.hour, config.close.minute);
                return;
            }
            if (mode == Mode.Study)
            {
                if (session.Stats.energy < config.studyMinEnergy) { session.Toast("library.too_tired"); return; }
                if (midterm != null && !midterm.TryTakeSeat(session)) return;
            }
            else
            {
                if (jobDay == now.Day && jobShifts >= config.jobShiftsPerDay) { session.Toast("library.job_done_today"); return; }
                if (session.Stats.energy < config.jobMinEnergy) { session.Toast("library.too_tired"); return; }
                jobScore = -1;
                if (miniGames != null && shelvingGame != null && miniGames.TryRun(shelvingGame,
                        new CampusRx.MiniGames.MiniGameRequest { seed = Random.Range(int.MinValue, int.MaxValue) }, r =>
                        {
                            if (r == null || !r.Completed) { session.Toast("library.job_quit"); return; }
                            jobScore = r.score; jobMax = Mathf.Max(1, r.maxScore);
                            RunScripted(session);
                        }))
                    return;
            }
            RunScripted(session);
        }

        protected override void ApplyScripted(GameSession session)
        {
            var now = session.Clock.Now;
            if (mode == Mode.Study)
            {
                JumpClockWithoutDrain(session, now.AddMinutes(config.studyMinutes));
                studySessions++;
                int credit = studySessions % config.studySessionsPerCredit == 0 ? 1 : 0;
                session.ModifyStats(credits: credit, energy: config.studyEnergy, mood: config.studyMood);
                QueueToast(credit > 0 ? "library.study_credit" : "library.study_done", config.studyMinutes, studySessions);
                CampusRx.Quests.QuestEvents.Raise("library.study");
            }
            else
            {
                if (jobDay != now.Day) { jobDay = now.Day; jobShifts = 0; }
                jobShifts++;
                JumpClockWithoutDrain(session, now.AddMinutes(config.jobMinutes));
                int pay = config.jobPay;
                if (jobScore >= 0)
                {
                    float share = config.jobBasePayFraction + (1f - config.jobBasePayFraction) * jobScore / (float)jobMax;
                    pay = Mathf.RoundToInt(config.jobPay * share) + (jobScore >= jobMax ? config.jobPerfectBonus : 0);
                }
                session.ModifyStats(money: pay, energy: config.jobEnergy, mood: config.jobMood);
                if (jobScore >= 0) QueueToast("library.job_paid_sorted", jobScore, jobMax, pay);
                else QueueToast("library.job_paid", pay);
                LastJobPay = pay;
                jobScore = -1;
                CampusRx.Quests.QuestEvents.Raise("library.job");
            }
        }

#if UNITY_EDITOR
        public void Configure(Mode deskMode, LibraryConfig settings, SaveService saveService) { mode = deskMode; config = settings; save = saveService; }
        public void ConfigureMidterm(CampusRx.Events.MidtermWeek week) => midterm = week;
        public void ConfigureJobGame(CampusRx.MiniGames.MiniGameRunner runner, CampusRx.MiniGames.MiniGameDefinition game) { miniGames = runner; shelvingGame = game; }
        public static void DebugReset() { studySessions = 0; jobShifts = 0; jobDay = -1; }
#endif
    }
}
