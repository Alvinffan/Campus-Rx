using System;
using UnityEngine;

namespace CampusRx.Core
{
    public enum Weekday { Monday, Tuesday, Wednesday, Thursday, Friday, Saturday, Sunday }

    [Flags]
    public enum WeekdayMask
    {
        None = 0,
        Monday = 1 << 0, Tuesday = 1 << 1, Wednesday = 1 << 2, Thursday = 1 << 3,
        Friday = 1 << 4, Saturday = 1 << 5, Sunday = 1 << 6,
        Weekdays = Monday | Tuesday | Wednesday | Thursday | Friday,
        Weekend = Saturday | Sunday,
        All = Weekdays | Weekend,
    }

    /// <summary>A time of day for config assets, edited as hour + minute.</summary>
    [Serializable]
    public struct ClockTime
    {
        [Range(0, 23)] public int hour;
        [Range(0, 59)] public int minute;

        public ClockTime(int hour, int minute)
        {
            this.hour = hour;
            this.minute = minute;
        }

        public int Minutes => hour * 60 + minute;
        public override string ToString() => $"{hour:00}:{minute:00}";
    }

    /// <summary>
    /// In-game time as whole minutes since the start of day 0 (a Monday, 00:00).
    /// Immutable; serialisable for save files.
    /// </summary>
    [Serializable]
    public struct GameTime : IComparable<GameTime>, IEquatable<GameTime>
    {
        public const int MinutesPerDay = 24 * 60;

        [SerializeField] int totalMinutes;

        public GameTime(int day, int minuteOfDay) => totalMinutes = day * MinutesPerDay + minuteOfDay;

        public static GameTime FromTotalMinutes(int total) => new GameTime { totalMinutes = total };

        public int TotalMinutes => totalMinutes;
        public int Day => totalMinutes / MinutesPerDay;
        public int MinuteOfDay => totalMinutes % MinutesPerDay;
        public int Hour => MinuteOfDay / 60;
        public int Minute => MinuteOfDay % 60;
        public Weekday Weekday => (Weekday)(Day % 7);
        public WeekdayMask WeekdayFlag => (WeekdayMask)(1 << (int)Weekday);
        /// <summary>1-based week of term.</summary>
        public int Week => Day / 7 + 1;

        public GameTime AddMinutes(int minutes) => FromTotalMinutes(totalMinutes + minutes);

        /// <summary>The next moment (strictly after now) whose time of day is <paramref name="minuteOfDay"/>.</summary>
        public GameTime Next(int minuteOfDay)
        {
            var today = new GameTime(Day, minuteOfDay);
            return today.totalMinutes > totalMinutes ? today : new GameTime(Day + 1, minuteOfDay);
        }

        public int CompareTo(GameTime other) => totalMinutes.CompareTo(other.totalMinutes);
        public bool Equals(GameTime other) => totalMinutes == other.totalMinutes;
        public override bool Equals(object obj) => obj is GameTime other && Equals(other);
        public override int GetHashCode() => totalMinutes;
        public static bool operator <(GameTime a, GameTime b) => a.totalMinutes < b.totalMinutes;
        public static bool operator >(GameTime a, GameTime b) => a.totalMinutes > b.totalMinutes;
        public static bool operator <=(GameTime a, GameTime b) => a.totalMinutes <= b.totalMinutes;
        public static bool operator >=(GameTime a, GameTime b) => a.totalMinutes >= b.totalMinutes;
        public static bool operator ==(GameTime a, GameTime b) => a.totalMinutes == b.totalMinutes;
        public static bool operator !=(GameTime a, GameTime b) => a.totalMinutes != b.totalMinutes;
        public static int operator -(GameTime a, GameTime b) => a.totalMinutes - b.totalMinutes;

        /// <summary>Debug text only; player-facing text goes through Loc.</summary>
        public override string ToString() => $"D{Day} {Weekday} {Hour:00}:{Minute:00}";
    }
}
