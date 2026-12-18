using UnityEngine;

namespace CampusRx.Interactions
{
    /// <summary>值日 (dorm cleaning duty): how often trash piles up, reminders, rewards and penalties. Data/Interactions/DormChoresConfig.asset.</summary>
    [CreateAssetMenu(fileName = "DormChoresConfig", menuName = "Campus Rx/Interactions/Dorm Chores Config")]
    public sealed class DormChoresConfig : ScriptableObject
    {
        [Header("Rounds")]
        [Tooltip("Day of the first round (0 = the first Monday).")]
        [Min(0)] public int firstRoundDay = 1;
        [Tooltip("Days between rounds, chosen at random in this range (inclusive).")]
        public Vector2Int daysBetweenRounds = new Vector2Int(2, 3);
        [Tooltip("Pieces of trash per round (random in range, capped by the number of spots).")]
        public Vector2Int piecesPerRound = new Vector2Int(3, 5);
        [Tooltip("Whole days after the round's day to clean before the roommates count it as skipped.")]
        [Min(0)] public int graceDays = 1;

        [Header("Reminders (dorm group chat)")]
        [Tooltip("Minutes of the day when a roommate may remind you while trash is left (the first one on the round day always fires).")]
        public int[] reminderMinutes = { 8 * 60, 13 * 60, 21 * 60 };
        [Range(0f, 1f)] public float reminderChance = 0.6f;
        [Tooltip("Chance a roommate brings it up when you chat in person while trash is left.")]
        [Range(0f, 1f)] public float nagChance = 0.6f;

        [Header("Effects")]
        [Tooltip("人情值 for clearing all the trash.")]
        public int cleanFavor = 3;
        public float cleanMood = 2f;
        [Tooltip("人情值 lost when a round is skipped (roommates' impression).")]
        public int skippedFavor = -6;
        public float skippedMood = -2f;
    }
}
