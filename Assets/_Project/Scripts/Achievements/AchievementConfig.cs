using System;
using UnityEngine;

namespace CampusRx.Achievements
{
    [Serializable]
    public sealed class Achievement
    {
        public string id;
        public string titleKey;
        [Tooltip("How to get it (shown greyed until unlocked).")]
        public string descriptionKey;
        [Tooltip("World event (QuestEvents id) that counts towards it, e.g. cat.pet.")]
        public string eventId;
        [Min(1)] public int count = 1;
        [Min(0)] public int rewardMoney;
        public float rewardMood;
        [Tooltip("Hidden until unlocked (shows ??? in the list).")]
        public bool secret;
    }

    /// <summary>成就: milestones counted from world events, listed in the phone's 成就 app.</summary>
    [CreateAssetMenu(menuName = "Campus Rx/Achievements/Achievement Config", fileName = "AchievementConfig")]
    public sealed class AchievementConfig : ScriptableObject
    {
        public Achievement[] achievements = Array.Empty<Achievement>();
    }
}
