using System.Collections.Generic;
using CampusRx.Core;
using CampusRx.Phone;
using UnityEngine;

namespace CampusRx.Interactions
{
    /// <summary>
    /// 值日: every 2–3 days (DormChoresConfig) trash appears on the player's dorm-room floor and it is your turn to
    /// clean. Pick every piece up with E for 人情值 and mood. A roommate reminds you in the dorm chat ("该你打扫卫生了")
    /// and in person; if the trash is still there after the grace days, the roommates' impression drops
    /// (人情值 down) and they clean it themselves, grumbling. State is saved (SaveData v5 chores fields).
    /// </summary>
    public sealed class DormChores : MonoBehaviour
    {
        [SerializeField] GameSession session;
        [SerializeField] DormChoresConfig config;
        [SerializeField] SaveService save;
        [Tooltip("Dorm group chat; reminders are skipped without it.")]
        [SerializeField] PhoneService phone;
        [SerializeField] DormTrash[] trash = System.Array.Empty<DormTrash>();
        [Tooltip("Roommate name keys (phone senders) who remind you, in turn.")]
        [SerializeField] string[] roommateSenderKeys = { "phone.sender.roommate1", "phone.sender.roommate2", "phone.sender.roommate3" };

        /// <summary>The player's dorm chores (one per campus), for roommates' in-person nagging.</summary>
        public static DormChores Current { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Current = null;

        int nextRoundDay;
        int roundDay = -1;
        GameTime nextReminder;
        int reminderCount;
        int senderTurn;
        bool subscribed;

        public bool HasTrash
        {
            get
            {
                foreach (var t in trash)
                    if (t != null && t.gameObject.activeSelf)
                        return true;
                return false;
            }
        }

        public int TrashLeft
        {
            get
            {
                int n = 0;
                foreach (var t in trash)
                    if (t != null && t.gameObject.activeSelf)
                        n++;
                return n;
            }
        }

        public int NextRoundDay => nextRoundDay;
        public int RoundDay => roundDay;

        void Awake()
        {
            if (config != null)
                nextRoundDay = config.firstRoundDay;
            foreach (var t in trash)
                if (t != null)
                    t.gameObject.SetActive(false);
        }

        void OnEnable()
        {
            Current = this;
            if (session == null || session.Clock == null || config == null)
                return;
            session.Clock.DayChanged += OnDayChanged;
            session.Clock.MinuteChanged += OnMinute;
            session.Clock.Jumped += OnJumped;
            if (save != null)
            {
                save.Saving += OnSaving;
                save.Loaded += OnLoaded;
            }
            subscribed = true;
        }

        void OnDisable()
        {
            if (Current == this)
                Current = null;
            if (!subscribed)
                return;
            subscribed = false;
            if (session != null && session.Clock != null)
            {
                session.Clock.DayChanged -= OnDayChanged;
                session.Clock.MinuteChanged -= OnMinute;
                session.Clock.Jumped -= OnJumped;
            }
            if (save != null)
            {
                save.Saving -= OnSaving;
                save.Loaded -= OnLoaded;
            }
        }

        void Start()
        {
            if (session != null && session.Clock != null && config != null)
                OnDayChanged(session.Clock.Now.Day);
        }

        // ------------------------------------------------------------------ rounds

        void OnDayChanged(int day)
        {
            if (roundDay >= 0 && HasTrash && day > roundDay + config.graceDays)
                Skip(day);
            if (roundDay < 0 && day >= nextRoundDay)
                StartRound(day);
        }

        void StartRound(int day)
        {
            roundDay = day;
            var free = new List<DormTrash>();
            foreach (var t in trash)
                if (t != null)
                    free.Add(t);
            int count = Mathf.Min(free.Count, Random.Range(config.piecesPerRound.x, config.piecesPerRound.y + 1));
            for (int i = 0; i < count; i++)
            {
                int k = Random.Range(0, free.Count);
                free[k].gameObject.SetActive(true);
                free.RemoveAt(k);
            }
            reminderCount = 0;
            ScheduleReminder(session.Clock.Now);
        }

        void Skip(int day)
        {
            foreach (var t in trash)
                if (t != null)
                    t.gameObject.SetActive(false);
            roundDay = -1;
            session.ModifyStats(favor: config.skippedFavor, mood: config.skippedMood);
            session.Toast("chores.skipped", -config.skippedFavor);
            Post("chores.complain");
            ScheduleNext(day);
        }

        void ScheduleNext(int fromDay)
        {
            nextRoundDay = fromDay + Random.Range(config.daysBetweenRounds.x, config.daysBetweenRounds.y + 1);
        }

        public void PickUp(DormTrash piece, GameSession s)
        {
            if (piece == null || !piece.gameObject.activeSelf)
                return;
            piece.gameObject.SetActive(false);
            CampusRx.Quests.QuestEvents.Raise("dorm.trash");
            int left = TrashLeft;
            if (left > 0)
            {
                s.Toast("chores.picked", left);
                return;
            }
            s.ModifyStats(favor: config.cleanFavor, mood: config.cleanMood);
            s.Toast("chores.done", config.cleanFavor);
            Post("chores.thanks");
            int day = s.Clock.Now.Day;
            roundDay = -1;
            ScheduleNext(day);
        }

        // ------------------------------------------------------------------ reminders

        void OnMinute(GameTime now) => CheckReminder(now);
        void OnJumped(GameTime from, GameTime to) => CheckReminder(to);

        void ScheduleReminder(GameTime after)
        {
            var times = config.reminderMinutes;
            if (times == null || times.Length == 0)
            {
                nextReminder = GameTime.FromTotalMinutes(int.MaxValue / 2);
                return;
            }
            GameTime best = default;
            bool found = false;
            foreach (int m in times)
            {
                var t = after.Next(m);
                if (!found || t < best)
                {
                    best = t;
                    found = true;
                }
            }
            // The first reminder comes as soon as the round starts if the day's first slot is already past.
            nextReminder = reminderCount == 0 && after.MinuteOfDay >= times[0] ? after : best;
        }

        void CheckReminder(GameTime now)
        {
            if (roundDay < 0 || now < nextReminder)
                return;
            if (HasTrash && (reminderCount == 0 || Random.value < config.reminderChance))
            {
                Post(reminderCount == 0 ? "chores.reminder" : "chores.reminder_again");
                reminderCount++;
            }
            ScheduleReminder(now.AddMinutes(1));
        }

        void Post(string key)
        {
            if (phone == null || roommateSenderKeys == null || roommateSenderKeys.Length == 0)
                return;
            string sender = roommateSenderKeys[senderTurn++ % roommateSenderKeys.Length];
            phone.Post(PhoneThreads.Dorm, sender, key);
        }

        /// <summary>A roommate's in-person line about the chores (null when there is nothing to say).</summary>
        public string NagLineKey() => HasTrash && Random.value < config.nagChance ? "chores.nag" : null;

        // ------------------------------------------------------------------ save

        void OnSaving(SaveData data)
        {
            data.hasChores = true;
            data.choresNextRoundDay = nextRoundDay;
            data.choresRoundDay = roundDay;
            data.choresTrash.Clear();
            foreach (var t in trash)
                if (t != null && t.gameObject.activeSelf)
                    data.choresTrash.Add(t.Index);
        }

        void OnLoaded(SaveData data)
        {
            if (!data.hasChores)
                return;
            nextRoundDay = data.choresNextRoundDay;
            roundDay = data.choresRoundDay;
            foreach (var t in trash)
                if (t != null)
                    t.gameObject.SetActive(data.choresTrash != null && data.choresTrash.Contains(t.Index));
            reminderCount = 1; // don't repeat the "your turn" message after loading
            ScheduleReminder(session.Clock.Now);
        }

#if UNITY_EDITOR
        public void Configure(GameSession owner, DormChoresConfig settings, SaveService saveService, DormTrash[] pieces)
        {
            session = owner;
            config = settings;
            save = saveService;
            trash = pieces;
        }

        public void SetPhone(PhoneService service) => phone = service;

        /// <summary>Test hook: run the day-change check as if it were <paramref name="day"/>.</summary>
        public void DebugDayChanged(int day) => OnDayChanged(day);

        /// <summary>Test hook: start a round now.</summary>
        public void DebugStartRound()
        {
            roundDay = -1;
            StartRound(session.Clock.Now.Day);
        }
#endif
    }
}
