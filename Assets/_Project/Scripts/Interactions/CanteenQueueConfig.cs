using UnityEngine;

namespace CampusRx.Interactions
{
    /// <summary>Tuning for the canteen queues (食堂排队): how long the line is, how fast it moves, what cutting costs.</summary>
    [CreateAssetMenu(menuName = "Campus Rx/Interactions/Canteen Queue Config", fileName = "CanteenQueueConfig")]
    public sealed class CanteenQueueConfig : ScriptableObject
    {
        [Header("Crowd")]
        [Tooltip("People in line during a rush window.")]
        [Min(0)] public int rushPeople = 6;
        [Tooltip("People in line at other open times.")]
        [Min(0)] public int quietPeople = 1;
        [Tooltip("Rush windows in minutes of the day (x = from, y = to): the breakfast rush before 1st class, right after the morning and afternoon classes.")]
        public Vector2Int[] rushWindows = { new Vector2Int(7 * 60 + 20, 7 * 60 + 50), new Vector2Int(11 * 60 + 50, 12 * 60 + 30), new Vector2Int(17 * 60 + 20, 18 * 60) };
        [Tooltip("Random ± people per canteen per day, so the two canteens and the days differ a little.")]
        [Min(0)] public int dailyVariance = 1;

        [Header("Movement (real seconds)")]
        [Tooltip("Gap between people in line (m).")]
        [Min(0.4f)] public float spacing = 0.85f;
        [Min(0.2f)] public float walkSpeed = 1.4f;
        [Tooltip("Seconds the window staff need per student.")]
        [Min(0.2f)] public float serveSeconds = 3f;
        [Tooltip("Seconds between new arrivals (min, max).")]
        public Vector2 arriveSeconds = new Vector2(1.5f, 4f);
        [Tooltip("How far a served student walks away before disappearing (m).")]
        [Min(1f)] public float leaveDistance = 6f;
        [Tooltip("After being served the player keeps the window until they move this far away (m).")]
        [Min(0.5f)] public float servingReleaseDistance = 1.8f;

        [Header("Cutting in line (插队)")]
        [Tooltip("Chance to get caught with one person in line.")]
        [Range(0f, 1f)] public float cutCaughtBase = 0.55f;
        [Tooltip("Extra chance per further person in line.")]
        [Range(0f, 1f)] public float cutCaughtPerPerson = 0.08f;
        [Range(0f, 1f)] public float cutCaughtMax = 0.95f;
        [Min(0)] public int cutFavorPenalty = 2;
        [Min(0f)] public float cutMoodPenalty = 3f;
    }
}
