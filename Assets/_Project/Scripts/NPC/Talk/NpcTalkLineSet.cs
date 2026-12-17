using System;
using UnityEngine;

namespace CampusRx.NPC
{
    /// <summary>Localization keys an NPC may say in one <see cref="NpcTalkContext"/>.</summary>
    [Serializable]
    public sealed class NpcTalkLineSet
    {
        public NpcTalkContext context;
        [Tooltip("Situational contexts (tired, lazy, early / late, repeat, greeting): chance (0-1) to use this set when it applies. " +
                 "Activity contexts and LimitReached ignore it.")]
        [Range(0f, 1f)] public float chance = 1f;
        [Tooltip("Keys in Localization/npc.csv, e.g. npc.line.lake.01.")]
        public string[] lineKeys;

        public NpcTalkLineSet() { }

        public NpcTalkLineSet(NpcTalkContext context, float chance, params string[] lineKeys)
        {
            this.context = context;
            this.chance = chance;
            this.lineKeys = lineKeys;
        }
    }
}
