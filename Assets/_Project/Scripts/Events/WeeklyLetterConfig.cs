using CampusRx.Core;
using UnityEngine;

namespace CampusRx.Events
{
    /// <summary>家里来信: when Mum writes about your week, what she counts and when she sends pocket money.</summary>
    [CreateAssetMenu(menuName = "Campus Rx/Events/Weekly Letter Config", fileName = "WeeklyLetterConfig")]
    public sealed class WeeklyLetterConfig : ScriptableObject
    {
        [Tooltip("Mum writes in the family chat on this weekday at this time (late if the clock jumped past it).")]
        public Weekday day = Weekday.Sunday;
        public ClockTime at = new ClockTime(20, 30);
        public string senderKey = "phone.sender.mum";

        [Header("Tone")]
        [Tooltip("Skipped classes this week at or above this → she is worried.")]
        [Min(1)] public int worriedSkips = 2;
        [Tooltip("Credits gained this week at or above this → she is proud.")]
        [Min(1)] public int proudCredits = 3;

        [Header("Pocket money")]
        [Tooltip("Money below this when she writes → she sends pocket money.")]
        [Min(0)] public int lowMoney = 80;
        [Min(0)] public int pocketMoney = 120;
        [Tooltip("Mood from reading her letter.")]
        public float mood = 3f;
    }
}
