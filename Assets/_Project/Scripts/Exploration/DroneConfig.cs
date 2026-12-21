using UnityEngine;

namespace CampusRx.Exploration
{
    /// <summary>无人机航拍 (Data/Exploration/DroneConfig.asset): flight, battery, range and photo rules.</summary>
    [CreateAssetMenu(menuName = "Campus Rx/Exploration/Drone Config", fileName = "DroneConfig")]
    public sealed class DroneConfig : ScriptableObject
    {
        [Header("Shop")]
        [Tooltip("Shop item id (Gear) that unlocks the drone.")]
        public string shopItemId = "drone";
        [Tooltip("Collectible set the aerial photos go into.")]
        public string photoSetId = "aerial";

        [Header("Controls")]
        public string toggleBinding = "<Keyboard>/g";
        public string toggleBindingGamepad = "<Gamepad>/dpad/down";
        public string ascendBinding = "<Keyboard>/space";
        public string ascendBindingGamepad = "<Gamepad>/rightTrigger";
        public string descendBinding = "<Keyboard>/c";
        public string descendBindingGamepad = "<Gamepad>/leftTrigger";
        public string photoBinding = "<Keyboard>/f";
        public string photoBindingGamepad = "<Gamepad>/buttonWest";
        [Tooltip("Degrees per mouse count; the stick uses lookSpeedGamepad degrees per second.")]
        public float mouseSensitivity = 0.12f;
        public float lookSpeedGamepad = 90f;
        [Tooltip("Camera tilt limits (degrees, positive = looking down).")]
        public Vector2 pitchRange = new Vector2(-15f, 85f);

        [Header("Flight")]
        [Min(1f)] public float speed = 13f;
        [Min(0.5f)] public float climbSpeed = 7f;
        [Tooltip("How fast the drone reaches the wanted velocity (1/s).")]
        [Min(0.1f)] public float acceleration = 3f;
        [Tooltip("Highest flight (m above the ground plane).")]
        [Min(5f)] public float maxAltitude = 120f;
        [Tooltip("Keeps at least this far above whatever is below (m).")]
        [Min(0.3f)] public float groundClearance = 1.2f;
        [Tooltip("Furthest the drone may fly from the player (m, horizontal).")]
        [Min(20f)] public float maxRange = 320f;
        [Min(0.1f)] public float collisionRadius = 0.45f;
        public float rotorSpinDegreesPerSecond = 2400f;
        [Tooltip("Body tilt per m/s of speed (degrees).")]
        public float tiltPerSpeed = 1.4f;

        [Header("Battery (real seconds)")]
        [Min(10f)] public float batterySeconds = 240f;
        [Tooltip("Seconds on the ground to recharge from empty.")]
        [Min(5f)] public float rechargeSeconds = 90f;
        [Range(0f, 1f)] public float minBatteryToLaunch = 0.15f;
        [Range(0f, 1f)] public float lowBatteryWarning = 0.15f;

        [Header("Photos")]
        [Tooltip("The drone must be at least this much higher than the target (m).")]
        [Min(0f)] public float photoMinHeight = 25f;
        [Tooltip("Target no further than this from the drone (m).")]
        [Min(10f)] public float photoMaxDistance = 240f;
        [Tooltip("Target within this angle of the view centre (degrees).")]
        [Range(2f, 40f)] public float photoFrameAngle = 16f;
    }
}
