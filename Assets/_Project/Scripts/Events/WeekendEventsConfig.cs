using System;
using CampusRx.Core;
using UnityEngine;

namespace CampusRx.Events
{
    /// <summary>One weekend activity at a fixed spot (二手市集, 露天电影 …).</summary>
    [Serializable]
    public sealed class WeekendEvent
    {
        public string id;
        [Tooltip("Shown in prompts and messages: weekend.<id>.name")]
        public string nameKey;
        public Weekday day = Weekday.Saturday;
        public ClockTime start = new ClockTime(9, 0);
        public ClockTime end = new ClockTime(12, 0);
        [Tooltip("Game minutes the activity takes.")]
        [Min(0)] public int minutes = 60;
        [Min(0)] public int moneyCost;
        public float mood = 5f;
        public float energy = -2f;
        [Tooltip("World event raised afterwards (achievements, 人缘).")]
        public string eventId;
        [Tooltip("Draw one find from the market table.")]
        public bool marketFinds;
        [Tooltip("Toast after the activity: weekend.<id>.done")]
        public string doneKey;
    }

    /// <summary>What you can turn up at the flea market.</summary>
    [Serializable]
    public sealed class MarketFind
    {
        public string id;
        public string textKey;
        [Min(0f)] public float weight = 1f;
        public float mood;
        [Tooltip("Money back (a bargain).")]
        public int money;
        [Tooltip("Extra crossed-out options in the next weekly test (old notes).")]
        [Min(0)] public int testHints;
    }

    [CreateAssetMenu(fileName = "WeekendEventsConfig", menuName = "Campus Rx/Weekend Events Config")]
    public sealed class WeekendEventsConfig : ScriptableObject
    {
        public WeekendEvent[] events = Array.Empty<WeekendEvent>();
        public MarketFind[] finds = Array.Empty<MarketFind>();
        [Tooltip("The class chat announces the weekend on this weekday at this time.")]
        public Weekday announceDay = Weekday.Friday;
        public ClockTime announceAt = new ClockTime(19, 0);
        public string announceSenderKey = "phone.sender.monitor";

        public WeekendEvent Find(string id)
        {
            foreach (var e in events) if (e != null && e.id == id) return e;
            return null;
        }

        public static bool IsOn(WeekendEvent e, GameTime now) =>
            e != null && now.Weekday == e.day && now.MinuteOfDay >= e.start.Minutes && now.MinuteOfDay < e.end.Minutes;
    }
}
