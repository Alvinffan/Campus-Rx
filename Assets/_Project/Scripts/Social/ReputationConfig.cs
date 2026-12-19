using System;
using UnityEngine;

namespace CampusRx.Social
{
    /// <summary>A campus circle the player has a standing with (学霸圈, 体育圈, 文艺圈, 宿舍楼, 老师们).</summary>
    [Serializable]
    public sealed class RepGroup
    {
        public string id;
        public string nameKey;
        [Tooltip("What the circle likes, shown in the phone.")]
        public string likesKey;
        [Tooltip("What being 友好 with them gives you, shown in the phone (empty = nothing special).")]
        public string perkKey;
        [Range(0, 100)] public int start = 50;
    }

    /// <summary>World event (QuestEvents id) → reputation change for one circle.</summary>
    [Serializable]
    public sealed class RepRule
    {
        public string eventId;
        public string groupId;
        public int delta = 1;
        [Tooltip("At most this many times per game day (0 = no limit).")]
        [Min(0)] public int maxPerDay;
    }

    /// <summary>Campus circles and what moves your standing with them (<see cref="ReputationService"/>).</summary>
    [CreateAssetMenu(menuName = "Campus Rx/Social/Reputation Config", fileName = "ReputationConfig")]
    public sealed class ReputationConfig : ScriptableObject
    {
        public RepGroup[] groups = Array.Empty<RepGroup>();
        public RepRule[] rules = Array.Empty<RepRule>();
        [Range(0, 100)] public int friendlyAt = 70;
        [Range(0, 100)] public int coldAt = 30;
        [Tooltip("First time a circle turns 友好: a small gift.")]
        public int friendlyGiftMoney = 30;
        public float friendlyGiftMood = 5f;
        [Min(4)] public int barSegments = 10;
        [Header("Perks (used by other systems)")]
        [Tooltip("学霸圈 友好: weekly-test questions with one wrong option crossed out, extra.")]
        [Min(0)] public int scholarsExtraHints = 1;
        [Tooltip("老师们 友好: the chance a proxy answer at roll call is caught is multiplied by this.")]
        [Range(0f, 1f)] public float staffCaughtMultiplier = 0.5f;
        [Tooltip("宿舍楼 友好: favour a roll-call proxy costs is multiplied by this.")]
        [Range(0f, 1f)] public float dormProxyCostMultiplier = 0.5f;

        [Header("Students (NpcTalk)")]
        [Tooltip("Circles handed out to students in turn; residents of the player's dorm belong to 'dorm'.")]
        public string[] npcCircles = { "scholars", "athletes", "artists" };
        [Tooltip("Chance a student whose circle is friendly / cold with you says a line about it instead of small talk.")]
        [Range(0f, 1f)] public float npcStandingLineChance = 0.5f;
        [Tooltip("Extra mood from a rewarded chat with a student whose circle is friendly.")]
        public float npcFriendlyMood = 2f;
        [Tooltip("Lines per circle and standing in social.csv: rep.npc.<circle>.<friendly|cold>.1..n")]
        [Min(1)] public int npcLinesPerStanding = 3;
    }
}
