using CampusRx.Core;
using CampusRx.Phone;
using CampusRx.Quests;
using UnityEngine;

namespace CampusRx.Events
{
    /// <summary>
    /// 食堂新菜试吃: every <see cref="CanteenTastingConfig.periodDays"/> days the class chat hears a rumour at 10:30 that
    /// 二食堂 has a new dish; walking in between 11:00 and 13:30 opens one card (take a bite / just photograph it / let a
    /// roommate go first), instant random result. Flavour only. Days fixed by day number; flag "tasting.last=".
    /// World events tasting.card / tasting.good.
    /// </summary>
    public sealed class CanteenTasting : MonoBehaviour
    {
        const string Flag = "tasting.last=";

        [SerializeField] GameSession session;
        [SerializeField] CanteenTastingConfig config;
        [SerializeField] PhoneService phone;
        [SerializeField] HomeBreakView view;
        [SerializeField] SaveService save;
        [SerializeField] Color back = new Color(0.42f, 0.2f, 0.1f, 1f);
        [SerializeField] Color text = new Color(0.98f, 0.95f, 0.88f);

        int lastDay = -1, rumourDay = -1, dish;
        float nextCheck;
        CampusPlace canteen;

        public bool IsRunning { get; private set; }
        public bool DebugSuspended { get; set; }
        public HomeBreakView View => view;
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

        public bool IsTastingDay(int day) => config != null && day >= config.firstDay && (day + config.dayOffset) % config.periodDays == 0;
        public int NextTastingDay(int day) { while (!IsTastingDay(day)) day++; return day; }
        int DishFor(int day) => config.dishes > 0 ? (day * 7 + 3) % config.dishes : 0;

        void Update()
        {
            if (DebugSuspended || IsRunning || session == null || config == null || session.Clock == null || Time.unscaledTime < nextCheck) return;
            nextCheck = Time.unscaledTime + 0.5f;
            var now = session.Clock.Now;
            int m = now.MinuteOfDay;
            if (!IsTastingDay(now.Day) || lastDay == now.Day) return;
            if (rumourDay != now.Day && m >= config.rumourMinute && m < config.endMinute && phone != null)
            {
                rumourDay = now.Day;
                phone.Post(PhoneThreads.Class, "phone.sender.monitor", "tasting.rumour", new object[] { Loc.Get("tasting.dish." + DishFor(now.Day)) });
            }
            if (m < config.startMinute || m >= config.endMinute) return;
            if (canteen == null && session.Campus != null)
                foreach (var p in session.Campus.Places)
                    if (p != null && p.PlaceId == config.placeId) { canteen = p; break; }
            if (canteen == null || session.Player == null || !canteen.ContainsPoint(session.Player.position, 0.5f)) return;
            if (!session.InputLocked && (view == null || !view.IsShowing)) Begin();
        }

        object[] Args() => new object[] { Loc.Get("phone.sender.roommate1"), Loc.Get("phone.sender.roommate2"), Loc.Get("phone.sender.roommate3"), Loc.Get("tasting.dish." + dish) };

        /// <summary>Opens the card (tests call it directly).</summary>
        public void Begin()
        {
            if (view == null || IsRunning || config == null) return;
            IsRunning = true;
            lastDay = session.Clock.Now.Day;
            dish = DishFor(lastDay);
            session.SetBusy(true);
            session.Clock.Paused = true;
            view.Open(back, text, "tasting.glyph", false);
            var labels = new string[config.options.Length];
            for (int i = 0; i < labels.Length; i++) labels[i] = Loc.Get("tasting." + config.options[i].id, Args());
            view.ShowCard(Loc.Get("tasting.header"), Loc.Get("tasting.title", Args()), Loc.Get("tasting.text", Args()), labels, Pick);
        }

        void Pick(int k)
        {
            var o = config.options[Mathf.Clamp(k, 0, config.options.Length - 1)];
            bool good = Random.value < o.goodChance;
            LastResultKey = $"tasting.{o.id}.{(good ? "good" : "bad")}";
            view.ShowResult(Loc.Get(LastResultKey, Args()), () =>
            {
                view.Close();
                session.Clock.Paused = false;
                session.SetBusy(false);
                IsRunning = false;
                session.ModifyStats(mood: good ? o.goodMood : o.badMood, energy: good ? o.goodEnergy : 0f, notify: false);
                QuestEvents.Raise("tasting.card");
                if (good) QuestEvents.Raise("tasting.good");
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
            rumourDay = lastDay;
        }

#if UNITY_EDITOR
        public void Configure(GameSession s, CanteenTastingConfig c, PhoneService p, HomeBreakView v, SaveService sv)
        {
            session = s; config = c; phone = p; view = v; save = sv;
        }
        public void DebugReset() { lastDay = -1; rumourDay = -1; IsRunning = false; }
#endif
    }
}
