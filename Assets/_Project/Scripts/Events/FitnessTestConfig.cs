using UnityEngine;

namespace CampusRx.Events
{
    /// <summary>体测: the PE fitness test (1000 m / 800 m) once per autumn semester. One card, instant result.</summary>
    [CreateAssetMenu(menuName = "Campus Rx/Events/Fitness Test Config", fileName = "FitnessTestConfig")]
    public sealed class FitnessTestConfig : ScriptableObject
    {
        [Tooltip("Semesters with a fitness test: semester % 2 == this (1 = autumn).")]
        public int semesterParity = 1;
        [Tooltip("Day of the semester (0 = its first Monday).")]
        [Min(0)] public int dayOfSemester = 10;
        [Tooltip("Class chat reminder (minute of day).")]
        public int reminderMinute = 12 * 60;
        [Tooltip("The system opens; the card shows the first time the player is free after this (minute of day), until midnight.")]
        public int openMinute = 15 * 60;

        [Tooltip("Options: fit.<id> label, fit.<id>.good / .bad results ({0}–{2} = roommates, {3} = your time / grade).")]
        public Option[] options =
        {
            new Option { id = "sprint", goodChance = 0.55f, goodMood = 6f, badMood = -2f, energy = -15f },
            new Option { id = "jog", goodChance = 0.7f, goodMood = 3f, badMood = 1f, energy = -8f },
            new Option { id = "cheat", goodChance = 0.35f, goodMood = 5f, badMood = -3f, energy = -2f, favor = -1 },
        };
        [Tooltip("Number of good / bad grade lines: fit.grade.good.0.. / fit.grade.bad.0..")]
        [Min(1)] public int goodGrades = 4;
        [Min(1)] public int badGrades = 4;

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
