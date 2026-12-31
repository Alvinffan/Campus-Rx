using UnityEngine;

namespace CampusRx.Events
{
    /// <summary>宿管查违章电器: some evenings the dorm auntie checks rooms for banned appliances. One card when the player is in their dorm building.</summary>
    [CreateAssetMenu(menuName = "Campus Rx/Events/Dorm Inspection Config", fileName = "DormInspectionConfig")]
    public sealed class DormInspectionConfig : ScriptableObject
    {
        [Tooltip("Place id of the player's dorm building.")]
        public string placeId = "dorm_a";
        [Tooltip("No inspection before this day.")]
        [Min(0)] public int firstDay = 3;
        [Tooltip("An inspection every this many days (day + dayOffset divisible by it).")]
        [Min(1)] public int periodDays = 6;
        public int dayOffset = 4;
        [Tooltip("The auntie starts her rounds (dorm chat message); the card shows the first time the player is free inside the dorm until endMinute.")]
        public int startMinute = 20 * 60;
        public int endMinute = 22 * 60 + 30;

        [Tooltip("Options: inspect.<id> label, inspect.<id>.good / .bad results ({0}–{2} = roommates).")]
        public Option[] options =
        {
            new Option { id = "hide", goodChance = 0.55f, goodMood = 4f, badMood = -2f },
            new Option { id = "herbal", goodChance = 0.5f, goodMood = 4f, badMood = -1f },
            new Option { id = "blame", goodChance = 0.4f, goodMood = 2f, badMood = -2f },
            new Option { id = "sleep", goodChance = 0.6f, goodMood = 2f, badMood = -1f },
        };

        [System.Serializable]
        public sealed class Option
        {
            public string id;
            [Range(0f, 1f)] public float goodChance = 0.5f;
            public float goodMood, badMood, energy;
            public int badMoney;
        }
    }
}
