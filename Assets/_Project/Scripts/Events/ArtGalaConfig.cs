using CampusRx.Core;
using UnityEngine;

namespace CampusRx.Events
{
    /// <summary>文艺汇演: when it is held each semester, how watching and performing pay.</summary>
    [CreateAssetMenu(menuName = "Campus Rx/Events/Art Gala Config", fileName = "ArtGalaConfig")]
    public sealed class ArtGalaConfig : ScriptableObject
    {
        [Header("Calendar")]
        [Tooltip("Week of the semester (1 = its first week) the gala is held in.")]
        [Min(1)] public int weekOfSemester = 3;
        public Weekday day = Weekday.Friday;
        public ClockTime start = new ClockTime(19, 0);
        public ClockTime end = new ClockTime(21, 30);
        [Tooltip("The class monitor announces it on this weekday of gala week at this time.")]
        public Weekday announceDay = Weekday.Monday;
        public ClockTime announceAt = new ClockTime(12, 0);
        public string announceSenderKey = "phone.sender.monitor";

        [Header("Watching")]
        [Min(0)] public int watchMinutes = 90;
        public float watchMood = 8f;

        [Header("Performing (club members, once per gala)")]
        [Tooltip("Score ratios for 一等奖 / 二等奖 / 三等奖; below the last = 优秀参与奖.")]
        public float[] prizeRatios = { 0.9f, 0.75f, 0.5f };
        [Tooltip("Money for 一 / 二 / 三等奖 / 参与奖.")]
        public int[] prizeMoney = { 200, 100, 50, 0 };
        [Tooltip("Mood for 一 / 二 / 三等奖 / 参与奖.")]
        public float[] prizeMood = { 12f, 8f, 5f, 3f };
        [Min(0)] public int performMinutes = 40;
    }
}
