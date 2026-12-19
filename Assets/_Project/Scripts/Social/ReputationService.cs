using System.Collections.Generic;
using CampusRx.Core;
using CampusRx.Quests;
using UnityEngine;

namespace CampusRx.Social
{
    /// <summary>
    /// 校园人缘: your standing (0–100) with each campus circle in <see cref="ReputationConfig"/>, moved by world events
    /// (<see cref="QuestEvents"/>): studying pleases 学霸圈, performing pleases 文艺圈, cutting the canteen queue or
    /// coming back after curfew annoys 宿舍楼 and 老师们 … Crossing 友好 the first time brings a small gift and a
    /// perk other systems ask for (<see cref="IsFriendly"/>). Saved as SaveData.flags "rep.&lt;id&gt;=n".
    /// </summary>
    public sealed class ReputationService : MonoBehaviour
    {
        const string Prefix = "rep.";
        const string FriendPrefix = "repfriend.";

        [SerializeField] GameSession session;
        [SerializeField] ReputationConfig config;
        [SerializeField] SaveService save;

        readonly Dictionary<string, int> values = new Dictionary<string, int>();
        readonly HashSet<string> befriended = new HashSet<string>();
        readonly Dictionary<int, int> todayCounts = new Dictionary<int, int>(); // rule index → uses today
        int countsDay = -1;

        public ReputationConfig Config => config;
        public event System.Action Changed;

        public int Value(string groupId)
        {
            if (values.TryGetValue(groupId, out int v)) return v;
            var g = Group(groupId);
            return g != null ? g.start : 50;
        }

        public bool IsFriendly(string groupId) => config != null && Value(groupId) >= config.friendlyAt;
        public bool IsCold(string groupId) => config != null && Value(groupId) <= config.coldAt;

        RepGroup Group(string id)
        {
            if (config == null) return null;
            foreach (var g in config.groups) if (g != null && g.id == id) return g;
            return null;
        }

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
            if (config == null || string.IsNullOrEmpty(eventId) || eventId.StartsWith("rep.")) return;
            int day = session != null && session.Clock != null ? session.Clock.Now.Day : 0;
            if (day != countsDay) { todayCounts.Clear(); countsDay = day; }
            bool changed = false;
            for (int i = 0; i < config.rules.Length; i++)
            {
                var r = config.rules[i];
                if (r == null || r.eventId != eventId || r.delta == 0) continue;
                int used = todayCounts.TryGetValue(i, out int u) ? u : 0;
                if (r.maxPerDay > 0 && used >= r.maxPerDay) continue;
                todayCounts[i] = used + 1;
                changed |= Add(r.groupId, r.delta);
            }
            if (changed) Changed?.Invoke();
        }

        /// <summary>Change a circle's standing (also for scripts and tests). Returns true if it moved.</summary>
        public bool Add(string groupId, int delta)
        {
            var g = Group(groupId);
            if (g == null) return false;
            int before = Value(groupId);
            int after = Mathf.Clamp(before + delta, 0, 100);
            if (after == before) return false;
            values[groupId] = after;
            string name = Loc.Get(g.nameKey);
            if (before < config.friendlyAt && after >= config.friendlyAt)
            {
                session?.Toast("rep.toast.friendly", name);
                if (befriended.Add(groupId))
                {
                    session?.ModifyStats(money: config.friendlyGiftMoney, mood: config.friendlyGiftMood);
                    QuestEvents.Raise("rep.friendly");
                }
            }
            else if (before > config.coldAt && after <= config.coldAt)
                session?.Toast("rep.toast.cold", name);
            return true;
        }

        /// <summary>Phone text: one block per circle with a bar, the standing word, likes and perk.</summary>
        public string PhoneText()
        {
            if (config == null) return "";
            var sb = new System.Text.StringBuilder();
            foreach (var g in config.groups)
            {
                if (g == null) continue;
                int v = Value(g.id);
                int filled = Mathf.RoundToInt(v / 100f * config.barSegments);
                string bar = new string('■', filled) + new string('□', config.barSegments - filled);
                string word = Loc.Get(IsFriendly(g.id) ? "rep.level.friendly" : IsCold(g.id) ? "rep.level.cold" : "rep.level.neutral");
                sb.Append(Loc.Get("rep.phone.line", Loc.Get(g.nameKey), bar, v, word)).Append('\n');
                if (!string.IsNullOrEmpty(g.likesKey)) sb.Append("  ").Append(Loc.Get(g.likesKey)).Append('\n');
                if (!string.IsNullOrEmpty(g.perkKey))
                    sb.Append("  ").Append(Loc.Get(IsFriendly(g.id) ? "rep.phone.perk_on" : "rep.phone.perk_off", Loc.Get(g.perkKey))).Append('\n');
                sb.Append('\n');
            }
            return sb.ToString();
        }

        void OnSaving(SaveData data)
        {
            data.flags.RemoveAll(f => f.StartsWith(Prefix) || f.StartsWith(FriendPrefix));
            foreach (var kv in values) data.flags.Add(Prefix + kv.Key + "=" + kv.Value);
            foreach (var id in befriended) data.flags.Add(FriendPrefix + id);
        }

        void OnLoaded(SaveData data)
        {
            values.Clear();
            befriended.Clear();
            if (data.flags != null)
                foreach (var f in data.flags)
                {
                    if (f.StartsWith(FriendPrefix)) { befriended.Add(f.Substring(FriendPrefix.Length)); continue; }
                    if (!f.StartsWith(Prefix)) continue;
                    int eq = f.LastIndexOf('=');
                    if (eq > Prefix.Length && int.TryParse(f.Substring(eq + 1), out int n)) values[f.Substring(Prefix.Length, eq - Prefix.Length)] = n;
                }
            Changed?.Invoke();
        }

#if UNITY_EDITOR
        public void Configure(GameSession owner, ReputationConfig settings, SaveService saveService) { session = owner; config = settings; save = saveService; }
        public void DebugReset() { values.Clear(); befriended.Clear(); todayCounts.Clear(); }
#endif
    }
}
