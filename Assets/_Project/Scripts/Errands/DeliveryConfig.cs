using System;
using CampusRx.Core;
using UnityEngine;

namespace CampusRx.Errands
{
    [Serializable]
    public sealed class DeliveryWindow
    {
        public ClockTime from;
        public ClockTime until;
        [Min(0)] public int orders = 2;
        public DeliveryWindow(int fromHour, int fromMinute, int untilHour, int untilMinute, int orders)
        {
            from = new ClockTime(fromHour, fromMinute); until = new ClockTime(untilHour, untilMinute); this.orders = orders;
        }
    }

    /// <summary>送外卖 numbers (DESIGN.md: 送外卖 / 取外卖).</summary>
    [CreateAssetMenu(fileName = "DeliveryConfig", menuName = "Campus Rx/Delivery Config")]
    public sealed class DeliveryConfig : ScriptableObject
    {
        public DeliveryWindow[] windows =
        {
            new DeliveryWindow(11, 0, 13, 0, 2),
            new DeliveryWindow(17, 0, 19, 30, 2),
            new DeliveryWindow(21, 0, 23, 0, 1),
        };
        [Tooltip("No orders before this game day (day 0 is busy enough).")]
        [Min(0)] public int firstOrderDay = 1;
        [Tooltip("After this many orders in a row expire unpicked, at most one order a day until you pick one up.")]
        [Min(1)] public int quietAfterIgnored = 2;
        [Tooltip("Gap between orders in a window, game minutes.")]
        [Min(1)] public int minutesBetweenOrders = 25;
        [Tooltip("Dorm place ids orders can go to.")]
        public string[] targetPlaceIds = { "dorm_a", "dorm_b", "dorm_c" };

        [Header("Time limit = straight-line distance x detour / speed")]
        [Min(1f)] public float detourFactor = 1.35f;
        [Tooltip("Speed the limit is based on, m/s (walk is 2.2, sprint 5).")]
        [Min(0.5f)] public float limitSpeed = 2.6f;
        [Min(0)] public int extraMinutes = 10;
        [Tooltip("An untaken order disappears after this many game minutes.")]
        [Min(1)] public int pickupMinutes = 60;

        [Header("Pay")]
        [Min(0)] public int basePay = 4;
        [Tooltip("Extra yuan per 100 m of straight-line distance.")]
        [Min(0f)] public float payPer100m = 2f;
        [Min(0)] public int onTimeTip = 3;
        public float onTimeMood = 2f;
        public float lateMood = -3f;
        [Min(0f)] public float energyCost = 3f;
    }
}
