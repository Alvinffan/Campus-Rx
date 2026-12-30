using CampusRx.Core;
using CampusRx.MiniGames;
using CampusRx.Phone;
using CampusRx.Quests;
using UnityEngine;

namespace CampusRx.Exams
{
    /// <summary>
    /// 毕业 (DESIGN.md 毕业论文 / 毕业季). In the thesis semester (<see cref="GraduationConfig.semestersToGraduate"/>) the
    /// supervisor (本草馆 陈馆长) sends a randomly assembled thesis topic — keep it or draw another; library study and lab
    /// classes write it; on the semester's exam day the lectern holds the defence instead of the final
    /// (<see cref="FinalExamDesk"/>). Defence + writing make the thesis grade; a pass brings the ceremony
    /// (<see cref="GraduationView"/>: four years in review), then the game carries on in free mode. Missing or failing
    /// the defence moves it a week. Saved as flags "grad.*".
    /// </summary>
    public sealed class GraduationService : MonoBehaviour
    {
        const string Prefix = "grad.";

        [SerializeField] GameSession session;
        [SerializeField] GraduationConfig config;
        [SerializeField] PhoneService phone;
        [SerializeField] SaveService save;
        [SerializeField] FinalExamService exam;
        [SerializeField] GraduationView view;
        [SerializeField] CampusRx.Achievements.AchievementService achievements;
        [SerializeField] CampusRx.Social.ReputationService reputation;
        [Tooltip("大三大四: 毕业去向 line on the roll.")]
        [SerializeField] CareerPath career;
        [SerializeField] CetExam cet;

        ThesisTopic topic;
        int rerollsLeft, written, offeredSemester = -1, defenceDay = -1, ceremonyDay = -1;
        bool accepted, graduated, ceremonyRunning;
        string thesisGrade = "";

        public GraduationConfig Config => config;
        public bool Graduated => graduated;
        public bool IsThesisSemester => !graduated && exam != null && config != null && exam.Semester >= config.semestersToGraduate;
        public bool TopicAccepted => accepted;
        public int Written => written;
        public string ThesisGrade => thesisGrade;
        public int DefenceDay => defenceDay >= 0 ? defenceDay : exam != null ? exam.ExamDayIndex : -1;
        public int CeremonyDay => ceremonyDay;
        public string SubjectKey => topic != null ? topic.SubjectKey : "";
        public string TopicText => topic != null ? topic.Title : "";
        public ThesisTopic Topic => topic;

        public bool IsDefenceOpen
        {
            get
            {
                if (!IsThesisSemester || session == null || session.Clock == null || ceremonyDay >= 0) return false;
                var now = session.Clock.Now;
                var ec = exam.Config;
                return now.Day == DefenceDay && now.MinuteOfDay >= ec.examStart.Minutes - ec.openEarlyMinutes && now.MinuteOfDay <= ec.examStart.Minutes + ec.lateMinutes;
            }
        }

        public GameTime DefenceEnd => new GameTime(DefenceDay, exam.Config.examStart.Minutes + exam.Config.durationMinutes);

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
            if (!IsThesisSemester || !accepted || written >= config.writingTarget) return;
            if (id == "library.study" || id == "class.course.pharmaceutics_lab" || id == "class.course.pharmacology_lab")
            {
                written++;
                session?.Toast("thesis.progress", written, config.writingTarget);
            }
        }

        void Update()
        {
            if (session == null || session.Clock == null || config == null || exam == null || phone == null || graduated) return;
            var now = session.Clock.Now;
            if (ceremonyDay >= 0)
            {
                if (!ceremonyRunning && !session.IsBusy && now >= new GameTime(ceremonyDay, config.ceremonyAt.Minutes)) Ceremony();
                return;
            }
            if (!IsThesisSemester) return;

            int semStartDay = (exam.SemesterStartWeek - 1) * 7;
            if (offeredSemester != exam.Semester && now >= new GameTime(semStartDay + (int)config.topicDay, config.topicAt.Minutes))
            {
                offeredSemester = exam.Semester;
                if (topic == null) Draw();
                rerollsLeft = config.rerolls;
                OfferTopic("thesis.offer");
            }

            var ec = exam.Config;
            if (now.Day > DefenceDay || (now.Day == DefenceDay && now.MinuteOfDay > ec.examStart.Minutes + ec.lateMinutes))
            {
                defenceDay = DefenceDay + config.retryAfterDays;
                phone.Post(PhoneThreads.Curator, "phone.sender.curator", "thesis.missed", new object[] { Loc.Get("weekday." + (int)ec.examDay), ec.examStart.ToString() });
            }
        }

