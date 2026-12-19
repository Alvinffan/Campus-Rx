using UnityEngine;

namespace CampusRx.Core
{
    /// <summary>Defaults, options and look of the settings menu (Data/Core/SettingsConfig.asset).</summary>
    [CreateAssetMenu(fileName = "SettingsConfig", menuName = "Campus Rx/Settings Config")]
    public sealed class SettingsConfig : ScriptableObject
    {
        [Header("Defaults (also used by Reset To Defaults)")]
        [Range(0f, 1f)] public float masterVolume = 1f;
        [Range(0f, 1f)] public float musicVolume = 0.8f;
        [Range(0f, 1f)] public float effectsVolume = 0.8f;
        [Range(0f, 1f)] public float ambienceVolume = 0.8f;
        [Tooltip("Multiplier on PlayerConfig.mouseSensitivity / gamepadLookSpeed.")]
        public float mouseSensitivity = 1f;
        public bool invertY;
        public bool fullscreen = true;
        public bool vSync = true;
        [Tooltip("Index into frameCaps.")]
        public int frameCapIndex = 3;
        public bool shadows = true;
        [Tooltip("Mirror reflections of buildings and trees in the lakes (renders the scene a second time at half resolution).")]
        public bool waterReflections = true;
        [Tooltip("Index into viewDistances.")]
        public int viewDistanceIndex = 1;
        public bool tutorialHints = true;
        [Tooltip("Glowing guide line on the ground to the current target (next class / errand / quest).")]
        public bool navigationLine = true;

        [Header("Options")]
        [Tooltip("Volume change per left/right press.")]
        [Range(0.01f, 0.5f)] public float volumeStep = 0.1f;
        public Vector2 sensitivityRange = new Vector2(0.25f, 3f);
        public float sensitivityStep = 0.25f;
        [Tooltip("Frame rate caps; 0 = unlimited.")]
        public int[] frameCaps = { 30, 60, 120, 0 };
        [Tooltip("Camera far clip per view distance option (near / medium / far), metres.")]
        public float[] viewDistances = { 400f, 1000f, 1500f };

        [Header("Look")]
        public Vector2 panelSize = new Vector2(760f, 950f);
        [Min(8)] public int titleFontSize = 40;
        [Min(8)] public int rowFontSize = 28;
        [Min(8)] public int hintFontSize = 22;
        [Min(10f)] public float rowHeight = 46f;
        public Color backdropColor = new Color(0f, 0f, 0f, 0.55f);
        public Color panelColor = new Color(0.10f, 0.12f, 0.14f, 0.94f);
        public Color textColor = new Color(0.93f, 0.94f, 0.95f, 1f);
        public Color valueColor = new Color(1f, 0.82f, 0.42f, 1f);
        public Color mutedColor = new Color(0.65f, 0.68f, 0.72f, 1f);
        public Color selectedColor = new Color(0.25f, 0.50f, 0.42f, 0.85f);
    }
}
