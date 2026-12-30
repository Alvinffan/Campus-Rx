using CampusRx.Core;
using CampusRx.Exams;
using CampusRx.Phone;
using CampusRx.Quests;
using UnityEngine;

namespace CampusRx.Events
{
    /// <summary>
    /// 校运会: once a year (autumn semesters), on <see cref="SportsMeetConfig.day"/> of week
    /// <see cref="SportsMeetConfig.weekOfSemester"/>, the sports ground hosts the campus sports meet. On the Monday the
    /// monitor asks who will run the 100 m (报名 / 去当啦啦队); on the day the ground is dressed (finish arch, runners,
    /// a crowd in the stand), registered students race at the start line (<see cref="SportsMeetSpot"/> → the
    /// <see cref="SprintRaceView"/> button-mash race) and anyone can cheer from the stand.
    /// Saved as SaveData.flags "sports.*"; world events sports.race / sports.medal / sports.gold / sports.watch.
    /// </summary>
    public sealed class SportsMeet : MonoBehaviour
    {
        const string Prefix = "sports.";

        [SerializeField] GameSession session;
        [SerializeField] SportsMeetConfig config;
        [SerializeField] PhoneService phone;
        [SerializeField] SaveService save;
        [SerializeField] FinalExamService semester;
        [Tooltip("Shown only while the meet is on.")]
        [SerializeField] GameObject props;

        int announced = -1, reminded = -1, registeredSem = -1, racedSem = -1, cheeredDay = -1, medals, golds;
        bool propsShown = true, repost;
        PhoneMessage question;

        public SportsMeetConfig Config => config;
        public int Medals => medals;
        public int LastRank { get; private set; }
        public float LastTime { get; private set; }

        int StartWeek => semester != null ? semester.SemesterStartWeek : 1;
        int Sem => semester != null ? semester.Semester : 1 + (session != null && session.Clock != null ? session.Clock.Now.Day / 28 : 0);

        /// <summary>This semester holds a meet (autumn semesters).</summary>
        public bool ThisSemester => config != null && Sem % 2 == config.semesterParity;
        public int MeetDay => (StartWeek + config.weekOfSemester - 2) * 7 + (int)config.day;
        public bool Registered => registeredSem == Sem;
        public bool RacedThisMeet => racedSem == Sem;
        public bool CheeredToday => session != null && session.Clock != null && cheeredDay == session.Clock.Now.Day;

        public bool IsOn
        {
            get
            {
                if (session == null || session.Clock == null || !ThisSemester) return false;
                var now = session.Clock.Now;
                return now.Day == MeetDay && now.MinuteOfDay >= config.start.Minutes && now.MinuteOfDay < config.end.Minutes;
            }
        }

        public bool RaceOpen
        {
            get
            {
                if (!IsOn) return false;
                int m = session.Clock.Now.MinuteOfDay;
                return m >= config.raceFrom.Minutes && m < config.raceUntil.Minutes;
            }
        }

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

        void Update()
        {
            if (config == null || session == null || session.Clock == null) return;
            bool on = IsOn;
            if (props != null && on != propsShown) { props.SetActive(on); propsShown = on; }
            if (phone == null || !ThisSemester) return;
            var now = session.Clock.Now;
            int monday = MeetDay - (int)config.day + (int)config.announceDay;
            if (announced != Sem && now >= new GameTime(monday, config.announceAt.Minutes) && now.Day < MeetDay)
            {
                announced = Sem;
                Ask();
            }
            else if (repost && announced == Sem && !Registered && now.Day < MeetDay) { repost = false; Ask(); }
            if (reminded != Sem && now.Day == MeetDay && now.MinuteOfDay >= config.reminderAt.Minutes && now.MinuteOfDay < config.end.Minutes)
            {
                reminded = Sem;
                phone.Post(PhoneThreads.Class, "phone.sender.monitor", Registered ? "sports.remind_runner" : "sports.remind",
                    new object[] { config.start.ToString(), config.raceFrom.ToString(), config.raceUntil.ToString() });
            }
        }

