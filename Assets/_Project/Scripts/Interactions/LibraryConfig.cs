using CampusRx.Core;
using UnityEngine;

namespace CampusRx.Interactions
{
    /// <summary>图书馆: self-study (自习) and the part-time job (勤工助学, shelving books).</summary>
    [CreateAssetMenu(menuName = "Campus Rx/Interactions/Library Config", fileName = "LibraryConfig")]
    public sealed class LibraryConfig : ScriptableObject
    {
        public ClockTime open = new ClockTime(8, 0);
        public ClockTime close = new ClockTime(22, 0);

        [Header("自习")]
        [Min(10)] public int studyMinutes = 90;
        public float studyEnergy = -10f;
        public float studyMood = -2f;
        [Tooltip("Credits for every this many study sessions (revision pays off).")]
        [Min(1)] public int studySessionsPerCredit = 2;
        [Tooltip("Not below this energy (too tired to read).")]
        [Min(0f)] public float studyMinEnergy = 15f;

        [Header("勤工助学")]
        [Min(10)] public int jobMinutes = 120;
        [Min(0)] public int jobPay = 45;
        public float jobEnergy = -15f;
        public float jobMood = -3f;
        [Tooltip("Shifts per day.")]
        [Min(1)] public int jobShiftsPerDay = 1;
        [Min(0f)] public float jobMinEnergy = 20f;
        [Tooltip("整理书籍 mini-game: share of jobPay paid even with no book shelved right; the rest scales with the score.")]
        [Range(0f, 1f)] public float jobBasePayFraction = 0.4f;
        [Tooltip("Extra yuan for a perfect cart.")]
        [Min(0)] public int jobPerfectBonus = 10;

        public bool IsOpenAt(int minuteOfDay) => minuteOfDay >= open.Minutes && minuteOfDay < close.Minutes;
    }
}
