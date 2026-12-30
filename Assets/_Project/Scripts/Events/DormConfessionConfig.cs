using CampusRx.Core;
using UnityEngine;

namespace CampusRx.Events
{
    /// <summary>楼下表白: some evenings a student lays out a heart of candles under the player's dorm.</summary>
    [CreateAssetMenu(menuName = "Campus Rx/Events/Dorm Confession Config", fileName = "DormConfessionConfig")]
    public sealed class DormConfessionConfig : ScriptableObject
    {
        [Tooltip("Happens on days where (day × 7 + 3) % period == 0, from firstDay on (deterministic, no save needed).")]
        [Min(2)] public int period = 9;
        [Min(0)] public int firstDay = 4;
        public ClockTime from = new ClockTime(21, 0);
        public ClockTime to = new ClockTime(22, 30);
        [Tooltip("Cheering (E): mood, once per evening.")]
        public float cheerMood = 4f;
        [Tooltip("Outcome weights: yes / no / dorm auntie breaks it up / forgot the speech (text confess.outcome.<id>).")]
        public float yesWeight = 4f, noWeight = 2f, auntieWeight = 2f, forgotWeight = 2f;
    }
}
