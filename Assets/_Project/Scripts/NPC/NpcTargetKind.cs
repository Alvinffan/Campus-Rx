namespace CampusRx.NPC
{
    /// <summary>What a routine step sends the NPC to.</summary>
    public enum NpcTargetKind
    {
        /// <summary>The NPC's own dorm (assigned by <see cref="NpcPopulation"/>).</summary>
        Home,
        /// <summary>One fixed place id (<see cref="NpcRoutineStep.placeId"/>).</summary>
        Place,
        /// <summary>One of <see cref="NpcRoutineStep.placeIds"/>, picked per NPC per day.</summary>
        RandomPlace,
        /// <summary>The class running (or about to start) in the ClassSchedule; otherwise the step's fallback.</summary>
        AttendClass,
        /// <summary>Random points on a ring around 明镜湖 (see <see cref="NpcPopulation"/>).</summary>
        Lake,
    }
}
