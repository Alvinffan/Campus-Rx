using CampusRx.Core;
using CampusRx.Phone;
using CampusRx.Quests;
using UnityEngine;

namespace CampusRx.Events
{
    /// <summary>
    /// 宿管查违章电器: every <see cref="DormInspectionConfig.periodDays"/> days the dorm auntie checks rooms from 20:00
    /// (dorm chat warning); the first time the player is free inside their dorm building before 22:30, one card (hide the
    /// mini hot pot / "it's for herbal medicine" / blame a roommate / pretend to sleep), instant random result. Flavour only.
    /// Days fixed by the day number; flag "inspect.last=". World events inspect.card / inspect.good.
    /// </summary>
    public sealed class DormInspection : MonoBehaviour
    {
        const string Flag = "inspect.last=";

        [SerializeField] GameSession session;
        [SerializeField] DormInspectionConfig config;
        [SerializeField] PhoneService phone;
        [SerializeField] HomeBreakView view;
        [SerializeField] SaveService save;
        [SerializeField] Color back = new Color(0.16f, 0.24f, 0.36f, 1f);
        [SerializeField] Color text = new Color(0.94f, 0.95f, 0.97f);

        int lastDay = -1, postedDay = -1;
        float nextCheck;
        CampusPlace dorm;

        public bool IsRunning { get; private set; }
        public bool DebugSuspended { get; set; }
        public HomeBreakView View => view;
        public bool LastGood { get; private set; }
        public string LastResultKey { get; private set; }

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

        public bool IsInspectionDay(int day) => config != null && day >= config.firstDay && (day + config.dayOffset) % config.periodDays == 0;

        /// <summary>The next inspection day on or after <paramref name="day"/> (tests).</summary>
        public int NextInspectionDay(int day) { while (!IsInspectionDay(day)) day++; return day; }

        void Update()
        {
            if (DebugSuspended || IsRunning || session == null || config == null || session.Clock == null || Time.unscaledTime < nextCheck) return;
            nextCheck = Time.unscaledTime + 0.5f;
            var now = session.Clock.Now;
            int m = now.MinuteOfDay;
            if (!IsInspectionDay(now.Day) || lastDay == now.Day || m < config.startMinute || m >= config.endMinute) return;
            if (postedDay != now.Day && phone != null)
            {
                postedDay = now.Day;
                phone.Post(PhoneThreads.Dorm, "phone.sender.roommate3", "inspect.chat");
            }
            if (dorm == null && session.Campus != null)
                foreach (var p in session.Campus.Places)
                    if (p != null && p.PlaceId == config.placeId) { dorm = p; break; }
            if (dorm == null || session.Player == null || !dorm.ContainsPoint(session.Player.position, 0.5f)) return;
            if (!session.InputLocked && (view == null || !view.IsShowing)) Begin();
        }

        static object[] Names() => new object[] { Loc.Get("phone.sender.roommate1"), Loc.Get("phone.sender.roommate3"), Loc.Get("phone.sender.roommate3") };

        /// <summary>Opens the card (tests call it directly).</summary>
        public void Begin()
        {
            if (view == null || IsRunning || config == null) return;
            IsRunning = true;
            lastDay = session.Clock.Now.Day;
            session.SetBusy(true);
            session.Clock.Paused = true;
            view.Open(back, text, "inspect.glyph", false);
            var labels = new string[config.options.Length];
            for (int i = 0; i < labels.Length; i++) labels[i] = Loc.Get("inspect." + config.options[i].id, Names());
            view.ShowCard(Loc.Get("inspect.header"), Loc.Get("inspect.title"), Loc.Get("inspect.text", Names()), labels, Pick);
        }

        void Pick(int k)
        {
            var o = config.options[Mathf.Clamp(k, 0, config.options.Length - 1)];
            LastGood = Random.value < o.goodChance;
            LastResultKey = $"inspect.{o.id}.{(LastGood ? "good" : "bad")}";
            view.ShowResult(Loc.Get(LastResultKey, Names()), () =>
            {
                view.Close();
                session.Clock.Paused = false;
                session.SetBusy(false);
                IsRunning = false;
                session.ModifyStats(mood: LastGood ? o.goodMood : o.badMood, energy: o.energy, money: LastGood ? 0 : o.badMoney, notify: false);
                QuestEvents.Raise("inspect.card");
                if (LastGood) QuestEvents.Raise("inspect.good");
            });
        }

        void OnSaving(SaveData data)
        {
            data.flags.RemoveAll(f => f.StartsWith(Flag));
            data.flags.Add(Flag + lastDay);
        }

        void OnLoaded(SaveData data)
        {
            lastDay = -1;
            foreach (var f in data.flags)
                if (f.StartsWith(Flag)) int.TryParse(f.Substring(Flag.Length), out lastDay);
            postedDay = lastDay;
        }

#if UNITY_EDITOR
        public void Configure(GameSession s, DormInspectionConfig c, PhoneService p, HomeBreakView v, SaveService sv)
        {
            session = s; config = c; phone = p; view = v; save = sv;
        }
        public void DebugReset() { lastDay = -1; postedDay = -1; IsRunning = false; }
#endif
    }
}
