using CampusRx.Core;
using UnityEngine;

namespace CampusRx.Events
{
    /// <summary>校运会: when the sports meet is held, signing up for the 100 m, the race and how it pays.</summary>
    [CreateAssetMenu(menuName = "Campus Rx/Events/Sports Meet Config", fileName = "SportsMeetConfig")]
    public sealed class SportsMeetConfig : ScriptableObject
    {
        [Header("Calendar")]
        [Tooltip("Week of the semester (1 = its first week).")]
        [Min(1)] public int weekOfSemester = 3;
        public Weekday day = Weekday.Saturday;
        public ClockTime start = new ClockTime(8, 30);
        public ClockTime end = new ClockTime(16, 30);
        [Tooltip("Held in semesters where semester % 2 == this (1 = autumn: the game starts in an autumn semester).")]
        [Range(0, 1)] public int semesterParity = 1;
        [Tooltip("The monitor asks who runs the 100 m on this weekday of meet week.")]
        public Weekday announceDay = Weekday.Monday;
        public ClockTime announceAt = new ClockTime(12, 30);
        public ClockTime reminderAt = new ClockTime(7, 40);
        [Tooltip("检录: the race can be run between these times on the day.")]
        public ClockTime raceFrom = new ClockTime(9, 0);
        public ClockTime raceUntil = new ClockTime(11, 30);

        [Header("Race (百米赛跑)")]
        [Tooltip("Metres per second added by each alternating key press.")]
        public float impulse = 2.5f;
        [Tooltip("A press with the same key as the last one counts this much (mash both!).")]
        [Range(0f, 1f)] public float sameKeyFactor = 0.25f;
        [Tooltip("Speed decay time constant, seconds.")]
        public float decaySeconds = 0.5f;
        public float maxSpeed = 10.5f;
        [Tooltip("Below this much energy the top speed drops (to 80% at zero energy).")]
        public float tiredBelowEnergy = 40f;
        [Tooltip("Rival finishing times, seconds (random in range).")]
        public Vector2 rivalTimes = new Vector2(12.4f, 15.6f);
        [Min(2)] public int lanes = 8;
        [Min(0)] public int falseStartsAllowed = 1;
        [Tooltip("Game minutes the heats + final take.")]
        [Min(0)] public int raceMinutes = 60;
        public float energyCost = 8f;
        [Tooltip("Money / mood for 1st, 2nd, 3rd, the rest.")]
        public int[] prizeMoney = { 100, 60, 30, 0 };
        public float[] prizeMood = { 10f, 7f, 5f, 2f };

        [Header("Cheering (看台加油)")]
        [Min(0)] public int cheerMinutes = 60;
        public float cheerMood = 6f;
    }
}
