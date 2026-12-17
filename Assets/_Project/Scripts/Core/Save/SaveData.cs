using System;
using System.Collections.Generic;
using UnityEngine;

namespace CampusRx.Core
{
    /// <summary>Everything written to the save file (JsonUtility). Add fields at the end and bump <see cref="CurrentVersion"/>.</summary>
    [Serializable]
    public sealed class SaveData
    {
        public const int CurrentVersion = 1;

        public int version;
        public GameTime time;
        public PlayerStats stats;
        public List<AttendanceRecord> attended = new List<AttendanceRecord>();

        [Header("Where the player wakes up")]
        public bool hasWakePoint;
        public string wakePlaceId;
        public Vector3 wakePosition;
        public float wakeYaw;
    }
}
