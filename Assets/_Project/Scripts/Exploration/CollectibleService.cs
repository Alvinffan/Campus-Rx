using System;
using System.Collections.Generic;
using CampusRx.Core;
using CampusRx.Quests;
using UnityEngine;

namespace CampusRx.Exploration
{
    /// <summary>
    /// Which collectibles the player has found (SaveData.flags "collect.&lt;set&gt;.&lt;id&gt;"). Each find: toast, mood,
    /// world event "collect.&lt;set&gt;" (quest Collect steps, achievements); a full set: reward + "collect.&lt;set&gt;.complete".
    /// </summary>
    public sealed class CollectibleService : MonoBehaviour
    {
        const string FlagPrefix = "collect.";

        [SerializeField] GameSession session;
        [SerializeField] SaveService save;
        [SerializeField] CollectibleConfig config;

        readonly HashSet<string> found = new HashSet<string>();

        public CollectibleConfig Config => config;
        public event Action Changed;

        void OnEnable()
        {
            if (save == null) return;
            save.Saving += OnSaving;
            save.Loaded += OnLoaded;
            save.Deleted += OnDeleted;
        }

        void OnDisable()
        {
            if (save == null) return;
            save.Saving -= OnSaving;
            save.Loaded -= OnLoaded;
            save.Deleted -= OnDeleted;
        }

        static string Key(string set, string id) => set + "." + id;

        public bool Has(string set, string id) => found.Contains(Key(set, id));

        public int Count(string set)
        {
            var s = config != null ? config.Find(set) : null;
            if (s == null) return 0;
            int n = 0;
            foreach (var e in s.entries) if (e != null && found.Contains(Key(set, e.id))) n++;
            return n;
        }

        public int Total(string set)
        {
            var s = config != null ? config.Find(set) : null;
            return s != null ? s.entries.Length : 0;
        }

        /// <summary>Mark found (pickups and discovery spots call this). False if already found or unknown.</summary>
        public bool Collect(string set, string id)
        {
            var s = config != null ? config.Find(set) : null;
            if (s == null || session == null || !found.Add(Key(set, id))) return false;
            int n = Count(set), total = s.entries.Length;
            session.ModifyStats(mood: s.moodPerFind);
            string name = Loc.Get($"collect.{set}.{id}");
            session.Toast("collect.found." + set, name, n, total);
            string fact = $"collect.{set}.{id}.fact";
            if (Loc.Has(fact)) session.Toast(fact);
            QuestEvents.Raise("collect." + set);
            if (n >= total)
            {
                session.ModifyStats(money: s.moneyOnComplete, mood: s.moodOnComplete);
                session.Toast("collect.complete." + set, s.moneyOnComplete);
                QuestEvents.Raise("collect." + set + ".complete");
            }
            Changed?.Invoke();
            return true;
        }

        void OnSaving(SaveData data)
        {
            data.flags.RemoveAll(f => f.StartsWith(FlagPrefix, StringComparison.Ordinal));
            foreach (var k in found) data.flags.Add(FlagPrefix + k);
        }

        void OnLoaded(SaveData data)
        {
            found.Clear();
            if (data.flags != null)
                foreach (var f in data.flags)
                    if (f.StartsWith(FlagPrefix, StringComparison.Ordinal)) found.Add(f.Substring(FlagPrefix.Length));
            Changed?.Invoke();
        }

        void OnDeleted()
        {
            found.Clear();
            Changed?.Invoke();
        }

#if UNITY_EDITOR
        public void Configure(GameSession owner, SaveService saveService, CollectibleConfig settings)
        {
            session = owner; save = saveService; config = settings;
        }

        /// <summary>Playtest: forget everything found.</summary>
        public void DebugReset() { found.Clear(); Changed?.Invoke(); }
#endif
    }
}
