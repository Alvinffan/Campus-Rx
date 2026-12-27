using CampusRx.Core;
using UnityEngine;

namespace CampusRx.Events
{
    /// <summary>交材料费 (the monitor collects the lab materials fee each semester) and 宿舍电费 (the room tops up the meter).</summary>
    [CreateAssetMenu(menuName = "Campus Rx/Events/Fee Config", fileName = "FeeConfig")]
    public sealed class FeeConfig : ScriptableObject
    {
        [Header("Lab materials fee (实验材料费, class chat)")]
        [Tooltip("Day of the semester (0 = its first Monday) the monitor asks.")]
        [Min(0)] public int materialSemesterDay = 2;
        public ClockTime materialAt = new ClockTime(12, 30);
        [Min(0)] public int materialAmount = 45;
        [Tooltip("Days between the monitor's reminders while unpaid.")]
        [Min(1)] public int materialRemindEveryDays = 2;
        [Tooltip("After 「这两天手头紧」 the monitor waits this long before asking again.")]
        [Min(1)] public int materialDeferDays = 3;
        [Tooltip("After this many reminders the counselor asks, gently, whether you are short of money.")]
        [Min(1)] public int counselorAfterReminders = 2;
        [Tooltip("Telling the counselor money is tight waives the fee if you have less than this.")]
        [Min(0)] public int waiveBelowMoney = 60;

        [Header("Dorm electricity (宿舍电费, dorm chat)")]
        [Min(0)] public int firstElectricityDay = 3;
        [Min(1)] public int electricityEveryDays = 10;
        public ClockTime electricityAt = new ClockTime(21, 0);
        [Tooltip("Your share of the top-up.")]
        [Min(0)] public int electricityShare = 20;
        [Tooltip("kWh left on the meter when the roommate asks (random in range).")]
        public Vector2Int kwhLeft = new Vector2Int(4, 12);
        [Tooltip("Unpaid (and not covered by the roommate) for this many days → the meter runs out and the room goes dark.")]
        [Min(1)] public int cutAfterDays = 2;
        [Tooltip("Mood lost each day the room has no power.")]
        public float moodPerDayCut = -3f;
        [Tooltip("When you are short of money the roommate covers you and asks again after this many days.")]
        [Min(1)] public int coveredRemindDays = 3;
        [Min(1)] public int electricityVariants = 3;
    }
}
