using CampusRx.Core;
using CampusRx.Events;
using CampusRx.Phone;
using CampusRx.Quests;
using UnityEngine;

namespace CampusRx.Exams
{
    /// <summary>
    /// 大学英语四六级: from 大一下 the monitor opens sign-up each semester (¥30, reply 报名); on the exam Sunday the
    /// sitting is three story cards (听力 / 阅读 / 写作) on HomeBreakView; the score arrives in the next semester.
    /// Passing CET-4 opens CET-6. English classes and library sessions since the last sitting raise the score.
    /// Saved as flags "cet.*"; world events cet.register / cet.sit / cet.pass4 / cet.pass6 / cet.fail / cet.missed.
    /// </summary>
    public sealed class CetExam : MonoBehaviour
    {
        const string Prefix = "cet.";

        [SerializeField] GameSession session;
        [SerializeField] CetConfig config;
        [SerializeField] PhoneService phone;
        [SerializeField] SaveService save;
        [SerializeField] FinalExamService exam;
        [SerializeField] HomeBreakView view;
        [SerializeField] Color back = new Color(0.12f, 0.2f, 0.18f, 1f);
        [SerializeField] Color cardText = new Color(0.96f, 0.95f, 0.9f);

        int passed;                 // 0 none, 4 = CET-4, 6 = CET-6
        int askedSem = -1, registeredSem = -1, satSem = -1, eveSem = -1;
        int pendingScore = -1, pendingLevel, english, study, pendingSince = -1;
        bool running;
        int cardIndex, cardPoints;

        public int Passed => passed;
        public bool Registered => registeredSem == Sem;
        public int PendingScore => pendingScore;
        public int LastScore { get; private set; } = -1;
        public bool IsRunning => running;
        public HomeBreakView View => view;
        public CetConfig Config => config;
        /// <summary>Tests (full playtest): no cards (they wait for Enter).</summary>
        public bool DebugSuspended { get; set; }

        /// <summary>This is a week with a CET sitting the player could take (NPC small talk).</summary>
        public bool IsExamWeek => session != null && session.Clock != null && config != null && passed < 6
            && Sem >= config.firstSemester && Sem <= config.lastSemester && session.Clock.Now.Day / 7 == DayOf(config.examWeek, config.examDay) / 7;

        int Sem => exam != null ? exam.Semester : 1;
        int DayOf(int week, Weekday d) => ((exam != null ? exam.SemesterStartWeek : 1) + week - 2) * 7 + (int)d;
        int NextLevel => passed >= 4 ? 6 : 4;
        string LevelName(int level) => Loc.Get(level == 6 ? "cet.level6" : "cet.level4");

        void OnEnable()
        {
            QuestEvents.Raised += OnEvent;
            if (save == null) return;
            save.Saving += OnSaving;
            save.Loaded += OnLoaded;
        }

        void OnDisable()
        {
            QuestEvents.Raised -= OnEvent;
            if (save == null) return;
            save.Saving -= OnSaving;
            save.Loaded -= OnLoaded;
        }

        void OnEvent(string id)
        {
            if (id == "class.course.english") english++;
            else if (id == "library.study") study++;
            else if (id == "midterm.allnighter") study += 2;
        }

        void Update()
        {
            if (DebugSuspended || running || session == null || session.Clock == null || config == null || phone == null) return;
            var now = session.Clock.Now;
            int sem = Sem;

            // Scores from the last sitting.
            if (pendingScore >= 0 && satSem < sem && now >= new GameTime(DayOf(config.resultWeek, config.resultDay), config.resultAt.Minutes))
                PostResult();

            if (passed >= 6 || sem < config.firstSemester || sem > config.lastSemester) return;

            // Sign-up.
            if (askedSem != sem && now >= new GameTime(DayOf(config.registerWeek, config.registerDay), config.registerAt.Minutes)
                && now < new GameTime(DayOf(config.examWeek, config.examDay), 0))
            {
                askedSem = sem;
                int level = NextLevel;
                phone.Post(PhoneThreads.Class, "phone.sender.monitor", "cet.register", new object[] { LevelName(level), config.fee },
                    new[]
                    {
                        new PhoneReply("cet.reply_register", Register, config.fee),
                        new PhoneReply("cet.reply_skip", () => { }),
                    });
            }
            if (registeredSem != sem || satSem == sem) return;

            var at = new GameTime(DayOf(config.examWeek, config.examDay), config.examAt.Minutes);
            // The evening before.
            if (eveSem != sem && now >= new GameTime(at.Day - 1, config.eveAt.Minutes) && now < at)
            {
                eveSem = sem;
                phone.Post(PhoneThreads.Dorm, "phone.sender.roommate2", "cet.eve", new object[] { LevelName(NextLevel) });
            }
            if (now < at) return;
            if (now.TotalMinutes > at.TotalMinutes + config.lateMinutes)
            {
                satSem = sem;
                session.Toast("cet.missed", LevelName(NextLevel));
                QuestEvents.Raise("cet.missed");
                return;
            }
            if (Free()) StartSitting();
        }

        bool Free()
        {
            if (session.IsBusy || session.UiOpen) return false;
            if (pendingSince < 0) { pendingSince = session.Clock.Now.TotalMinutes; return false; }
            return true;
        }

        void Register()
        {
            if (session.Stats.money < config.fee) { session.Toast("cet.no_money", config.fee); return; }
            session.ModifyStats(money: -config.fee, notify: false);
            registeredSem = Sem;
            session.Toast("cet.registered", LevelName(NextLevel), config.examWeek);
            QuestEvents.Raise("cet.register");
        }

