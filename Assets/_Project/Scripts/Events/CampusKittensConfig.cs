using UnityEngine;

namespace CampusRx.Events
{
    /// <summary>校园猫生小猫: one week each spring semester a box of kittens sits by the library. One card per day.</summary>
    [CreateAssetMenu(menuName = "Campus Rx/Events/Campus Kittens Config", fileName = "CampusKittensConfig")]
    public sealed class CampusKittensConfig : ScriptableObject
    {
        [Tooltip("Semesters with kittens: semester % 2 == this (0 = spring).")]
        public int semesterParity = 0;
        [Tooltip("Week of the semester (0 = first) when the box is out; week 2 follows the cherry blossom.")]
        [Min(0)] public int weekOfSemester = 2;
        [Tooltip("The box is out from this minute of day on the week's first day (dorm chat message then).")]
        public int fromMinute = 12 * 60;
        [Tooltip("Number of kitten names: kitten.name.0.. (three are picked for the name card).")]
        [Min(3)] public int names = 10;

        [Tooltip("Options: kitten.<id> label, kitten.<id>.result ({0}–{2} roommates, {3}–{5} three names).")]
        public Option[] options =
        {
            new Option { id = "name", mood = 4f },
            new Option { id = "food", mood = 6f, money = -8 },
            new Option { id = "photo", mood = 3f },
        };

        [System.Serializable]
        public sealed class Option
        {
            public string id;
            public float mood;
            public int money;
        }
    }
}
