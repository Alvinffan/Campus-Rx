using CampusRx.Core;
using CampusRx.Phone;
using CampusRx.Quests;
using UnityEngine;

namespace CampusRx.Events
{
    /// <summary>
    /// 宿舍断网: every <see cref="DormOutageConfig.periodDays"/> days the dorm network drops at 21:00 (dorm chat message);
    /// the first time the player is free inside their dorm building before 23:30, one card (hotspot / cards / repair / sleep),
    /// instant random result. Flavour only. Which days is fixed by the day number (no save); flag "outage.last=" stops repeats.
    /// World events outage.card / outage.good.
    /// </summary>
    public sealed class DormOutage : MonoBehaviour
    {
        const string Flag = "outage.last=";

        [SerializeField] GameSession session;
        [SerializeField] DormOutageConfig config;
        [SerializeField] PhoneService phone;
        [SerializeField] HomeBreakView view;
        [SerializeField] SaveService save;
        [SerializeField] Color back = new Color(0.12f, 0.13f, 0.2f, 1f);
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

        public bool IsOutageDay(int day) => config != null && day >= config.firstDay && (day + config.dayOffset) % config.periodDays == 0;

        /// <summary>The next outage day on or after <paramref name="day"/> (tests).</summary>
        public int NextOutageDay(int day) { while (!IsOutageDay(day)) day++; return day; }

        void Update()
        {
            if (DebugSuspended || IsRunning || session == null || config == null || session.Clock == null || Time.unscaledTime < nextCheck) return;
            nextCheck = Time.unscaledTime + 0.5f;
            var now = session.Clock.Now;
            int m = now.MinuteOfDay;
            if (!IsOutageDay(now.Day) || lastDay == now.Day || m < config.startMinute || m >= config.endMinute) return;
            if (postedDay != now.Day && phone != null)
            {
                postedDay = now.Day;
                phone.Post(PhoneThreads.Dorm, "phone.sender.roommate2", "outage.chat");
            }
            if (dorm == null && session.Campus != null)
                foreach (var p in session.Campus.Places)
                    if (p != null && p.PlaceId == config.placeId) { dorm = p; break; }
            if (dorm == null || session.Player == null || !dorm.ContainsPoint(session.Player.position, 0.5f)) return;
            if (!session.InputLocked && (view == null || !view.IsShowing)) Begin();
        }

        static object[] Names() => new object[] { Loc.Get("phone.sender.roommate1"), Loc.Get("phone.sender.roommate2"), Loc.Get("phone.sender.roommate3") };

        /// <summary>Opens the card (tests call it directly).</summary>
        public void Begin()
        {
            if (view == null || IsRunning || config == null) return;
            IsRunning = true;
            lastDay = session.Clock.Now.Day;
            session.SetBusy(true);
            session.Clock.Paused = true;
            view.Open(back, text, "outage.glyph", false);
            var labels = new string[config.options.Length];
            for (int i = 0; i < labels.Length; i++) labels[i] = Loc.Get("outage." + config.options[i].id, Names());
            view.ShowCard(Loc.Get("outage.header"), Loc.Get("outage.title"), Loc.Get("outage.text", Names()), labels, Pick);
        }

        void Pick(int k)
        {
            var o = config.options[Mathf.Clamp(k, 0, config.options.Length - 1)];
            LastGood = Random.value < o.goodChance;
            LastResultKey = $"outage.{o.id}.{(LastGood ? "good" : "bad")}";
            view.ShowResult(Loc.Get(LastResultKey, Names()), () =>
            {
                view.Close();
                session.Clock.Paused = false;
                session.SetBusy(false);
                IsRunning = false;
                session.ModifyStats(mood: LastGood ? o.goodMood : o.badMood, energy: o.energy, money: LastGood ? 0 : o.badMoney, notify: false);
                QuestEvents.Raise("outage.card");
                if (LastGood) QuestEvents.Raise("outage.good");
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
        public void Configure(GameSession s, DormOutageConfig c, PhoneService p, HomeBreakView v, SaveService sv)
        {
            session = s; config = c; phone = p; view = v; save = sv;
        }
        public void DebugReset() { lastDay = -1; postedDay = -1; IsRunning = false; }
#endif
    }
}
