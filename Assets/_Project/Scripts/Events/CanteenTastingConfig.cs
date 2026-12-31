using UnityEngine;

namespace CampusRx.Events
{
    /// <summary>食堂新菜试吃: some lunchtimes a canteen puts out a strange new dish to try. One card when the player walks in.</summary>
    [CreateAssetMenu(menuName = "Campus Rx/Events/Canteen Tasting Config", fileName = "CanteenTastingConfig")]
    public sealed class CanteenTastingConfig : ScriptableObject
    {
        [Tooltip("Place id of the canteen with the tasting.")]
        public string placeId = "canteen_2";
        [Min(0)] public int firstDay = 4;
        [Tooltip("A tasting every this many days (day + dayOffset divisible by it).")]
        [Min(1)] public int periodDays = 9;
        public int dayOffset = 5;
        [Tooltip("Class chat rumour (minute of day).")]
        public int rumourMinute = 10 * 60 + 30;
        [Tooltip("The card shows the first time the player is free inside the canteen in this window.")]
        public int startMinute = 11 * 60;
        public int endMinute = 13 * 60 + 30;
        [Tooltip("Number of dishes: tasting.dish.0.. ({3} in the texts).")]
        [Min(1)] public int dishes = 6;

        [Tooltip("Options: tasting.<id> label, tasting.<id>.good / .bad results ({0}–{2} = roommates, {3} = the dish).")]
        public Option[] options =
        {
            new Option { id = "bite", goodChance = 0.5f, goodMood = 5f, badMood = -2f, goodEnergy = 6f },
            new Option { id = "photo", goodChance = 0.7f, goodMood = 3f, badMood = 0f },
            new Option { id = "roommate", goodChance = 0.6f, goodMood = 4f, badMood = 1f },
        };

        [System.Serializable]
        public sealed class Option
        {
            public string id;
            [Range(0f, 1f)] public float goodChance = 0.5f;
            public float goodMood, badMood, goodEnergy;
        }
    }
}
