using CampusRx.Core;
using UnityEngine;

namespace CampusRx.Events
{
    /// <summary>家里转账: Mum's monthly living allowance and the odd "payday" treat, sent as transfers in the family chat.</summary>
    [CreateAssetMenu(menuName = "Campus Rx/Events/Family Transfer Config", fileName = "FamilyTransferConfig")]
    public sealed class FamilyTransferConfig : ScriptableObject
    {
        public string senderKey = "phone.sender.mum";

        [Header("Monthly allowance (生活费)")]
        [Tooltip("Game day of the first allowance (0 = the first day of term).")]
        [Min(0)] public int firstAllowanceDay = 0;
        [Tooltip("Days between allowances. A semester is only 4 game weeks, so a 'month' is shorter than a real one.")]
        [Min(1)] public int allowanceEveryDays = 14;
        public ClockTime allowanceAt = new ClockTime(19, 30);
        [Min(0)] public int allowanceAmount = 200;
        [Tooltip("Number of allowance message variants (family.allowance.N in letter.csv), used in turn.")]
        [Min(1)] public int allowanceVariants = 4;

        [Header("Payday treat (发工资了，买杯奶茶)")]
        [Tooltip("Chance each day (checked at treatAt) that Mum sends a small treat.")]
        [Range(0f, 1f)] public float treatChancePerDay = 0.08f;
        public ClockTime treatAt = new ClockTime(12, 20);
        [Min(0)] public int treatAmount = 20;
        [Tooltip("At most this many treats per semester-length block of days.")]
        [Min(0)] public int treatsPerSemester = 2;
        [Min(1)] public int semesterDays = 28;
        [Tooltip("Days that must pass after an allowance or a treat before the next treat.")]
        [Min(0)] public int treatMinGapDays = 5;
        [Min(1)] public int treatVariants = 3;

        [Header("Receiving")]
        [Tooltip("Mood when you accept a transfer.")]
        public float moodOnAccept = 3f;
        [Tooltip("An unaccepted transfer is refunded after this many days (with a message from Mum).")]
        [Min(1)] public int refundAfterDays = 3;
    }
}
