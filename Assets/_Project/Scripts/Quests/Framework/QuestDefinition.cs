using UnityEngine;

namespace CampusRx.Quests
{
    /// <summary>
    /// A side quest: who offers it (phone message), when, its steps and reward.
    /// All player-visible text is localization keys in Localization/quests.csv.
    /// </summary>
    [CreateAssetMenu(fileName = "Quest", menuName = "Campus Rx/Quest")]
    public sealed class QuestDefinition : ScriptableObject
    {
        [Tooltip("Stable id used in saves. Never change after shipping.")]
        public string id;
        public string titleKey;
        public string descriptionKey;

        [Header("Offer (phone message)")]
        [Tooltip("PhoneThreads id: dorm, class, counselor, errand.")]
        public string phoneThread = "dorm";
        public string senderKey;
        public string offerTextKey;
        [Tooltip("Offered from this game day (0 = first Monday).")]
        [Min(0)] public int offerDay;
        [Tooltip("Offered once the clock passes this time of day.")]
        public CampusRx.Core.ClockTime offerAt = new CampusRx.Core.ClockTime(9, 0);

        [Header("Main story")]
        [Tooltip("主线: accepted automatically when offered and shown first in the phone.")]
        public bool mainStory;
        [Tooltip("Offered only after this quest is completed (the previous chapter). Empty = no prerequisite.")]
        public string requiresQuestId;

        [Header("Steps & reward")]
        public QuestStep[] steps = new QuestStep[0];
        public QuestReward reward = new QuestReward();
        [Tooltip("Phone message from the giver when finished (optional).")]
        public string thanksTextKey;
    }
}
