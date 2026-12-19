using System;
using UnityEngine;

namespace CampusRx.Quests
{
    /// <summary>One objective of a quest. Text is localization keys (quests.csv).</summary>
    [Serializable]
    public sealed class QuestStep
    {
        public QuestStepKind kind = QuestStepKind.InteractAtPlace;
        [Tooltip("Objective shown in the phone, e.g. quest.meal.step1 → 去一食堂打包两份饭.")]
        public string objectiveKey;

        [Header("InteractAtPlace")]
        [Tooltip("CampusPlace id (dorm_a, canteen_1, library, lab, teaching ...).")]
        public string placeId;
        [Tooltip("Prompt verb on the marker, e.g. quest.prompt.buy_meal → 打包饭菜.")]
        public string promptKey;
        [Tooltip("Toast after using the marker (optional).")]
        public string doneToastKey;

        [Header("Event / Collect")]
        [Tooltip("Event: QuestEvents id, e.g. cat.pet. Collect: collectible set id, e.g. pages")]
        public string eventId;
        [Min(1)] public int count = 1;
    }
}
