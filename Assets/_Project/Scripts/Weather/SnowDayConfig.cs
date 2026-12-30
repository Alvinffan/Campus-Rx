using CampusRx.Core;
using CampusRx.Events;
using UnityEngine;

namespace CampusRx.Weather
{
    /// <summary>初雪: one snow day a year (autumn semesters, final week), the campus white, a snowball fight card.</summary>
    [CreateAssetMenu(menuName = "Campus Rx/Weather/Snow Day Config", fileName = "SnowDayConfig")]
    public sealed class SnowDayConfig : ScriptableObject
    {
        [Tooltip("Semester number % 2 that snows (game starts with semester 1 = autumn).")]
        [Range(0, 1)] public int semesterParity = 1;
        [Tooltip("Week of the semester; 0 = the last week (final week).")]
        [Min(0)] public int week = 0;
        public Weekday weekday = Weekday.Wednesday;

        [Tooltip("Snow is falling between these minutes of the day (the ground is white all day).")]
        public Vector2Int fallMinutes = new Vector2Int(5 * 60, 13 * 60);
        [Min(0)] public float flakesPerSecond = 900f;
        [Tooltip("Real seconds for the snowfall to fade in / out.")]
        [Min(0.1f)] public float fadeSeconds = 4f;
        [Tooltip("Overcast sky while it snows (DayLighting.Overcast).")]
        [Range(0, 1)] public float overcast = 0.45f;

        [Tooltip("Minute of the day a roommate shouts in the dorm chat.")]
        public int chatMinute = 7 * 60 + 15;
        [Tooltip("The snowball fight can be played from / until (minute of day).")]
        public Vector2Int playMinutes = new Vector2Int(7 * 60, 18 * 60);
        [Tooltip("Mood the first time you step outside on a snow day.")]
        public float firstLookMood = 3f;

        [Tooltip("The snowball-fight card; text in snow.csv: snow.fight.title / .text / .<option> / .<option>.result. Option 'snowman' leaves your snowman by the dorm.")]
        public HomeBreakCard card = new HomeBreakCard("fight", 1,
            new HomeBreakOption("sneak", 0, 0, 6f, -6f),
            new HomeBreakOption("snowman", 0, 0, 5f, -3f),
            new HomeBreakOption("angel", 0, 0, 4f, -2f));
    }
}
