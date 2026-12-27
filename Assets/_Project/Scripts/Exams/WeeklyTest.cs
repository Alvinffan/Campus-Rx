using CampusRx.Core;
using CampusRx.MiniGames;
using CampusRx.Phone;
using CampusRx.Quests;
using UnityEngine;

namespace CampusRx.Exams
{
    /// <summary>
    /// 周测: once a week (<see cref="WeeklyTestConfig"/>) one class's pop quiz becomes a longer test. Library study
    /// sessions that week (world event library.study) cross out wrong options. The grade pays credits / mood, the
    /// class monitor announces it the evening before, and missing it costs credits. Saved in SaveData.flags.
    /// </summary>
    public sealed class WeeklyTest : MonoBehaviour
    {
        const string PrepFlag = "weeklytest.prep=", DoneFlag = "weeklytest.done=", LastFlag = "weeklytest.last=", BonusFlag = "weeklytest.bonus=";

        [SerializeField] GameSession session;
        [SerializeField] WeeklyTestConfig config;
        [SerializeField] SaveService save;
        [SerializeField] PhoneService phone;
        [Tooltip("Optional: 学霸圈 friendly gives extra hints.")]
        [SerializeField] CampusRx.Social.ReputationService reputation;
        [Tooltip("Optional: the 期中周 test is the 期中考试 (more questions, credits multiplied).")]
        [SerializeField] CampusRx.Events.MidtermWeek midterm;
        [Tooltip("Optional: approved sick leave (病假条) excuses a missed test.")]
        [SerializeField] CampusRx.Health.SickLeave sickLeave;

        int prepWeek = -1, prepCount;
        int doneWeek = -1, missedCheckedWeek = -1, announcedWeek = -1;
        string lastGrade = "";
        int bonusHints;

        public WeeklyTestConfig Config => config;
        /// <summary>Study sessions counted for the current week.</summary>
        public int PrepThisWeek => session != null && session.Clock != null && prepWeek == Week(session.Clock.Now.Day) ? prepCount : 0;
        public int HintsNow => config == null ? 0 : Mathf.Min(config.maxHints, PrepThisWeek * config.hintsPerStudy + bonusHints);

        /// <summary>Extra crossed-out options for the next test (e.g. a revision book from a parcel); used up by it.</summary>
        public void AddBonusHints(int n) => bonusHints = Mathf.Max(0, bonusHints + n);
        public int BonusHints => bonusHints;
        public bool DoneThisWeek => session != null && session.Clock != null && doneWeek == Week(session.Clock.Now.Day);
        /// <summary>Last grade letter (A/B/C) or empty.</summary>
        public string LastGrade => lastGrade;

        public void SetMidterm(CampusRx.Events.MidtermWeek week) => midterm = week;

        public void Configure(GameSession session, WeeklyTestConfig config, SaveService save, PhoneService phone)
        {
            this.session = session; this.config = config; this.save = save; this.phone = phone;
        }

        static int Week(int day) => day / 7;

        /// <summary>True if the test on <paramref name="day"/> is the 期中考试.</summary>
        public bool IsMidterm(int day) => midterm != null && midterm.Config != null && midterm.IsMidtermWeek(day);

        void OnEnable()
        {
            QuestEvents.Raised += OnEvent;
            if (session != null && session.Clock != null)
            {
                session.Clock.MinuteChanged += OnMinute;
                session.Clock.Jumped += OnJumped;
            }
            if (save == null) return;
            save.Saving += OnSaving;
            save.Loaded += OnLoaded;
        }

        void OnDisable()
        {
            QuestEvents.Raised -= OnEvent;
            if (session != null && session.Clock != null)
            {
                session.Clock.MinuteChanged -= OnMinute;
                session.Clock.Jumped -= OnJumped;
            }
            if (save == null) return;
            save.Saving -= OnSaving;
            save.Loaded -= OnLoaded;
        }

        void OnEvent(string id)
        {
            if (id != "library.study" || session == null || session.Clock == null) return;
            int week = Week(session.Clock.Now.Day);
            if (prepWeek != week) { prepWeek = week; prepCount = 0; }
            prepCount++;
        }

        // Evaluated a frame later: loading a save jumps the clock before the saved flags arrive.
        bool dirty;
        void OnJumped(GameTime from, GameTime to) => dirty = true;
        void OnMinute(GameTime now) => dirty = true;

        void LateUpdate()
        {
            if (!dirty || session == null || session.Clock == null) return;
            dirty = false;
            Evaluate(session.Clock.Now);
        }

        void Evaluate(GameTime now)
        {
            if (config == null || session == null || session.Schedule == null) return;
            var course = FindCourse();
            if (course == null) return;
            int week = Week(now.Day);
            int testDay = week * 7 + (int)config.weekday;
            if (testDay < config.firstDay) return;

            // Evening before: the monitor reminds the class group.
            if (announcedWeek != week && now.Day == testDay - 1 && now.Hour >= config.announceHour && doneWeek != week)
            {
                announcedWeek = week;
                if (phone != null)
                    phone.Post(PhoneThreads.Class, "phone.sender.monitor", IsMidterm(testDay) ? "midterm.exam_announce" : "exam.announce", new object[] { course.nameKey != null ? Loc.Get(course.nameKey) : "", HintsNow });
            }

            // After the class ended without the test: missed.
            if (missedCheckedWeek != week && doneWeek != week && now >= course.EndOn(testDay))
            {
                missedCheckedWeek = week;
                if (save != null && save.Attendance.Has(testDay, course.courseId)) return; // attended (quiz didn't run)
                if (sickLeave != null && sickLeave.Covers(testDay))
                {
                    sickLeave.MarkUsed();
                    lastGrade = "-";
                    if (phone != null) phone.Post(PhoneThreads.Counselor, "phone.sender.counselor", "leave.exam", new object[] { Loc.Get(course.nameKey) });
                    return;
                }
                session.ModifyStats(credits: config.missedCredits);
                session.Toast("exam.missed", Loc.Get(course.nameKey), config.missedCredits);
                lastGrade = "-";
                if (phone != null) phone.Post(PhoneThreads.Counselor, "phone.sender.counselor", "exam.missed_msg", new object[] { Loc.Get(course.nameKey) });
            }
        }

