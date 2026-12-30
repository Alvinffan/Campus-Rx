using CampusRx.Core;
using CampusRx.Events;
using CampusRx.Phone;
using CampusRx.Quests;
using UnityEngine;

namespace CampusRx.Exams
{
    /// <summary>
    /// 大三大四 · 前途: from 大三上 the counselor asks 考研 or 找工作 (or 再想想, asked again weekly).
    /// 考研: library sessions from then on count; 大四上's last Sunday is 初试 (three story cards), the score out of 500
    /// arrives in 大四下 → 上岸 / 调剂 / 落榜 (then 二战 or a spring job hunt). 找工作: the summer after 大三 is an
    /// internship at a pharma company (HomeBreak's summer plan card is replaced), 大四上 brings a 秋招 interview
    /// (three cards) and an offer whose tier depends on GPA, the interview, the internship and credits.
    /// The destination is read by the graduation roll. Saved as flags "career.*"; world events career.*.
    /// </summary>
    public sealed class CareerPath : MonoBehaviour
    {
        const string Prefix = "career.";
        public enum Path { None, Kaoyan, Job }

        [SerializeField] GameSession session;
        [SerializeField] CareerPathConfig config;
        [SerializeField] PhoneService phone;
        [SerializeField] SaveService save;
        [SerializeField] FinalExamService exam;
        [SerializeField] HomeBreakView view;
        [SerializeField] Color kaoyanBack = new Color(0.10f, 0.13f, 0.24f, 1f);
        [SerializeField] Color jobBack = new Color(0.16f, 0.17f, 0.19f, 1f);
        [SerializeField] Color cardText = new Color(0.96f, 0.94f, 0.88f);

        Path path;
        int askedWeek = -1, studied, examScore = -1, resultPosted = -1, interviewScore = -1, offerDay = -1, pendingSince = -1;
        bool interned, running, springHunt;
        string destination = ""; // localized key of the outcome, e.g. career.dest.admit
        HomeBreakCard[] cards;
        int cardIndex, cardPoints;
        System.Action<int> onCardsDone;

        public Path Current => path;
        public string Destination => destination;
        public bool Interned => interned;
        public int ExamScore => examScore;
        public int InterviewScore => interviewScore;
        public bool IsRunning => running;
        /// <summary>Tests (full playtest): no 考研 / 求职 cards (they wait for Enter).</summary>
        public bool DebugSuspended { get; set; }
        public HomeBreakView View => view;
        public int Studied => studied;

        int Sem => exam != null ? exam.Semester : 1;
        int DayOf(int week, Weekday d) => (exam.SemesterStartWeek + week - 2) * 7 + (int)d;
        int LastWeek => exam != null && exam.Config != null ? exam.Config.semesterWeeks : 4;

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
            if (path != Path.Kaoyan || examScore >= 0) return;
            if (id == "library.study") studied++;
            else if (id == "midterm.allnighter") studied += 2;
        }

        void Update()
        {
            if (DebugSuspended || running || session == null || session.Clock == null || config == null || exam == null || phone == null) return;
            var now = session.Clock.Now;
            int sem = Sem;

            // Choosing.
            if (path == Path.None && sem >= config.chooseSemester)
            {
                if (sem >= config.defaultSemester) { Choose(Path.Job, silent: true); return; }
                if (askedWeek != now.Week && now.Weekday == Weekday.Monday && now.MinuteOfDay >= config.askAt.Minutes)
                {
                    string key = askedWeek < 0 ? "career.ask" : "career.ask_again";
                    askedWeek = now.Week;
                    phone.Post(PhoneThreads.Counselor, "phone.sender.counselor", key, new object[0],
                        new[]
                        {
                            new PhoneReply("career.reply_kaoyan", () => Choose(Path.Kaoyan, false)),
                            new PhoneReply("career.reply_job", () => Choose(Path.Job, false)),
                            new PhoneReply("career.reply_later", () => { }),
                        });
                }
                return;
            }

            if (path == Path.Kaoyan)
            {
                // 初试 on the weekend before the exam semester's final week.
                if (examScore < 0 && sem == config.examSemester)
                {
                    var at = new GameTime(DayOf(Mathf.Max(1, LastWeek - config.examWeeksBeforeEnd), config.examDay), config.examAt.Minutes);
                    if (now >= at && Free()) StartCards(config.examCards, kaoyanBack, "career.glyph.kaoyan", "career.header.exam", FinishExam);
                }
                else if (examScore < 0 && sem > config.examSemester) FinishExam(0); // skipped somehow: grade with no card points
                // Results in the next semester.
                if (examScore >= 0 && resultPosted < 0 && sem > config.examSemester
                    && now >= new GameTime(DayOf(1, config.resultDay), config.resultAt.Minutes))
                    PostResult();
            }
            else if (path == Path.Job)
            {
                bool due = interviewScore < 0 && (sem == config.interviewSemester || springHunt)
                    && now >= new GameTime(springHunt ? DayOf(2, config.interviewDay) : DayOf(config.interviewWeek, config.interviewDay), config.interviewAt.Minutes);
                if (interviewScore < 0 && sem > config.interviewSemester && !springHunt && !due) due = true; // missed the window: interview now
                if (due && Free()) StartCards(config.interviewCards, jobBack, "career.glyph.job", "career.header.interview", FinishInterview);
                if (interviewScore >= 0 && offerDay >= 0 && string.IsNullOrEmpty(destination) && now >= new GameTime(offerDay, 10 * 60))
                    PostOffer();
            }
        }

