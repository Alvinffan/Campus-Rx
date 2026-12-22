using System;
using UnityEngine;

namespace CampusRx.Core
{
    /// <summary>A named part of the day (早课, 午饭 ...). Starts at <see cref="start"/> and lasts until the next period.</summary>
    [Serializable]
    public sealed class DayPeriod
    {
        public string id;
        public ClockTime start;
        [Tooltip("Localization key for the period name, e.g. period.morning_class.")]
        public string nameKey;

        public DayPeriod(string id, int hour, int minute, string nameKey)
        {
            this.id = id;
            start = new ClockTime(hour, minute);
            this.nameKey = nameKey;
        }
    }

    [CreateAssetMenu(fileName = "TimeConfig", menuName = "Campus Rx/Time Config")]
    public sealed class TimeConfig : ScriptableObject
    {
        [Tooltip("Real seconds per in-game minute (DESIGN.md: 1 s ≈ 1 min).")]
        [Min(0.01f)] public float realSecondsPerGameMinute = 2.5f;
        [Tooltip("New game starts on this day (0 = Monday of week 1) at this time.")]
        [Min(0)] public int startDay = 0;
        public ClockTime startTime = new ClockTime(7, 0);
        [Tooltip("Max in-game minutes advanced in one frame, so a hitch never skips events.")]
        [Min(1)] public int maxMinutesPerFrame = 5;

        [Header("Dev only")]
        [Tooltip("Clock speed while fast-forward is toggled (F2).")]
        [Min(1f)] public float devFastForwardMultiplier = 10f;
        [Tooltip("Minutes skipped by the dev skip key (F3).")]
        [Min(1)] public int devSkipMinutes = 60;

        [Header("Periods (sorted by start time)")]
        public DayPeriod[] periods =
        {
            new DayPeriod("early_morning", 6, 0, "period.early_morning"),
            new DayPeriod("morning_class", 8, 0, "period.morning_class"),
            new DayPeriod("lunch", 11, 40, "period.lunch"),
            new DayPeriod("afternoon_class", 14, 0, "period.afternoon_class"),
            new DayPeriod("dinner", 17, 30, "period.dinner"),
            new DayPeriod("evening", 18, 30, "period.evening"),
            new DayPeriod("night", 23, 0, "period.night"),
        };
    }
}
