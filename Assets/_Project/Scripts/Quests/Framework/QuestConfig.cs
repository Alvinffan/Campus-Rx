using UnityEngine;

namespace CampusRx.Quests
{
    /// <summary>The list of side quests and how their markers look. Data/Quests/QuestConfig.asset.</summary>
    [CreateAssetMenu(fileName = "QuestConfig", menuName = "Campus Rx/Quest Config")]
    public sealed class QuestConfig : ScriptableObject
    {
        public QuestDefinition[] quests = new QuestDefinition[0];

        [Header("Pacing (开局节奏)")]
        [Tooltip("At least this many game minutes between two side-quest offers (later ones wait their turn).")]
        [Min(0)] public int sideOfferGapMinutes = 90;
        [Tooltip("On the first day, side quests wait until the first class is attended — or until this time at the latest.")]
        public CampusRx.Core.ClockTime firstDayHoldUntil = new CampusRx.Core.ClockTime(12, 0);

        [Header("Marker")]
        public Material markerMaterial;
        [Tooltip("Second marker for the main story (主线), shown when a side quest holds the regular marker.")]
        public Material mainMarkerMaterial;
        [Tooltip("Sideways offset of the main-story marker when both markers are at the same place, metres.")]
        public float mainMarkerSideOffset = 1.4f;
        [Tooltip("Marker size, metres.")]
        [Min(0.05f)] public float markerSize = 0.35f;
        [Tooltip("Height of the marker above the ground, metres.")]
        public float markerHeight = 1.6f;
        [Tooltip("Metres from the place entrance toward the outside, so the marker is not inside a wall.")]
        public float markerOutset = 1.2f;
        public float markerSpinDegreesPerSecond = 90f;
        public float markerBobAmplitude = 0.12f;
    }
}
