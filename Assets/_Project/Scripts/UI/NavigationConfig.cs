using UnityEngine;

namespace CampusRx.UI
{
    /// <summary>Tuning for the ground guide line (导航引导线).</summary>
    [CreateAssetMenu(menuName = "Campus Rx/UI/Navigation Config", fileName = "NavigationConfig")]
    public sealed class NavigationConfig : ScriptableObject
    {
        [Tooltip("Guide to the class when it is running or starts within this many minutes (it wins over errands / quests).")]
        [Min(0)] public int classLeadMinutes = 20;
        [Tooltip("Seconds between path updates.")]
        [Min(0.1f)] public float refreshSeconds = 0.4f;
        [Tooltip("Hide the line this close to the target (m).")]
        [Min(0.5f)] public float hideWithin = 4f;
        [Tooltip("Line starts this far ahead of the player (m) so it doesn't sit under their feet.")]
        [Min(0f)] public float startAhead = 0.8f;
        [Tooltip("The line is resampled onto the NavMesh every this many metres (follows bridges and slopes).")]
        [Min(0.5f)] public float sampleSpacing = 1.5f;
        public float heightOffset = 0.12f;
        [Min(0.05f)] public float width = 0.35f;
        [Tooltip("Arrow texture repeats per metre.")]
        [Min(0.05f)] public float arrowsPerMetre = 1.2f;
        [Tooltip("Arrow scroll speed (texture repeats per second).")]
        public float scrollSpeed = 1.2f;
        public Color color = new Color(0.25f, 0.85f, 0.95f, 1f);
        [Tooltip("Input System path for the on/off key.")]
        public string toggleBinding = "<Keyboard>/n";
        public string toggleBindingGamepad = "<Gamepad>/dpad/up";
    }
}
