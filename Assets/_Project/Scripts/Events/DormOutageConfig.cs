using UnityEngine;

namespace CampusRx.Events
{
    /// <summary>宿舍断网: some evenings the dorm network goes down. One card when the player is in their dorm building.</summary>
    [CreateAssetMenu(menuName = "Campus Rx/Events/Dorm Outage Config", fileName = "DormOutageConfig")]
    public sealed class DormOutageConfig : ScriptableObject
    {
        [Tooltip("Place id of the player's dorm building.")]
        public string placeId = "dorm_a";
        [Tooltip("No outage before this day.")]
        [Min(0)] public int firstDay = 3;
        [Tooltip("An outage every this many days (day + dayOffset divisible by it).")]
        [Min(1)] public int periodDays = 7;
        public int dayOffset = 2;
        [Tooltip("The network drops (dorm chat message); the card shows the first time the player is free inside the dorm until endMinute.")]
        public int startMinute = 21 * 60;
        public int endMinute = 23 * 60 + 30;

        [Tooltip("Options: outage.<id> label, outage.<id>.good / .bad results ({0}–{2} = roommates).")]
        public Option[] options =
        {
            new Option { id = "hotspot", goodChance = 0.5f, goodMood = 3f, badMood = -1f, badMoney = -15 },
            new Option { id = "cards", goodChance = 0.6f, goodMood = 5f, badMood = 2f, energy = -3f },
            new Option { id = "repair", goodChance = 0.45f, goodMood = 3f, badMood = -1f },
            new Option { id = "sleep", goodChance = 1f, goodMood = 1f, energy = 12f },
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
