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
        [Tooltip("Extra wind on grass and leaves during a shower (CampusRx/Foliage, multiplier = 1 + this × rain).")]
        [Range(0f, 4f)] public float rainWindBoost = 1.2f;
        [Range(0f, 1f)] public float volume = 0.45f;
        [Tooltip("Rain sound indoors (muffled), fraction of the outdoor volume.")]
        [Range(0f, 1f)] public float indoorVolume = 0.3f;

        [Header("Getting wet")]
        [Tooltip("Mood per game hour outdoors in the rain without an umbrella.")]
        public float moodPerHourWet = -6f;

        [Header("NPCs")]
        [Tooltip("Fraction of NPCs who carry an umbrella and open it outdoors in the rain.")]
        [Range(0f, 1f)] public float npcUmbrellaChance = 0.75f;
        [Tooltip("NPC umbrella canopy colours, one picked per NPC.")]
        public Color[] npcUmbrellaColors =
        {
            new Color(0.22f, 0.30f, 0.52f), new Color(0.12f, 0.12f, 0.14f), new Color(0.72f, 0.20f, 0.22f),
            new Color(0.95f, 0.78f, 0.30f), new Color(0.40f, 0.62f, 0.55f), new Color(0.85f, 0.55f, 0.65f),
            new Color(0.88f, 0.88f, 0.86f),
        };
    }
}