        ClassSession FindCourse()
        {
            foreach (var s in session.Schedule.sessions)
                if (s != null && s.courseId == config.courseId && s.IsOn(config.weekday)) return s;
            return null;
        }

        /// <summary>True if attending this class today is the weekly test (not taken yet).</summary>
        public bool IsTest(ClassSession course, int day)
        {
            if (config == null || course == null || course.courseId != config.courseId) return false;
            if ((Weekday)(day % 7) != config.weekday || day < config.firstDay) return false;
            return doneWeek != Week(day);
        }

        /// <summary>Turns a pop-quiz request into the test.</summary>
        public void Prepare(MiniGameRequest request)
        {
            if (config == null || request == null) return;
            request.mode = "exam";
            request.questionCount = config.questionCount;
            if (session != null && session.Clock != null && IsMidterm(session.Clock.Now.Day)) request.questionCount = midterm.Config.examQuestions;
            request.difficulty = config.difficulty;
            request.hints = HintsNow + (reputation != null && reputation.Config != null && reputation.IsFriendly("scholars") ? reputation.Config.scholarsExtraHints : 0);
        }

        /// <summary>Grades the finished test, pays the grade's rewards and returns its toast.</summary>
        public void Grade(MiniGameResult result, int day, out string toastKey, out object[] toastArgs)
        {
            doneWeek = Week(day);
            missedCheckedWeek = doneWeek;
            bonusHints = 0;
            toastKey = null; toastArgs = null;
            if (config == null || result == null || !result.Completed || result.maxScore <= 0) return;
            float frac = (float)result.score / result.maxScore;
            int credits; float mood; string grade;
            if (frac >= config.gradeA) { grade = "A"; credits = config.creditsA; mood = config.moodA; }
            else if (frac >= config.gradeB) { grade = "B"; credits = config.creditsB; mood = config.moodB; }
            else { grade = "C"; credits = config.creditsC; mood = config.moodC; }
            lastGrade = grade;
            bool mid = IsMidterm(day);
            if (mid) credits *= midterm.Config.creditMultiplier;
            session.ModifyStats(credits: credits, mood: mood);
            if (mid)
            {
                QuestEvents.Raise("exam.midterm");
                QuestEvents.Raise("exam.midterm." + grade.ToLowerInvariant());
            }
            QuestEvents.Raise("exam.taken");
            if (grade == "A") QuestEvents.Raise("exam.ace");
            toastKey = grade == "A" ? "exam.result_a" : grade == "B" ? "exam.result_b" : "exam.result_c";
            if (mid) toastKey = "midterm." + toastKey.Substring(5);
            toastArgs = new object[] { result.score, result.maxScore, credits };
            if (phone != null)
                phone.Post(PhoneThreads.Class, "phone.sender.monitor", (mid ? "midterm." : "exam.") + (grade == "A" ? "posted_a" : grade == "B" ? "posted_b" : "posted_c"), new object[] { result.score, result.maxScore });
        }

        void OnSaving(SaveData data)
        {
            data.flags.RemoveAll(f => f.StartsWith("weeklytest."));
            data.flags.Add(PrepFlag + prepWeek + ":" + prepCount);
            data.flags.Add(DoneFlag + doneWeek + ":" + missedCheckedWeek + ":" + announcedWeek);
            data.flags.Add(LastFlag + lastGrade);
            data.flags.Add(BonusFlag + bonusHints);
        }

        void OnLoaded(SaveData data)
        {
            prepWeek = -1; prepCount = 0; doneWeek = -1; missedCheckedWeek = -1; announcedWeek = -1; lastGrade = ""; bonusHints = 0;
            if (data.flags == null) return;
            foreach (var f in data.flags)
            {
                if (f.StartsWith(PrepFlag))
                {
                    var p = f.Substring(PrepFlag.Length).Split(':');
                    if (p.Length == 2) { int.TryParse(p[0], out prepWeek); int.TryParse(p[1], out prepCount); }
                }
                else if (f.StartsWith(DoneFlag))
                {
                    var p = f.Substring(DoneFlag.Length).Split(':');
                    if (p.Length == 3) { int.TryParse(p[0], out doneWeek); int.TryParse(p[1], out missedCheckedWeek); int.TryParse(p[2], out announcedWeek); }
                }
                else if (f.StartsWith(LastFlag)) lastGrade = f.Substring(LastFlag.Length);
                else if (f.StartsWith(BonusFlag)) int.TryParse(f.Substring(BonusFlag.Length), out bonusHints);
            }
        }

        /// <summary>Tests: forget this week's state.</summary>
        public void DebugReset(int prep)
        {
            int week = session != null && session.Clock != null ? Week(session.Clock.Now.Day) : 0;
            prepWeek = week; prepCount = prep; bonusHints = 0; doneWeek = -1; missedCheckedWeek = -1; announcedWeek = -1;
        }
    }
}
