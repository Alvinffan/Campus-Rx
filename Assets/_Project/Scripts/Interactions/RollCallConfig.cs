using UnityEngine;

namespace CampusRx.Interactions
{
    /// <summary>翘课点名 numbers (DESIGN.md: 点名与纪律 / 翘课与点名).</summary>
    [CreateAssetMenu(fileName = "RollCallConfig", menuName = "Campus Rx/Roll Call Config")]
    public sealed class RollCallConfig : ScriptableObject
    {
        [Tooltip("Chance a class you're skipping has a roll call.")]
        [Range(0f, 1f)] public float chance = 0.35f;
        [Tooltip("Roll calls happen at least this many minutes after the class starts.")]
        [Min(0)] public int earliestAfterStart = 10;
        [Tooltip("Game minutes you have to answer / get there before your name comes up.")]
        [Min(1)] public int windowMinutes = 12;
        [Tooltip("Within this distance of the classroom building's inside point counts as 'there', metres.")]
        [Min(1f)] public float arriveRadius = 16f;

        [Header("代答到 (a roommate answers for you)")]
        [Min(0)] public int proxyFavorCost = 15;
        [Range(0f, 1f)] public float proxyCaughtChance = 0.25f;
        [Min(0)] public int caughtCreditPenalty = 2;
        [Min(0f)] public float caughtMoodPenalty = 10f;

        [Header("Absent")]
        [Min(0)] public int absenceCreditPenalty = 1;
        [Min(0f)] public float absenceMoodPenalty = 5f;

        [Header("Made it in time")]
        public float madeItMood = 3f;

        [Tooltip("Sender (localization key) of the warning in the dorm group.")]
        public string roommateSenderKey = "phone.sender.roommate2";
    }
}