        bool Free()
        {
            if (session.IsBusy || session.UiOpen) return false;
            if (pendingSince < 0) { pendingSince = session.Clock.Now.TotalMinutes; return false; }
            return true;
        }

        void Choose(Path p, bool silent)
        {
            path = p;
            studied = 0;
            QuestEvents.Raise(p == Path.Kaoyan ? "career.kaoyan" : "career.job");
            if (silent) { phone.Post(PhoneThreads.Counselor, "phone.sender.counselor", "career.default_job"); return; }
            phone.Post(PhoneThreads.Counselor, "phone.sender.counselor", p == Path.Kaoyan ? "career.chose_kaoyan" : "career.chose_job",
                new object[] { config.studyTarget });
        }

        /// <summary>HomeBreak asks: the summer after this semester is an internship (找工作, 大三下).</summary>
        public bool InternThisSummer(int finishedSemester) => path == Path.Job && !interned && finishedSemester == config.interviewSemester - 1;
        /// <summary>HomeBreak asks: 考研 students stay to revise in this summer.</summary>
        public bool RevisionThisSummer(int finishedSemester) => path == Path.Kaoyan && finishedSemester == config.examSemester - 1;

        public void MarkInterned()
        {
            interned = true;
            QuestEvents.Raise("career.intern");
        }

        public void CountSummerRevision(int sessions) { if (path == Path.Kaoyan) studied += sessions; }

        // ---- cards ----

        void StartCards(HomeBreakCard[] list, Color back, string glyph, string header, System.Action<int> done)
        {
            if (view == null || list == null || list.Length == 0) { done(0); return; }
            running = true;
            pendingSince = -1;
            cards = list;
            cardIndex = 0;
            cardPoints = 0;
            onCardsDone = done;
            session.SetBusy(true);
            session.Clock.Paused = true;
            view.Open(back, cardText, glyph, false);
            headerKey = header;
            ShowCard();
        }

        string headerKey;

        void ShowCard()
        {
            if (cardIndex >= cards.Length) { EndCards(); return; }
            var c = cards[cardIndex];
            var labels = new string[c.options.Length];
            for (int i = 0; i < labels.Length; i++) labels[i] = Loc.Get($"career.{c.id}.{c.options[i].id}");
            view.ShowCard(Loc.Get(headerKey, cardIndex + 1, cards.Length), Loc.Get($"career.{c.id}.title"), Loc.Get($"career.{c.id}.text"), labels, Pick);
        }

        void Pick(int i)
        {
            var c = cards[cardIndex];
            var o = c.options[Mathf.Clamp(i, 0, c.options.Length - 1)];
            cardPoints += o.points;
            if (o.mood != 0f) session.ModifyStats(mood: o.mood, notify: false);
            view.ShowResult(Loc.Get($"career.{c.id}.{o.id}.result"), () => { cardIndex++; ShowCard(); });
        }

        void EndCards()
        {
            view.Close();
            session.Clock.Paused = false;
            session.SetBusy(false);
            running = false;
            var cb = onCardsDone;
            onCardsDone = null;
            cb?.Invoke(cardPoints);
        }

        float Gpa01()
        {
            var h = exam != null ? exam.History : "";
            if (string.IsNullOrEmpty(h)) return 0.6f;
            float sum = 0f;
            foreach (var ch in h) sum += ch == 'A' ? 1f : ch == 'B' ? 0.75f : ch == 'C' ? 0.5f : ch == 'D' ? 0.25f : 0f;
            return sum / h.Length;
        }

        void FinishExam(int points)
        {
            var rng = new System.Random(session.Clock.Now.Day * 31 + studied);
            float study01 = Mathf.Clamp01((float)studied / Mathf.Max(1, config.studyTarget));
            examScore = Mathf.Clamp(config.examBase + Mathf.RoundToInt(study01 * config.studyPoints) + points
                + Mathf.RoundToInt(Gpa01() * config.gpaPoints) + rng.Next(config.luck + 1), 0, 500);
            session.Toast("career.exam_done");
            phone.Post(PhoneThreads.Dorm, "phone.sender.roommate1", "career.exam_dorm");
            QuestEvents.Raise("career.exam");
        }

