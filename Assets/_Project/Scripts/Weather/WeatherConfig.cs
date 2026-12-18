using UnityEngine;

namespace CampusRx.Weather
{
    /// <summary>Rain (下雨): how often, how long, how it looks and sounds, and what getting wet costs.</summary>
    [CreateAssetMenu(menuName = "Campus Rx/World/Weather Config", fileName = "WeatherConfig")]
    public sealed class WeatherConfig : ScriptableObject
    {
        [Tooltip("Chance that a given day has a shower.")]
        [Range(0f, 1f)] public float rainChancePerDay = 0.3f;
        [Tooltip("Earliest / latest start hour of a shower.")]
        public Vector2Int startHours = new Vector2Int(7, 18);
        [Tooltip("Shower length in game minutes (min, max).")]
        public Vector2Int durationMinutes = new Vector2Int(90, 300);
        [Tooltip("Days 0 and 1 stay dry so the first steps (tutorial, first quests) are sunny.")]
        [Min(0)] public int dryDaysAtStart = 2;
        public int seed = 2026;

        [Header("Look and sound")]
        [Tooltip("Seconds (real) to fade rain in / out.")]
        [Min(0.1f)] public float fadeSeconds = 6f;
        [Min(0)] public int dropsPerSecond = 1400;
        [Range(0f, 1f)] public float overcast = 0.75f;
        [Range(0f, 1f)] public float volume = 0.45f;
        [Tooltip("Rain sound indoors (muffled), fraction of the outdoor volume.")]
        [Range(0f, 1f)] public float indoorVolume = 0.3f;

        [Header("Getting wet")]
        [Tooltip("Mood per game hour outdoors in the rain without an umbrella.")]
        public float moodPerHourWet = -6f;
    }
}
