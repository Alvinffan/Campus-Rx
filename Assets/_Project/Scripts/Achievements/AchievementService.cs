using System.Collections.Generic;
using CampusRx.Core;
using CampusRx.Quests;
using UnityEngine;

namespace CampusRx.Achievements
{
    /// <summary>
    /// Counts world events (<see cref="QuestEvents"/>) towards the achievements in <see cref="AchievementConfig"/>;
    /// unlocking one shows a toast and pays its small reward. Counts are saved as SaveData.flags "ach.&lt;event&gt;=n".
    /// </summary>
    public sealed class AchievementService : MonoBehaviour
    {
        const string Prefix = "ach.";

        [SerializeField] GameSession session;
        [SerializeField] AchievementConfig config;
        [SerializeField] SaveService save;

        readonly Dictionary<string, int> counts = new Dictionary<string, int>();
        readonly HashSet<string> unlocked = new HashSet<string>();

        public AchievementConfig Config => config;
        public int UnlockedCount => unlocked.Count;
        public event System.Action Changed;

        public bool IsUnlocked(string id) => unlocked.Contains(id);
        public int Progress(Achievement a) => a == null || a.eventId == null ? 0 : Mathf.Min(a.count, counts.TryGetValue(a.eventId, out var n) ? n : 0);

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
            if (config == null || string.IsNullOrEmpty(eventId)) return;
            bool tracked = false;
            foreach (var a in config.achievements) if (a != null && a.eventId == eventId) { tracked = true; break; }
            if (!tracked) return;
            counts[eventId] = (counts.TryGetValue(eventId, out var n) ? n : 0) + 1;
            foreach (var a in config.achievements)
            {
                if (a == null || a.eventId != eventId || unlocked.Contains(a.id) || counts[eventId] < a.count) continue;
                unlocked.Add(a.id);
                if (session != null)
                {
                    if (a.rewardMoney != 0 || a.rewardMood != 0f) session.ModifyStats(money: a.rewardMoney, mood: a.rewardMood);
                    session.Toast("achievement.unlocked", Loc.Get(a.titleKey));
                }
            }
            Changed?.Invoke();
        }

        void OnSaving(SaveData data)
        {
            data.flags.RemoveAll(f => f.StartsWith(Prefix));
            foreach (var kv in counts) data.flags.Add(Prefix + kv.Key + "=" + kv.Value);
        }

        void OnLoaded(SaveData data)
        {
            counts.Clear();
            unlocked.Clear();
            if (data.flags != null)
                foreach (var f in data.flags)
                {
                    if (!f.StartsWith(Prefix)) continue;
                    int eq = f.LastIndexOf('=');
                    if (eq > Prefix.Length && int.TryParse(f.Substring(eq + 1), out int n)) counts[f.Substring(Prefix.Length, eq - Prefix.Length)] = n;
                }
            if (config != null)
                foreach (var a in config.achievements)
                    if (a != null && a.eventId != null && counts.TryGetValue(a.eventId, out var c) && c >= a.count) unlocked.Add(a.id);
            Changed?.Invoke();
        }

#if UNITY_EDITOR
        public void Configure(GameSession owner, AchievementConfig settings, SaveService saveService) { session = owner; config = settings; save = saveService; }
        public void DebugReset() { counts.Clear(); unlocked.Clear(); }
#endif
    }
}
