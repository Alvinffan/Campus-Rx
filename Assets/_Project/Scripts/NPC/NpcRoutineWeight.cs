using System;
using UnityEngine;

namespace CampusRx.NPC
{
    /// <summary>A routine and how likely a spawned NPC is to follow it.</summary>
    [Serializable]
    public sealed class NpcRoutineWeight
    {
        public NpcRoutine routine;
        [Min(0f)] public float weight = 1f;
    }
}
