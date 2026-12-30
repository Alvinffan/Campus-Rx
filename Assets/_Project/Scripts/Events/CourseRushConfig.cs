using UnityEngine;

namespace CampusRx.Events
{
    /// <summary>抢课: the elective rush at the start of each semester (from semester 2). One card, instant result.</summary>
    [CreateAssetMenu(menuName = "Campus Rx/Events/Course Rush Config", fileName = "CourseRushConfig")]
    public sealed class CourseRushConfig : ScriptableObject
    {
        [Tooltip("First semester with a course rush (semester 1 courses are assigned).")]
        [Min(1)] public int firstSemester = 2;
        [Tooltip("Day of the semester (0 = its first Monday).")]
        [Min(0)] public int dayOfSemester = 0;
        [Tooltip("Class chat reminder (minute of day).")]
        public int reminderMinute = 19 * 60;
        [Tooltip("The system opens; the card shows the first time the player is free after this (minute of day), until midnight.")]
        public int openMinute = 20 * 60;

        [Tooltip("Options: rush.<id> label, rush.<id>.good / .bad results ({0}–{2} = roommates, {3} = the course you got).")]
        public Option[] options =
        {
            new Option { id = "refresh", goodChance = 0.45f, goodMood = 6f, badMood = -2f, energy = -3f },
            new Option { id = "roommate", goodChance = 0.8f, goodMood = 4f, badMood = 0f, energy = 0f, favor = -1 },
            new Option { id = "chill", goodChance = 0.25f, goodMood = 5f, badMood = -1f, energy = 2f },
        };
        [Tooltip("Number of good / bad course names: rush.course.good.0.. / rush.course.bad.0..")]
        [Min(1)] public int goodCourses = 6;
        [Min(1)] public int badCourses = 5;

        [System.Serializable]
        public sealed class Option
        {
            public string id;
            [Range(0f, 1f)] public float goodChance = 0.5f;
            public float goodMood, badMood, energy;
            public int favor;
        }
    }
}