        void Draw()
        {
            var r = new System.Random(Random.Range(int.MinValue, int.MaxValue));
            topic = ThesisTopic.Draw(r, topic != null ? topic.subject : -1); // a reroll always changes the subject
        }

        void OfferTopic(string key)
        {
            var replies = rerollsLeft > 0
                ? new[] { new PhoneReply("thesis.keep", Accept), new PhoneReply("thesis.reroll", Reroll) }
                : new[] { new PhoneReply("thesis.keep", Accept) };
            phone.Post(PhoneThreads.Curator, "phone.sender.curator", key, new object[] { TopicText, rerollsLeft }, replies);
        }

        void Accept()
        {
            accepted = true;
            phone.Post(PhoneThreads.Curator, "phone.sender.curator", "thesis.accepted", new object[] { TopicText, config.writingTarget });
            QuestEvents.Raise("thesis.topic");
        }

        void Reroll()
        {
            if (rerollsLeft <= 0) { Accept(); return; }
            rerollsLeft--;
            Draw();
            OfferTopic("thesis.reroll_offer");
        }

        /// <summary>The defence game's result (null = could not run).</summary>
        public void GradeDefence(MiniGameResult result)
        {
            if (!accepted) accepted = true; // walked in without answering: the last topic stands
            float def = result != null && result.Completed && result.maxScore > 0 ? 100f * result.score / result.maxScore : 0f;
            float wr = 100f * Mathf.Clamp01((float)written / config.writingTarget);
            int total = Mathf.RoundToInt(def * config.defenceWeight + wr * (1f - config.defenceWeight));
            int g = 4;
            for (int i = 0; i < config.gradeFloors.Length && i < 4; i++)
                if (total >= config.gradeFloors[i]) { g = i; break; }
            thesisGrade = "thesis.grade." + g;
            if (g < 4)
            {
                ceremonyDay = session.Clock.Now.Day + config.ceremonyAfterDays;
                phone.Post(PhoneThreads.Curator, "phone.sender.curator", "thesis.passed",
                    new object[] { total, Loc.Get(thesisGrade), Loc.Get("weekday." + ((ceremonyDay) % 7)), config.ceremonyAt.ToString() });
                QuestEvents.Raise("thesis.passed");
            }
            else
            {
                defenceDay = DefenceDay + config.retryAfterDays;
                phone.Post(PhoneThreads.Curator, "phone.sender.curator", "thesis.failed", new object[] { total, config.writingTarget });
                QuestEvents.Raise("thesis.failed");
            }
            session.Toast("thesis.toast", Loc.Get(thesisGrade), total);
        }

        void Ceremony()
        {
            ceremonyRunning = true;
            session.SetBusy(true);
            var sb = new System.Text.StringBuilder();
            sb.Append(Loc.Get("grad.roll.title")).Append("\n\n\n");
            sb.Append(Loc.Get("grad.roll.thesis", TopicText, Loc.Get(thesisGrade))).Append("\n\n");
            if (topic != null)
                sb.Append(Loc.Get("grad.roll.thesis_more", topic.Keywords, topic.Conclusion)).Append("\n\n");
            sb.Append(Loc.Get("grad.roll.semesters", exam.Semester - 1, string.Join(" ", exam.History.ToCharArray()))).Append("\n\n");
            sb.Append(Loc.Get("grad.roll.stats", session.Stats.credits, session.Stats.money)).Append("\n\n");
            if (career != null && !string.IsNullOrEmpty(career.Destination))
                sb.Append(Loc.Get("grad.roll.career", Loc.Get(career.Destination))).Append("\n\n");
            if (cet != null) sb.Append(Loc.Get("grad.roll.cet", Loc.Get(cet.Passed >= 6 ? "grad.cet.6" : cet.Passed >= 4 ? "grad.cet.4" : "grad.cet.none"))).Append("\n\n");
            if (achievements != null) sb.Append(Loc.Get("grad.roll.achievements", achievements.UnlockedCount)).Append("\n\n");
            if (reputation != null && reputation.Config != null)
            {
                var friends = new System.Collections.Generic.List<string>();
                foreach (var gr in reputation.Config.groups)
                    if (gr != null && reputation.IsFriendly(gr.id)) friends.Add(Loc.Get(gr.nameKey));
                sb.Append(friends.Count > 0 ? Loc.Get("grad.roll.friends", string.Join("、", friends)) : Loc.Get("grad.roll.friends_none")).Append("\n\n");
            }
            sb.Append("\n").Append(Loc.Get("grad.roll.thanks")).Append("\n\n\n").Append(Loc.Get("grad.roll.free"));
            if (view != null) view.Show(sb.ToString(), Graduate);
            else Graduate();
        }

