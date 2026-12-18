using UnityEngine;

namespace CampusRx.Quests
{
    /// <summary>The list of side quests and how their markers look. Data/Quests/QuestConfig.asset.</summary>
    [CreateAssetMenu(fileName = "QuestConfig", menuName = "Campus Rx/Quest Config")]
    public sealed class QuestConfig : ScriptableObject
    {
        public QuestDefinition[] quests = new QuestDefinition[0];

        [Header("Marker")]
        public Material markerMaterial;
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
