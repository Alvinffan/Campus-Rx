using System;
using UnityEngine;

namespace CampusRx.NPC
{
    /// <summary>
    /// Picks a random line key per <see cref="NpcTalkContext"/>, never the same line twice in a row for a context
    /// (shared by all NPCs of a spawner). Plain object, built once at spawn; picking allocates nothing.
    /// </summary>
    public sealed class NpcLinePicker
    {
        readonly NpcTalkLineSet[] byContext;
        readonly int[] lastIndex;

        public NpcLinePicker(NpcTalkConfig config)
        {
            int count = Enum.GetValues(typeof(NpcTalkContext)).Length;
            byContext = new NpcTalkLineSet[count];
            lastIndex = new int[count];
            for (int i = 0; i < count; i++)
                lastIndex[i] = -1;
            if (config == null || config.lineSets == null)
                return;
            foreach (var set in config.lineSets)
            {
                int c = set != null ? (int)set.context : -1;
                if (c < 0 || c >= count || set.lineKeys == null || set.lineKeys.Length == 0)
                    continue;
                if (byContext[c] == null)
                    byContext[c] = set;
                else
                    Debug.LogWarning($"[Campus Rx] {config.name}: more than one line set for {set.context}; using the first.", config);
            }
        }

        public bool HasLines(NpcTalkContext context) => byContext[(int)context] != null;

        /// <summary>Chance (0-1) configured for a situational context; 0 if it has no lines.</summary>
        public float Chance(NpcTalkContext context)
        {
            var set = byContext[(int)context];
            return set != null ? set.chance : 0f;
        }

        /// <summary>A line key for <paramref name="context"/>, or null if it has no lines.</summary>
        public string Pick(NpcTalkContext context)
        {
            int c = (int)context;
            var set = byContext[c];
            if (set == null)
                return null;
            var keys = set.lineKeys;
            int index = UnityEngine.Random.Range(0, keys.Length);
            if (keys.Length > 1 && index == lastIndex[c])
                index = (index + 1 + UnityEngine.Random.Range(0, keys.Length - 1)) % keys.Length;
            lastIndex[c] = index;
            return keys[index];
        }
    }
}
