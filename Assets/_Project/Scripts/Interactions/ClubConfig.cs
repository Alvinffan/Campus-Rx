using System;
using UnityEngine;

namespace CampusRx.Interactions
{
    /// <summary>Student clubs that perform on the club stage. Data/Interactions/ClubConfig.asset.</summary>
    [CreateAssetMenu(fileName = "ClubConfig", menuName = "Campus Rx/Interactions/Club Config")]
    public sealed class ClubConfig : ScriptableObject
    {
        [Serializable]
        public sealed class Club
        {
            public string id = "band";
            public string nameKey = "club.band.name";
            [Tooltip("Rhythm song ids played in turn (RhythmConfig.songs), or a mode name (band / dub) for a random one.")]
            public string[] songs = { "band" };
            [Range(0, 23)] public int openFromHour = 12;
            [Range(1, 24)] public int openToHour = 22;
            [Min(1)] public int playsPerDay = 2;
            [Tooltip("Energy needed to perform.")]
            [Min(0f)] public float minEnergy = 15f;
            [Tooltip("Game minutes that pass during one performance (rehearsal and show).")]
            [Min(0)] public int minutesPerPerformance = 45;
            [Tooltip("Mood bonus for joining.")]
            public float joinMood = 3f;
        }

        public Club[] clubs =
        {
            new Club { id = "band", nameKey = "club.band.name", songs = new[] { "band_folk", "band_rock", "band_ballad" } },
            new Club { id = "dub", nameKey = "club.dub.name", songs = new[] { "dub_drama", "dub_docu" }, openFromHour = 10, minutesPerPerformance = 30 },
        };

        public Club Find(string id)
        {
            foreach (var c in clubs)
                if (c != null && c.id == id)
                    return c;
            return null;
        }
    }
}