        void PostResult()
        {
            resultPosted = session.Clock.Now.Day;
            string key = examScore >= config.admitLine ? "admit" : examScore >= config.adjustLine ? "adjust" : "fail";
            if (key == "fail")
            {
                phone.Post(PhoneThreads.Counselor, "phone.sender.counselor", "career.result.fail", new object[] { examScore, config.adjustLine }, new[]
                {
                    new PhoneReply("career.reply_retry", () => { destination = "career.dest.retry"; QuestEvents.Raise("career.retry"); }),
                    new PhoneReply("career.reply_spring", () => { path = Path.Job; springHunt = true; interviewScore = -1; offerDay = -1; destination = ""; }),
                });
                return;
            }
            destination = "career.dest." + key;
            phone.Post(PhoneThreads.Counselor, "phone.sender.counselor", "career.result." + key, new object[] { examScore, config.admitLine });
            phone.Post(PhoneThreads.Family, "phone.sender.mum", "career.mum." + key);
            session.Toast("career.toast." + key, examScore);
            QuestEvents.Raise("career." + key);
        }

        void FinishInterview(int points)
        {
            float credits01 = Mathf.Clamp01((float)session.Stats.credits / Mathf.Max(1, config.creditTarget));
            interviewScore = Mathf.Clamp(Mathf.RoundToInt(Gpa01() * 40f) + points + (interned ? config.internBonus : 0)
                + Mathf.RoundToInt(credits01 * config.creditPoints), 0, 100);
            offerDay = session.Clock.Now.Day + config.offerAfterDays;
            session.Toast("career.interview_done");
            QuestEvents.Raise("career.interview");
        }

        void PostOffer()
        {
            string tier = interviewScore >= config.goodOffer ? "good" : interviewScore >= config.okOffer ? "ok" : "basic";
            destination = "career.dest." + tier;
            phone.Post(PhoneThreads.Counselor, "phone.sender.hr", "career.offer." + tier);
            phone.Post(PhoneThreads.Family, "phone.sender.mum", "career.mum.offer");
            session.Toast("career.toast.offer", Loc.Get(destination));
            QuestEvents.Raise("career.offer");
            if (tier == "good") QuestEvents.Raise("career.offer_good");
        }

        // ---- save ----

        void OnSaving(SaveData data)
        {
            data.flags.RemoveAll(f => f.StartsWith(Prefix));
            data.flags.Add($"{Prefix}path={(int)path}");
            data.flags.Add($"{Prefix}asked={askedWeek}");
            data.flags.Add($"{Prefix}studied={studied}");
            data.flags.Add($"{Prefix}exam={examScore}");
            data.flags.Add($"{Prefix}result={resultPosted}");
            data.flags.Add($"{Prefix}iv={interviewScore}");
            data.flags.Add($"{Prefix}offer={offerDay}");
            data.flags.Add($"{Prefix}intern={(interned ? 1 : 0)}");
            data.flags.Add($"{Prefix}spring={(springHunt ? 1 : 0)}");
            data.flags.Add($"{Prefix}dest={destination}");
        }

        void OnLoaded(SaveData data)
        {
            path = Path.None; askedWeek = -1; studied = 0; examScore = -1; resultPosted = -1; interviewScore = -1; offerDay = -1;
            interned = springHunt = false; destination = ""; pendingSince = -1;
            foreach (var f in data.flags)
            {
                if (!f.StartsWith(Prefix)) continue;
                int eq = f.IndexOf('=');
                if (eq < 0) continue;
                string k = f.Substring(Prefix.Length, eq - Prefix.Length), v = f.Substring(eq + 1);
                int.TryParse(v, out var n);
                switch (k)
                {
                    case "path": path = (Path)n; break;
                    case "asked": askedWeek = n; break;
                    case "studied": studied = n; break;
                    case "exam": examScore = n; break;
                    case "result": resultPosted = n; break;
                    case "iv": interviewScore = n; break;
                    case "offer": offerDay = n; break;
                    case "intern": interned = n == 1; break;
                    case "spring": springHunt = n == 1; break;
                    case "dest": destination = v; break;
                }
            }
        }

        /// <summary>Tests.</summary>
        public void DebugChoose(Path p) => Choose(p, false);
        public void DebugSetStudied(int n) => studied = n;
        public void DebugReset()
        {
            path = Path.None; askedWeek = -1; studied = 0; examScore = -1; resultPosted = -1; interviewScore = -1; offerDay = -1;
            interned = springHunt = false; destination = ""; pendingSince = -1;
        }

        public void Configure(GameSession s, CareerPathConfig c, PhoneService p, SaveService sv, FinalExamService e, HomeBreakView v)
        { session = s; config = c; phone = p; save = sv; exam = e; view = v; }
    }
}
