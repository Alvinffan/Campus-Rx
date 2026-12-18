using System;
using UnityEngine;

namespace CampusRx.Errands
{
    /// <summary>One thing a parcel can hold. Effects apply when it is picked up.</summary>
    [Serializable]
    public sealed class ParcelContent
    {
        public string id;
        [Tooltip("Toast after opening it (parcels.csv), {0} = pickup code.")]
        public string openedKey;
        [Min(0f)] public float weight = 1f;
        public float energy;
        public float mood;
        public int money;
        [Tooltip("Extra crossed-out options in the next weekly test (周测).")]
        [Min(0)] public int testHints;
    }

    /// <summary>快递驿站: how often parcels arrive, opening hours and what can be inside.</summary>
    [CreateAssetMenu(fileName = "ParcelConfig", menuName = "Campus Rx/Errands/Parcel Config")]
    public sealed class ParcelConfig : ScriptableObject
    {
        [Tooltip("First game day a parcel can arrive.")]
        [Min(0)] public int firstDay = 1;
        [Tooltip("Days between parcels (inclusive range).")]
        public Vector2Int everyDays = new Vector2Int(2, 4);
        [Tooltip("Hour the pickup message arrives.")]
        [Range(0, 23)] public int notifyHour = 10;
        [Tooltip("Parcels waiting at once; older ones are kept, new ones skipped beyond this.")]
        [Min(1)] public int maxWaiting = 3;
        [Tooltip("Days a parcel waits before the station reminds you.")]
        [Min(1)] public int reminderAfterDays = 2;
        [Range(0, 23)] public int openHour = 8;
        [Range(1, 24)] public int closeHour = 21;

        public ParcelContent[] contents = Array.Empty<ParcelContent>();

        public bool IsOpenAt(int minuteOfDay) => minuteOfDay >= openHour * 60 && minuteOfDay < closeHour * 60;
    }
}
