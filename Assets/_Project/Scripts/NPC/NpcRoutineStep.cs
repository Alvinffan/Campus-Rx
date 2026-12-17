using System;
using CampusRx.Core;
using UnityEngine;

namespace CampusRx.NPC
{
    /// <summary>
    /// One entry of an <see cref="NpcRoutine"/>: from <see cref="start"/> on the given <see cref="days"/>,
    /// until the next applicable step, the NPC heads for <see cref="target"/>.
    /// </summary>
    [Serializable]
    public sealed class NpcRoutineStep
    {
        [Tooltip("Debug name only (not shown to players).")]
        public string id;
        public ClockTime start;
        public WeekdayMask days = WeekdayMask.All;
        public NpcTargetKind target = NpcTargetKind.Place;
        [Tooltip("Place: the place id. AttendClass with fallback Place: the fallback place id.")]
        public string placeId;
        [Tooltip("RandomPlace (or AttendClass with fallback RandomPlace): one is picked per NPC per day.")]
        public string[] placeIds;
        [Tooltip("AttendClass only: where to go when there is no class (or the NPC skips it). AttendClass here means Home.")]
        public NpcTargetKind fallback = NpcTargetKind.Home;
        [Tooltip("For buildings you can't enter: walk to the entrance and disappear as if going in. Off = hang around the entrance (e.g. the gate).")]
        public bool enterBuilding = true;

        public NpcRoutineStep() { }

        public NpcRoutineStep(string id, int hour, int minute, WeekdayMask days, NpcTargetKind target,
            string placeId = null, string[] placeIds = null, NpcTargetKind fallback = NpcTargetKind.Home, bool enterBuilding = true)
        {
            this.id = id;
            start = new ClockTime(hour, minute);
            this.days = days;
            this.target = target;
            this.placeId = placeId;
            this.placeIds = placeIds;
            this.fallback = fallback;
            this.enterBuilding = enterBuilding;
        }
    }
}
