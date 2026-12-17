using CampusRx.Core;
using UnityEngine;

namespace CampusRx.Interactions
{
    /// <summary>All numbers for the daily-loop interactions: bed, classroom seat, canteen counter.</summary>
    [CreateAssetMenu(fileName = "InteractionBalance", menuName = "Campus Rx/Interaction Balance")]
    public sealed class InteractionBalance : ScriptableObject
    {
        [Header("Scripted actions (fade to black)")]
        [Tooltip("Real seconds to wait after going busy before applying effects (the HUD fade takes ~0.35 s).")]
        [Min(0f)] public float blackoutSeconds = 0.6f;
        [Tooltip("Real seconds to stay black after applying effects, before giving control back.")]
        [Min(0f)] public float settleSeconds = 0.3f;
        [Tooltip("Pause the game clock while a scripted action runs.")]
        public bool pauseClockWhileBusy = true;

        [Header("Sleep (bed)")]
        [Tooltip("Sleeping is allowed from this time until the wake time.")]
        public ClockTime sleepFrom = new ClockTime(21, 0);
        [Tooltip("Night sleep ends at the next occurrence of this time.")]
        public ClockTime wakeTime = new ClockTime(7, 0);
        [Tooltip("Outside sleeping hours the player may still nap when energy is below this.")]
        [Min(0f)] public float tiredEnergyThreshold = 25f;
        [Tooltip("Mood gained from a full night's sleep. Energy is restored to max.")]
        public float sleepMoodGain = 5f;
        [Tooltip("In-game minutes a daytime nap (when tired outside sleeping hours) lasts.")]
        [Min(1)] public int napMinutes = 180;
        [Tooltip("Energy restored by a daytime nap.")]
        [Min(0f)] public float napEnergy = 40f;
        [Tooltip("Mood gained from a daytime nap.")]
        public float napMoodGain = 2f;

        [Header("Roommates (dorm)")]
        [Tooltip("人情值 gained from the first chat with each roommate per day.")]
        [Min(0)] public int roommateChatFavor = 2;
        public ClockTime roommateBedtime = new ClockTime(23, 30);
        public ClockTime roommateWakeTime = new ClockTime(7, 10);
        [Tooltip("Lines per roommate in the string table: roommate.<id>.line.1 .. N")]
        [Min(1)] public int roommateLineCount = 5;

        [Header("Class (classroom seat)")]
        [Tooltip("A class can be joined this many in-game minutes before it starts.")]
        [Min(0)] public int earlyArrivalMinutes = 15;
        [Tooltip("Arriving at most this many minutes after the start still counts as on time.")]
        [Min(0)] public int lateGraceMinutes = 10;
        [Tooltip("Credits for attending a class on time.")]
        [Min(0)] public int classCredits = 2;
        [Tooltip("Credits multiplier when arriving after the grace period (rounded).")]
        [Range(0f, 1f)] public float lateCreditMultiplier = 0.5f;
        [Tooltip("Energy spent sitting through a class (the clock jump itself does not drain energy).")]
        [Min(0f)] public float classEnergyCost = 10f;
        [Tooltip("Mood change from attending a class (negative = boring).")]
        public float classMoodChange = -2f;

        [Header("Class pop quiz (课堂提问 mini-game)")]
        [Tooltip("Run the pop quiz while attending class (also needs a MiniGameRunner and the quiz definition on the seat).")]
        public bool classQuizEnabled = true;
        [Tooltip("Chance (0–1) that the teacher picks on you in a given class.")]
        [Range(0f, 1f)] public float classQuizChance = 1f;
        [Tooltip("Hardest question difficulty asked (1 = easy … 3 = hard).")]
        [Min(1)] public int classQuizDifficulty = 3;

        [Header("Canteen (counter)")]
        [Tooltip("In-game minutes a meal takes.")]
        [Min(1)] public int mealMinutes = 30;
        [Tooltip("Meal windows, sorted by open time.")]
        public MealWindow[] meals =
        {
            new MealWindow("meal.breakfast", new ClockTime(6, 30), new ClockTime(9, 0), 6, 20f, 3f),
            new MealWindow("meal.lunch", new ClockTime(11, 0), new ClockTime(13, 30), 15, 35f, 5f),
            new MealWindow("meal.dinner", new ClockTime(17, 0), new ClockTime(19, 30), 15, 35f, 5f),
        };
    }
}
