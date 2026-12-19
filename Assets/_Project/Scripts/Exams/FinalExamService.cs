using CampusRx.Core;
using CampusRx.MiniGames;
using CampusRx.Phone;
using CampusRx.Quests;
using UnityEngine;

namespace CampusRx.Exams
{
    /// <summary>
    /// 期末考试 and the semester (DESIGN.md 学期事件: 期末周 = Boss 战). Each semester lasts
    /// <see cref="FinalExamConfig.semesterWeeks"/>; the counselor announces the exam in its last week, the night before
    /// a roommate offers a cheat sheet (小抄, take it or not), and on exam day the lectern in 致远楼 opens the exam
    /// (<see cref="FinalExamDesk"/>). Missing it brings one retake a week later. The report card mixes the exam with
    /// class attendance, pays credits / mood / a scholarship and starts the next semester. Saved as flags "final.*".
    /// </summary>
    public sealed class FinalExamService : MonoBehaviour
    {
        const string Prefix = "final.";

        [SerializeField] GameSession session;
        [SerializeField] FinalExamConfig config;
        [SerializeField] PhoneService phone;
        [SerializeField] SaveService save;
        [Tooltip("In the thesis semester the defence replaces the final; after graduating semesters stop.")]
        [SerializeField] GraduationService graduation;

        int semester = 1, startWeek = 1, attended, skipped, studied, retakeDay = -1, announced = -1, cheatOffered = -1;
        bool hasCheat;
        string history = ""; // grade letters of finished semesters, e.g. "AB"

        public FinalExamConfig Config => config;
        public int Semester => semester;
        /// <summary>The game week the current semester began in.</summary>
        public int SemesterStartWeek => startWeek;
        public bool HasCheatSheet => hasCheat;
        public string History => history;
        public int ExamDayIndex => retakeDay >= 0 ? retakeDay : (startWeek + config.semesterWeeks - 2) * 7 + (int)config.examDay;
        public bool IsRetake => retakeDay >= 0;
        public string LastGrade { get; private set; }
        public int LastTotal { get; private set; }

        int OpenMinute => config.examStart.Minutes - config.openEarlyMinutes;
        int CloseMinute => config.examStart.Minutes + config.lateMinutes;

        /// <summary>Exam day, between the doors opening and the late cut-off.</summary>
        public bool IsOpen
        {
            get
            {
                if (session == null || session.Clock == null || config == null) return false;
                if (graduation != null && (graduation.IsThesisSemester || graduation.Graduated)) return false;
                var now = session.Clock.Now;
                return now.Day == ExamDayIndex && now.MinuteOfDay >= OpenMinute && now.MinuteOfDay <= CloseMinute;
            }
        }

        public GameTime ExamEnd => new GameTime(ExamDayIndex, config.examStart.Minutes + config.durationMinutes);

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
            if (id == "class.attend") attended++;
            else if (id == "class.skip") skipped++;
            else if (id == "library.study") studied++;
        }

        void Update()
        {
            if (session == null || session.Clock == null || config == null || phone == null) return;
            if (graduation != null && (graduation.IsThesisSemester || graduation.Graduated)) return;
            var now = session.Clock.Now;
            int examDay = ExamDayIndex;
            string where = Loc.Get("place." + config.placeId);

            if (announced != semester && retakeDay < 0)
            {
                var at = new GameTime(examDay - (int)config.examDay + (int)config.announceDay, config.announceAt.Minutes);
                if (now >= at)
                {
                    announced = semester;
                    phone.Post(PhoneThreads.Counselor, "phone.sender.counselor", "final.announce",
                        new object[] { semester, Loc.Get("weekday." + (int)config.examDay), config.examStart.ToString(), where, config.lateMinutes });
                }
            }

            if (cheatOffered != semester && retakeDay < 0)
            {
                var at = new GameTime(examDay - 1, config.cheatOfferAt.Minutes);
                if (now >= at && now.Day <= examDay)
                {
                    cheatOffered = semester;
                    phone.Post(PhoneThreads.Dorm, config.cheatOfferSenderKey, "final.cheat_offer", null, new[]
                    {
                        new PhoneReply("final.cheat_take", () => { hasCheat = true; QuestEvents.Raise("final.cheat_taken"); }),
                        new PhoneReply("final.cheat_refuse", () => { hasCheat = false; QuestEvents.Raise("final.cheat_refused"); }),
                    });
                }
            }

            if (now.Day > examDay || (now.Day == examDay && now.MinuteOfDay > CloseMinute))
                Missed(examDay);
        }

        void Missed(int examDay)
        {
            if (retakeDay < 0)
            {
                retakeDay = examDay + config.retakeAfterDays;
                phone.Post(PhoneThreads.Counselor, "phone.sender.counselor", "final.missed",
                    new object[] { Loc.Get("weekday." + (int)config.examDay), config.examStart.ToString(), Loc.Get("place." + config.placeId) });
                QuestEvents.Raise("final.missed");
                return;
            }
            Grade(null); // missed the retake too
        }

