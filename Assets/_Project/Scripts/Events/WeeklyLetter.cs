using System.Collections.Generic;
using CampusRx.Core;
using CampusRx.Phone;
using CampusRx.Quests;
using UnityEngine;

namespace CampusRx.Events
{
    /// <summary>
    /// 家里来信: once a week Mum writes in the family chat about your week — classes attended and skipped, canteen
    /// meals, favours done for others, credits gained — worried, proud or just chatty, and sends pocket money when
    /// you are short. Counts come from world events (<see cref="QuestEvents"/>); saved as SaveData.flags "letter.*".
    /// </summary>
    public sealed class WeeklyLetter : MonoBehaviour
    {
        const string Prefix = "letter.";
        static readonly string[] Counted = { "class.attend", "class.skip", "canteen.eat", "quest.completed" };

        [SerializeField] GameSession session;
        [SerializeField] WeeklyLetterConfig config;
        [SerializeField] PhoneService phone;
        [SerializeField] SaveService save;

        readonly Dictionary<string, int> counts = new Dictionary<string, int>();
        int week = -1;          // the week being counted
        int startCredits;       // credits when that week began

        public int Letters { get; private set; }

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

        void OnEvent(string eventId)
        {
            if (System.Array.IndexOf(Counted, eventId) < 0) return;
            counts.TryGetValue(eventId, out int n);
            counts[eventId] = n + 1;
        }

        int Count(string id) => counts.TryGetValue(id, out int n) ? n : 0;

        void Update()
        {
            if (session == null || session.Clock == null || config == null || phone == null || session.Stats == null) return;
            var now = session.Clock.Now;
            if (week < 0) { BeginWeek(now.Week); return; }
            bool due = now.Week > week
                || (now.Week == week && (now.Weekday > config.day || (now.Weekday == config.day && now.MinuteOfDay >= config.at.Minutes)));
            if (!due) return;
            Write();
            BeginWeek(now.Week == week ? week + 1 : now.Week);
        }

        void BeginWeek(int w)
        {
            week = w;
            counts.Clear();
            startCredits = session.Stats.credits;
        }

        void Write()
        {
            int attended = Count("class.attend"), skipped = Count("class.skip");
            int gained = session.Stats.credits - startCredits;
            string mood = skipped >= config.worriedSkips ? "letter.mum.worried"
                : gained >= config.proudCredits ? "letter.mum.proud" : "letter.mum.ok";
            var sb = new System.Text.StringBuilder();
            string credits = gained >= 0 ? "+" + gained : gained.ToString();
            sb.Append(attended + skipped == 0
                ? Loc.Get("letter.mum.week_quiet", Count("canteen.eat"), Count("quest.completed"), credits)
                : Loc.Get("letter.mum.week", attended, skipped, Count("canteen.eat"), Count("quest.completed"), credits));
            sb.Append('\n').Append(Loc.Get(mood));
            if (session.Stats.money < config.lowMoney)
            {
                sb.Append('\n').Append(Loc.Get("letter.mum.money", config.pocketMoney));
                session.ModifyStats(money: config.pocketMoney, mood: config.mood);
                QuestEvents.Raise("family.pocket_money");
            }
            else session.ModifyStats(mood: config.mood, notify: false);
            phone.Post(PhoneThreads.Family, config.senderKey, "letter.mum.text", new object[] { sb.ToString() });
            QuestEvents.Raise("family.letter");
            Letters++;
        }

        void OnSaving(SaveData data)
        {
            data.flags.RemoveAll(f => f.StartsWith(Prefix));
            data.flags.Add(Prefix + "week=" + week);
            data.flags.Add(Prefix + "credits=" + startCredits);
            foreach (var kv in counts) data.flags.Add(Prefix + "n." + kv.Key + "=" + kv.Value);
        }

        void OnLoaded(SaveData data)
        {
            week = -1;
            counts.Clear();
            if (data.flags == null) return;
            foreach (var f in data.flags)
            {
                if (!f.StartsWith(Prefix)) continue;
                int eq = f.LastIndexOf('=');
                if (eq < 0 || !int.TryParse(f.Substring(eq + 1), out int v)) continue;
                string key = f.Substring(Prefix.Length, eq - Prefix.Length);
                if (key == "week") week = v;
                else if (key == "credits") startCredits = v;
                else if (key.StartsWith("n.")) counts[key.Substring(2)] = v;
            }
        }

#if UNITY_EDITOR
        public void Configure(GameSession owner, WeeklyLetterConfig settings, PhoneService phoneService, SaveService saveService)
        { session = owner; config = settings; phone = phoneService; save = saveService; }
        public int CountedWeek => week;
#endif
    }
}