        void Ask()
        {
            if (question != null) phone.Expire(question);
            question = phone.Post(PhoneThreads.Class, "phone.sender.monitor", "sports.announce",
                new object[] { Loc.Get("weekday." + (int)config.day), config.start.ToString() },
                new[] { new PhoneReply("sports.reply_run", Register), new PhoneReply("sports.reply_cheer", Decline) });
        }

        /// <summary>Sign up for the 100 m (the phone reply; also the playtest hook).</summary>
        public void Register()
        {
            registeredSem = Sem;
            question = null;
            phone.Post(PhoneThreads.Class, "phone.sender.monitor", "sports.registered", new object[] { config.raceFrom.ToString(), config.raceUntil.ToString() });
        }

        void Decline()
        {
            question = null;
            phone.Post(PhoneThreads.Class, "phone.sender.monitor", "sports.declined");
        }

        /// <summary>The race is over: rank 1 = gold. Pays the prize, passes the time.</summary>
        public void FinishRace(int rank, float seconds)
        {
            racedSem = Sem;
            LastRank = rank; LastTime = seconds;
            if (rank <= 0)
            {
                // 抢跑犯规: disqualified, a little embarrassed, no prize.
                session.ModifyStats(mood: -2f, energy: -config.energyCost * 0.5f);
                QuestEvents.Raise("sports.race");
                phone.Post(PhoneThreads.Class, "phone.sender.monitor", "sports.result_dq");
                return;
            }
            int tier = Mathf.Clamp(rank - 1, 0, 3);
            int money = At(config.prizeMoney, tier);
            session.ModifyStats(money: money, mood: At(config.prizeMood, tier), energy: -config.energyCost);
            if (config.raceMinutes > 0)
            {
                bool prev = session.SuppressTimeDrain;
                session.SuppressTimeDrain = true;
                session.Clock.JumpTo(session.Clock.Now.AddMinutes(config.raceMinutes));
                session.SuppressTimeDrain = prev;
            }
            QuestEvents.Raise("sports.race");
            if (rank <= 3) { medals++; QuestEvents.Raise("sports.medal"); }
            if (rank == 1) { golds++; QuestEvents.Raise("sports.gold"); }
            phone.Post(PhoneThreads.Class, "phone.sender.monitor", rank <= 3 ? "sports.result_medal" : "sports.result",
                new object[] { rank, seconds.ToString("0.00"), Loc.Get("sports.medal." + Mathf.Clamp(rank, 1, 4)) });
        }

        /// <summary>看台加油 (the stand spot): once a day.</summary>
        public void Cheered() => cheeredDay = session.Clock.Now.Day;

        static T At<T>(T[] a, int i) => a != null && a.Length > 0 ? a[Mathf.Clamp(i, 0, a.Length - 1)] : default;

        void OnSaving(SaveData data)
        {
            data.flags.RemoveAll(f => f.StartsWith(Prefix));
            data.flags.Add($"{Prefix}state={announced}:{reminded}:{registeredSem}:{racedSem}:{medals}:{golds}");
        }

        void OnLoaded(SaveData data)
        {
            announced = reminded = registeredSem = racedSem = -1; medals = golds = 0; question = null;
            if (data.flags != null)
                foreach (var f in data.flags)
                {
                    if (!f.StartsWith(Prefix + "state=")) continue;
                    var p = f.Substring((Prefix + "state=").Length).Split(':');
                    if (p.Length != 6) continue;
                    int.TryParse(p[0], out announced); int.TryParse(p[1], out reminded); int.TryParse(p[2], out registeredSem);
                    int.TryParse(p[3], out racedSem); int.TryParse(p[4], out medals); int.TryParse(p[5], out golds);
                }
            repost = true; // the sign-up question lost its reply buttons
        }

#if UNITY_EDITOR
        public void Configure(GameSession s, SportsMeetConfig c, PhoneService p, SaveService sv, FinalExamService sem, GameObject meetProps)
        { session = s; config = c; phone = p; save = sv; semester = sem; props = meetProps; }
#endif
    }
}
