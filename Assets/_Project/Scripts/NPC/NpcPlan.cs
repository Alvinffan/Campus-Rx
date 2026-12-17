using System;

namespace CampusRx.NPC
{
    /// <summary>Where an NPC should be right now, resolved from its routine. Immutable, allocation-free.</summary>
    public readonly struct NpcPlan
    {
        /// <summary>Place id to go to, or null for the lake / no plan.</summary>
        public readonly string PlaceId;
        public readonly bool IsLake;
        /// <summary>Disappear at the entrance of a non-enterable building.</summary>
        public readonly bool EnterBuilding;
        /// <summary>Sitting in class: idle much longer between moves.</summary>
        public readonly bool InClass;
        /// <summary>Index of the routine step that produced this plan (debug).</summary>
        public readonly int StepIndex;

        public NpcPlan(string placeId, bool isLake, bool enterBuilding, bool inClass, int stepIndex)
        {
            PlaceId = placeId;
            IsLake = isLake;
            EnterBuilding = enterBuilding;
            InClass = inClass;
            StepIndex = stepIndex;
        }

        public static NpcPlan None => new NpcPlan(null, false, false, false, -1);
        public static NpcPlan Lake(int stepIndex) => new NpcPlan(null, true, false, false, stepIndex);
        public static NpcPlan Place(string placeId, bool enterBuilding, bool inClass, int stepIndex)
            => new NpcPlan(placeId, false, enterBuilding, inClass, stepIndex);

        public bool IsValid => IsLake || !string.IsNullOrEmpty(PlaceId);

        /// <summary>True if both plans send the NPC to the same spot (so no re-route is needed).</summary>
        public bool SameDestination(in NpcPlan other) =>
            IsLake == other.IsLake && EnterBuilding == other.EnterBuilding && InClass == other.InClass &&
            string.Equals(PlaceId, other.PlaceId, StringComparison.Ordinal);

        public override string ToString() => IsLake ? "lake" : (PlaceId ?? "none") + (InClass ? " (class)" : "");
    }
}