        /// <summary>Called by the exam desk with the exam's result (null = did not sit it).</summary>
        public void Grade(MiniGameResult result)
        {
            bool caught = result != null && result.tag == "caught";
            float exam = result != null && result.Completed && !caught && result.maxScore > 0 ? 100f * result.score / result.maxScore : 0f;
            float att = attended + skipped > 0 ? 100f * attended / (attended + skipped) : 100f;
            float study = 100f * Mathf.Clamp01((float)studied / Mathf.Max(1, config.studyTarget));
            float wSum = Mathf.Max(0.0001f, config.examWeight + config.attendanceWeight + config.studyWeight);
            int total = Mathf.RoundToInt((exam * config.examWeight + att * config.attendanceWeight + study * config.studyWeight) / wSum);
            int g = 4;
            for (int i = 0; i < config.gradeFloors.Length && i < 4; i++)
                if (total >= config.gradeFloors[i]) { g = i; break; }
            if (caught) g = 4;
            string letter = "ABCDF".Substring(g, 1);
            int credits = At(config.gradeCredits, g);
            int money = g == 0 ? config.scholarship : 0;
            session.ModifyStats(credits: credits, mood: At(config.gradeMood, g), money: money);

            string examText = result == null ? Loc.Get("final.report.absent")
                : caught ? Loc.Get("final.report.caught") : Mathf.RoundToInt(exam) + "";
            string extra = caught ? Loc.Get("final.report.note_caught")
                : money > 0 ? Loc.Get("final.report.note_scholarship", money)
                : g == 4 ? Loc.Get("final.report.note_fail") : Loc.Get("final.report.note_ok");
            phone.Post(PhoneThreads.Counselor, "phone.sender.counselor", "final.report",
                new object[] { semester, examText, attended + skipped > 0 ? Loc.Get("final.report.attendance", Mathf.RoundToInt(att), attended, attended + skipped) : Loc.Get("final.report.no_classes"), Loc.Get("final.report.study", studied, config.studyTarget), total, letter,
                    At(config.gradePoints, g).ToString("0.0"), credits, extra });
            session.Toast("final.toast", semester, letter, total);

            if (caught) QuestEvents.Raise("exam.cheat_caught");
            if (result != null) QuestEvents.Raise("exam.final");
            QuestEvents.Raise("exam.final." + letter.ToLowerInvariant());
            LastGrade = letter;
            LastTotal = total;
            history += letter;

            // Next semester starts the week after the (original) exam week.
            startWeek += config.semesterWeeks;
            semester++;
            attended = skipped = studied = 0;
            hasCheat = false;
            retakeDay = -1;
        }

        static T At<T>(T[] a, int i) => a != null && a.Length > 0 ? a[Mathf.Clamp(i, 0, a.Length - 1)] : default;

        void OnSaving(SaveData data)
        {
            data.flags.RemoveAll(f => f.StartsWith(Prefix));
            data.flags.Add($"{Prefix}sem={semester}");
            data.flags.Add($"{Prefix}start={startWeek}");
            data.flags.Add($"{Prefix}att={attended}");
            data.flags.Add($"{Prefix}skip={skipped}");
            data.flags.Add($"{Prefix}study={studied}");
            data.flags.Add($"{Prefix}retake={retakeDay}");
            data.flags.Add($"{Prefix}ann={announced}");
            data.flags.Add($"{Prefix}offer={cheatOffered}");
            data.flags.Add($"{Prefix}cheat={(hasCheat ? 1 : 0)}");
            data.flags.Add($"{Prefix}hist={history}");
        }

        void OnLoaded(SaveData data)
        {
            semester = 1; startWeek = 1; attended = skipped = studied = 0; retakeDay = announced = cheatOffered = -1; hasCheat = false; history = "";
            if (data.flags == null) return;
            foreach (var f in data.flags)
            {
                if (!f.StartsWith(Prefix)) continue;
                int eq = f.IndexOf('=');
                if (eq < 0) continue;
                string key = f.Substring(Prefix.Length, eq - Prefix.Length), val = f.Substring(eq + 1);
                if (key == "hist") { history = val; continue; }
                if (!int.TryParse(val, out int v)) continue;
                switch (key)
                {
                    case "sem": semester = v; break;
                    case "start": startWeek = v; break;
                    case "att": attended = v; break;
                    case "skip": skipped = v; break;
                    case "study": studied = v; break;
                    case "retake": retakeDay = v; break;
                    case "ann": announced = v; break;
                    case "offer": cheatOffered = v; break;
                    case "cheat": hasCheat = v != 0; break;
                }
            }
        }

#if UNITY_EDITOR
        public void Configure(GameSession owner, FinalExamConfig settings, PhoneService phoneService, SaveService saveService)
        { session = owner; config = settings; phone = phoneService; save = saveService; }
        /// <summary>Tests: the current semester's exam falls in the week <paramref name="weeksAhead"/> weeks from now.</summary>
        public void DebugScheduleFromNow(int weeksAhead)
        {
            startWeek = session.Clock.Now.Week + weeksAhead - config.semesterWeeks + 1;
            retakeDay = announced = cheatOffered = -1;
            attended = skipped = studied = 0;
        }
        public void DebugSetCheat(bool value) => hasCheat = value;
        public void DebugSetSemester(int value) => semester = value;
        public void SetGraduation(GraduationService g) => graduation = g;
        public int Attended => attended;
#endif
    }
}
