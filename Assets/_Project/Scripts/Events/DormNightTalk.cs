using CampusRx.Core;
using CampusRx.Quests;
using UnityEngine;

namespace CampusRx.Events
{
    /// <summary>
    /// 卧谈会: when the player goes to bed for the night, sometimes the roommates start a late-night chat — one
    /// story card on HomeBreakView (ghost stories, breakfast debates, crushes, 甜豆花 vs 咸豆花…), then the bed's
    /// normal sleep runs. The Bed asks <see cref="TryStart"/>. Saved as flag "night.last="; world event night.talk.
    /// </summary>
    public sealed class DormNightTalk : MonoBehaviour
    {
        const string Flag = "night.last=";

        [SerializeField] GameSession session;
        [SerializeField] DormNightTalkConfig config;
        [SerializeField] HomeBreakView view;
        [SerializeField] SaveService save;
        [SerializeField] Color back = new Color(0.07f, 0.09f, 0.16f, 1f);
        [SerializeField] Color text = new Color(0.93f, 0.92f, 0.86f);

        int lastDay = -100, lastTopic = -1;
        HomeBreakCard card;
        System.Action then;

        public bool IsRunning { get; private set; }
        public HomeBreakView View => view;
        /// <summary>Tests: 1 = always, 0 = never, &lt; 0 = use the config.</summary>
        public float DebugChance { get; set; } = -1f;
        /// <summary>Tests (full playtest): never.</summary>
        public bool DebugSuspended { get; set; }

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

        /// <summary>Called by the bed before a night's sleep. True: the talk started and <paramref name="sleep"/> runs after it.</summary>
        public bool TryStart(System.Action sleep)
        {
            if (DebugSuspended || IsRunning || session == null || config == null || view == null || config.topics == null || config.topics.Length == 0) return false;
            int day = session.Clock.Now.Day;
            if (day < config.firstDay || day - lastDay < config.minGapDays) return false;
            float chance = DebugChance >= 0f ? DebugChance : config.chance;
            if (Random.value >= chance) return false;
            int i = Random.Range(0, config.topics.Length);
            if (i == lastTopic && config.topics.Length > 1) i = (i + 1) % config.topics.Length;
            lastTopic = i;
            lastDay = day;
            card = config.topics[i];
            then = sleep;
            IsRunning = true;
            session.SetBusy(true);
            session.Clock.Paused = true;
            view.Open(back, text, "night.glyph", false);
            var labels = new string[card.options.Length];
            for (int k = 0; k < labels.Length; k++) labels[k] = Loc.Get($"night.{card.id}.{card.options[k].id}");
            string r1 = Loc.Get("phone.sender.roommate1"), r2 = Loc.Get("phone.sender.roommate2"), r3 = Loc.Get("phone.sender.roommate3");
            view.ShowCard(Loc.Get("night.header"), Loc.Get($"night.{card.id}.title"), Loc.Get($"night.{card.id}.text", r1, r2, r3), labels, Pick);
            return true;
        }

        void Pick(int k)
        {
            var o = card.options[Mathf.Clamp(k, 0, card.options.Length - 1)];
            string r1 = Loc.Get("phone.sender.roommate1"), r2 = Loc.Get("phone.sender.roommate2"), r3 = Loc.Get("phone.sender.roommate3");
            view.ShowResult(Loc.Get($"night.{card.id}.{o.id}.result", r1, r2, r3), () =>
            {
                view.Close();
                session.Clock.Paused = false;
                session.SetBusy(false);
                IsRunning = false;
                if (o.mood != 0f || o.energy != 0f) session.ModifyStats(mood: o.mood, energy: o.energy, notify: false);
                QuestEvents.Raise("night.talk");
                var next = then;
                then = null;
                next?.Invoke();
            });
        }

        void OnSaving(SaveData data)
        {
            data.flags.RemoveAll(f => f.StartsWith(Flag));
            data.flags.Add(Flag + lastDay);
        }

        void OnLoaded(SaveData data)
        {
            lastDay = -100;
            foreach (var f in data.flags)
                if (f.StartsWith(Flag)) int.TryParse(f.Substring(Flag.Length), out lastDay);
        }

        public void Configure(GameSession s, DormNightTalkConfig c, HomeBreakView v, SaveService sv) { session = s; config = c; view = v; save = sv; }
    }
}
