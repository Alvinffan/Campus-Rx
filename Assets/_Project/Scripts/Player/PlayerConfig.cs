using UnityEngine;

namespace CampusRx.Player
{
    /// <summary>
    /// All tunable numbers for player movement and the follow camera.
    /// Edit the asset in Assets/_Project/Data/Player/, never hard-code these in scripts.
    /// </summary>
    [CreateAssetMenu(fileName = "PlayerConfig", menuName = "Campus Rx/Player Config")]
    public sealed class PlayerConfig : ScriptableObject
    {
        [Header("Movement (m/s)")]
        [Tooltip("Normal walking speed. Dorm -> teaching building should take 60-90 s at this speed.")]
        [Min(0f)] public float walkSpeed = 2.2f;
        [Min(0f)] public float sprintSpeed = 5.0f;
        [Tooltip("How fast speed changes, in m/s per second.")]
        [Min(0.01f)] public float acceleration = 12f;
        [Tooltip("Seconds to turn toward the move direction. Lower = snappier.")]
        [Min(0f)] public float turnSmoothTime = 0.1f;

        [Header("Jump & Gravity")]
        [Min(0f)] public float jumpHeight = 1.0f;
        [Tooltip("Negative value, m/s^2.")]
        public float gravity = -20f;
        [Tooltip("Small downward force that keeps the character glued to slopes and stairs.")]
        public float groundedStickForce = -2f;

        [Header("Camera")]
        [Tooltip("Degrees of camera turn per pixel of mouse movement.")]
        [Min(0f)] public float mouseSensitivity = 0.12f;
        [Tooltip("Degrees per second at full gamepad stick.")]
        [Min(0f)] public float gamepadLookSpeed = 160f;
        public bool invertY = false;
        [Tooltip("Distance from camera to player, metres.")]
        [Min(0.5f)] public float cameraDistance = 3.8f;
        [Tooltip("Lowest / highest camera pitch, degrees.")]
        public Vector2 cameraPitchRange = new Vector2(-10f, 60f);
        [Range(20f, 90f)] public float cameraFieldOfView = 55f;
        [Tooltip("Side view (petting a cat …): camera heading this many degrees off the player→subject line.")]
        [Range(30f, 120f)] public float sideViewAngle = 75f;
        [Tooltip("Side view pitch, degrees (lower = more from the side).")]
        public float sideViewPitch = 18f;
        [Tooltip("How fast the camera swings into the side view, degrees per second.")]
        [Min(10f)] public float sideViewTurnSpeed = 220f;

        [Header("Interaction")]
        [Tooltip("How close an interactable must be, metres.")]
        [Min(0.5f)] public float interactRadius = 2.0f;
        [Tooltip("How far off the facing direction an interactable may be, degrees.")]
        [Range(10f, 180f)] public float interactMaxAngle = 75f;

        [Tooltip("Hide the player's body (shadow stays) when the camera is closer than this to the head, metres.")]
        [Min(0f)] public float hideBodyCameraDistance = 0.9f;
    }
}

// Tunable values live in Assets/_Project/Data/Player/PlayerConfig.asset
