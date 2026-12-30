using CampusRx.Core;
using CampusRx.Phone;
using CampusRx.Quests;
using UnityEngine;

namespace CampusRx.Events
{
    /// <summary>
    /// 楼下表白: on some evenings (DormConfessionConfig) a heart of candles, a student with flowers and a crowd in
    /// pyjamas appear outside the player's dorm; a roommate shouts in the dorm chat; E at the crowd = 起哄, and the
    /// confession ends one of four ways. Props are built inactive by DormConfessionSetup. Flags "confess.*";
    /// world event confession.watch.
    /// </summary>
    public sealed class DormConfession : MonoBehaviour
    {
        const string Prefix = "confess.";

        [SerializeField] GameSession session;
        [SerializeField] DormConfessionConfig config;
        [SerializeField] PhoneService phone;
        [SerializeField] SaveService save;
        [SerializeField] GameObject props;

        int postedDay = -1, cheeredDay = -1;
        float nextCheck;

        public bool IsOn { get; private set; }
        public bool CheeredTonight => session != null && cheeredDay == session.Clock.Now.Day;
        public string LastOutcome { get; private set; }
        /// <summary>Tests: force tonight to be a confession night.</summary>
        public bool DebugForce { get; set; }
        public GameObject Props => props;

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

        public bool IsConfessionDay(int day) => DebugForce || (day >= config.firstDay && (day * 7 + 3) % config.period == 0);

        void Update()
        {
            if (session == null || session.Clock == null || config == null || Time.unscaledTime < nextCheck) return;
            nextCheck = Time.unscaledTime + 0.5f;
            Refresh();
        }

        public void Refresh()
        {
            var now = session.Clock.Now;
            bool on = IsConfessionDay(now.Day) && now.MinuteOfDay >= config.from.Minutes && now.MinuteOfDay < config.to.Minutes;
            IsOn = on;
            if (props != null && props.activeSelf != on) props.SetActive(on);
            if (on && postedDay != now.Day && phone != null)
            {
                postedDay = now.Day;
                phone.Post(PhoneThreads.Dorm, "phone.sender.roommate3", "confess.dorm");
            }
        }

        /// <summary>E at the crowd: 起哄, then see how it ends.</summary>
        public void Cheer()
        {
            if (!IsOn || CheeredTonight) return;
            cheeredDay = session.Clock.Now.Day;
            float total = config.yesWeight + config.noWeight + config.auntieWeight + config.forgotWeight;
            float r = Random.value * Mathf.Max(0.01f, total);
            string id = (r -= config.yesWeight) < 0f ? "yes" : (r -= config.noWeight) < 0f ? "no" : (r -= config.auntieWeight) < 0f ? "auntie" : "forgot";
            LastOutcome = id;
            session.ModifyStats(mood: config.cheerMood, notify: false);
            session.Toast("confess.outcome." + id);
            if (id == "yes" || id == "forgot") CampusRx.Audio.EventSfx.Play(CampusRx.Audio.EventSfx.Kind.Cheer, 0.6f);
            QuestEvents.Raise("confession.watch");
        }

        void OnSaving(SaveData data)
        {
            data.flags.RemoveAll(f => f.StartsWith(Prefix));
            data.flags.Add($"{Prefix}posted={postedDay}");
            data.flags.Add($"{Prefix}cheered={cheeredDay}");
        }

        void OnLoaded(SaveData data)
        {
            postedDay = cheeredDay = -1;
            foreach (var f in data.flags)
            {
                if (f.StartsWith(Prefix + "posted=")) int.TryParse(f.Substring(Prefix.Length + 7), out postedDay);
                else if (f.StartsWith(Prefix + "cheered=")) int.TryParse(f.Substring(Prefix.Length + 8), out cheeredDay);
            }
        }

        public void Configure(GameSession s, DormConfessionConfig c, PhoneService p, SaveService sv, GameObject propsRoot)
        { session = s; config = c; phone = p; save = sv; props = propsRoot; }
    }
}