        // ---- the sitting ----

        void StartSitting()
        {
            if (view == null || config.cards == null || config.cards.Length == 0) { Finish(0); return; }
            running = true;
            pendingSince = -1;
            cardIndex = 0;
            cardPoints = 0;
            session.SetBusy(true);
            session.Clock.Paused = true;
            view.Open(back, cardText, "cet.glyph", false);
            ShowCard();
        }

        void ShowCard()
        {
            if (cardIndex >= config.cards.Length) { EndCards(); return; }
            var c = config.cards[cardIndex];
            var labels = new string[c.options.Length];
            for (int i = 0; i < labels.Length; i++) labels[i] = Loc.Get($"cet.{c.id}.{c.options[i].id}");
            view.ShowCard(Loc.Get("cet.header", LevelName(NextLevel), cardIndex + 1, config.cards.Length), Loc.Get($"cet.{c.id}.title"), Loc.Get($"cet.{c.id}.text"), labels, Pick);
        }

        void Pick(int i)
        {
            var c = config.cards[cardIndex];
            var o = c.options[Mathf.Clamp(i, 0, c.options.Length - 1)];
            cardPoints += o.points;
            if (o.mood != 0f) session.ModifyStats(mood: o.mood, notify: false);
            view.ShowResult(Loc.Get($"cet.{c.id}.{o.id}.result"), () => { cardIndex++; ShowCard(); });
        }

        void EndCards()
        {
            view.Close();
            session.Clock.Paused = false;
            session.SetBusy(false);
            running = false;
            Finish(cardPoints);
        }

        void Finish(int points)
        {
            int sem = Sem, level = NextLevel;
            var rng = new System.Random(session.Clock.Now.Day * 37 + english * 7 + study);
            float eng01 = Mathf.Clamp01((float)english / config.englishTarget), study01 = Mathf.Clamp01((float)study / config.studyTarget);
            pendingScore = Mathf.Clamp(config.scoreBase + Mathf.RoundToInt(eng01 * config.englishPoints) + Mathf.RoundToInt(study01 * config.studyPoints)
                + points + rng.Next(config.luck + 1) - (level == 6 ? config.cet6Harder : 0), 0, 710);
            pendingLevel = level;
            satSem = sem;
            english = study = 0;
            var end = new GameTime(DayOf(config.examWeek, config.examDay), config.examAt.Minutes + config.durationMinutes);
            if (session.Clock.Now < end) session.Clock.JumpTo(end);
            session.Toast("cet.done", LevelName(level));
            QuestEvents.Raise("cet.sit");
        }

        void PostResult()
        {
            int score = pendingScore, level = pendingLevel;
            pendingScore = -1;
            LastScore = score;
            string name = LevelName(level);
            phone.Post(PhoneThreads.Class, "phone.sender.monitor", "cet.result_out", new object[] { name });
            if (score >= config.passLine)
            {
                passed = Mathf.Max(passed, level);
                session.ModifyStats(mood: config.passMood, notify: false);
                session.Toast("cet.toast.pass", name, score);
                phone.Post(PhoneThreads.Family, "phone.sender.mum", level == 6 ? "cet.mum.pass6" : "cet.mum.pass4", new object[] { score });
                QuestEvents.Raise(level == 6 ? "cet.pass6" : "cet.pass4");
            }
            else
            {
                session.ModifyStats(mood: config.failMood, notify: false);
                session.Toast("cet.toast.fail", name, score, config.passLine - score);
                QuestEvents.Raise("cet.fail");
            }
        }

        // ---- save ----

        void OnSaving(SaveData data)
        {
            data.flags.RemoveAll(f => f.StartsWith(Prefix));
            data.flags.Add($"{Prefix}passed={passed}");
            data.flags.Add($"{Prefix}asked={askedSem}");
            data.flags.Add($"{Prefix}reg={registeredSem}");
            data.flags.Add($"{Prefix}sat={satSem}");
            data.flags.Add($"{Prefix}eve={eveSem}");
            data.flags.Add($"{Prefix}score={pendingScore}");
            data.flags.Add($"{Prefix}level={pendingLevel}");
            data.flags.Add($"{Prefix}eng={english}");
            data.flags.Add($"{Prefix}study={study}");
        }

        void OnLoaded(SaveData data)
        {
            DebugReset();
            foreach (var f in data.flags)
            {
                if (!f.StartsWith(Prefix)) continue;
                int eq = f.IndexOf('=');
                if (eq < 0) continue;
                string k = f.Substring(Prefix.Length, eq - Prefix.Length);
                int.TryParse(f.Substring(eq + 1), out var n);
                switch (k)
                {
                    case "passed": passed = n; break;
                    case "asked": askedSem = n; break;
                    case "reg": registeredSem = n; break;
                    case "sat": satSem = n; break;
                    case "eve": eveSem = n; break;
                    case "score": pendingScore = n; break;
                    case "level": pendingLevel = n; break;
                    case "eng": english = n; break;
                    case "study": study = n; break;
                }
            }
        }

        /// <summary>Tests.</summary>
        public void DebugReset()
        {
            passed = 0; askedSem = registeredSem = satSem = eveSem = -1; pendingScore = -1; pendingLevel = 0; english = study = 0; pendingSince = -1;
            LastScore = -1;
        }
        public void DebugSetPrep(int englishClasses, int studySessions) { english = englishClasses; study = studySessions; }

        public void Configure(GameSession s, CetConfig c, PhoneService p, SaveService sv, FinalExamService e, HomeBreakView v)
        { session = s; config = c; phone = p; save = sv; exam = e; view = v; }
    }
}