        void Graduate()
        {
            ceremonyRunning = false;
            graduated = true;
            ceremonyDay = -1;
            session.SetBusy(false);
            session.ModifyStats(mood: config.ceremonyMood);
            phone.Post(PhoneThreads.Family, "phone.sender.mum", "grad.mum");
            QuestEvents.Raise("graduated");
            CampusRx.Audio.EventSfx.Play(CampusRx.Audio.EventSfx.Kind.Applause, 0.7f);
        }

        void OnSaving(SaveData data)
        {
            data.flags.RemoveAll(f => f.StartsWith(Prefix));
            if (topic != null) data.flags.Add($"{Prefix}topic={topic.Serialize()}");
            data.flags.Add($"{Prefix}rerolls={rerollsLeft}");
            data.flags.Add($"{Prefix}written={written}");
            data.flags.Add($"{Prefix}offered={offeredSemester}");
            data.flags.Add($"{Prefix}defence={defenceDay}");
            data.flags.Add($"{Prefix}ceremony={ceremonyDay}");
            data.flags.Add($"{Prefix}accepted={(accepted ? 1 : 0)}");
            data.flags.Add($"{Prefix}done={(graduated ? 1 : 0)}");
            data.flags.Add($"{Prefix}grade={thesisGrade}");
        }

        void OnLoaded(SaveData data)
        {
            topic = null; rerollsLeft = written = 0; offeredSemester = defenceDay = ceremonyDay = -1;
            accepted = graduated = ceremonyRunning = false; thesisGrade = "";
            if (data.flags == null) return;
            foreach (var f in data.flags)
            {
                if (!f.StartsWith(Prefix)) continue;
                int eq = f.IndexOf('=');
                if (eq < 0) continue;
                string key = f.Substring(Prefix.Length, eq - Prefix.Length), val = f.Substring(eq + 1);
                if (key == "grade") { thesisGrade = val; continue; }
                if (key == "topic")
                {
                    topic = ThesisTopic.Parse(val);
                    continue;
                }
                if (!int.TryParse(val, out int v)) continue;
                switch (key)
                {
                    case "rerolls": rerollsLeft = v; break;
                    case "written": written = v; break;
                    case "offered": offeredSemester = v; break;
                    case "defence": defenceDay = v; break;
                    case "ceremony": ceremonyDay = v; break;
                    case "accepted": accepted = v != 0; break;
                    case "done": graduated = v != 0; break;
                }
            }
        }

#if UNITY_EDITOR
        public void SetCareer(CareerPath c) => career = c;
        public void SetCet(CetExam c) => cet = c;

        public void Configure(GameSession owner, GraduationConfig settings, PhoneService phoneService, SaveService saveService, FinalExamService examService,
            GraduationView ceremony, CampusRx.Achievements.AchievementService badges, CampusRx.Social.ReputationService rep)
        { session = owner; config = settings; phone = phoneService; save = saveService; exam = examService; view = ceremony; achievements = badges; reputation = rep; }
        public void DebugReset()
        {
            topic = null; rerollsLeft = written = 0; offeredSemester = defenceDay = ceremonyDay = -1;
            accepted = graduated = ceremonyRunning = false; thesisGrade = "";
        }
        public void DebugSetWritten(int n) => written = n;
        public bool CeremonyRunning => ceremonyRunning;
#endif
    }
}
