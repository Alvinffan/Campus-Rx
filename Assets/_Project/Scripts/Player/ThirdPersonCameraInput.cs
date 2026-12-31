using CampusRx.Core;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CampusRx.Player
{
    /// <summary>
    /// Drives a CinemachineOrbitalFollow from the "Player/Look" action.
    /// Mouse delta and gamepad stick are scaled separately so both feel right.
    /// Also locks the cursor while playing: Esc frees it, left click locks it again.
    /// </summary>
    [RequireComponent(typeof(CinemachineOrbitalFollow))]
    public sealed class ThirdPersonCameraInput : MonoBehaviour
    {
        [SerializeField] PlayerConfig settings;
        [SerializeField] InputActionAsset inputActions;
        [Tooltip("Optional. While a UI like the phone is open the camera doesn't turn.")]
        [SerializeField] CampusRx.Core.GameSession session;

        CinemachineOrbitalFollow orbital;
        CinemachineCamera cinemachineCamera;
        InputAction lookAction;
        // Side view (GameSession.RequestSideView): swing the orbit to this heading / pitch, cancelled by looking around.
        float? sideYaw;
        float sidePitch;

        void Awake()
        {
            orbital = GetComponent<CinemachineOrbitalFollow>();
            cinemachineCamera = GetComponent<CinemachineCamera>();
            if (settings == null || inputActions == null)
            {
                Debug.LogError($"{nameof(ThirdPersonCameraInput)} on '{name}' needs Settings and Input Actions assigned.", this);
                return;
            }
            lookAction = inputActions.FindActionMap("Player", throwIfNotFound: true).FindAction("Look", throwIfNotFound: true);
            ApplySettings();
        }

        void OnEnable()
        {
            inputActions?.FindActionMap("Player")?.Enable();
            LockCursor(true);
            if (session != null) session.SideViewRequested += OnSideView;
        }

        void OnDisable()
        {
            LockCursor(false);
            if (session != null) session.SideViewRequested -= OnSideView;
        }

        void OnSideView(Vector3 subject)
        {
            if (orbital == null || session == null || session.Player == null || settings == null) return;
            Vector3 d = subject - session.Player.position; d.y = 0f;
            if (d.sqrMagnitude < 0.0001f) return;
            float along = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            float current = orbital.HorizontalAxis.Value;
            // Look across the player→subject line from whichever side is closer to the current view.
            float a = Mathf.DeltaAngle(0f, along + settings.sideViewAngle), b = Mathf.DeltaAngle(0f, along - settings.sideViewAngle);
            // Prefer the side with a clear line from the player to where the camera will sit (a tree there would pull the camera in).
            float Clear(float yaw)
            {
                var back = -(Quaternion.Euler(0f, yaw, 0f) * Vector3.forward);
                var from = session.Player.position + Vector3.up * 1f;
                return Physics.SphereCast(from, 0.25f, back, out var hit, orbital.Radius, ~0, QueryTriggerInteraction.Ignore) ? hit.distance : orbital.Radius;
            }
            float ca = Clear(a), cb = Clear(b);
            if (Mathf.Abs(ca - cb) > 0.3f) sideYaw = ca > cb ? a : b;
            else sideYaw = Mathf.Abs(Mathf.DeltaAngle(current, a)) <= Mathf.Abs(Mathf.DeltaAngle(current, b)) ? a : b;
            sidePitch = Mathf.Clamp(settings.sideViewPitch, settings.cameraPitchRange.x, settings.cameraPitchRange.y);
        }

        /// <summary>Copies distance / pitch limits / FOV from the settings asset onto the camera.</summary>
        public void ApplySettings()
        {
            if (settings == null || orbital == null)
                return;
            orbital.Radius = settings.cameraDistance;
            orbital.VerticalAxis.Range = settings.cameraPitchRange;
            orbital.VerticalAxis.Value = Mathf.Clamp(orbital.VerticalAxis.Value, settings.cameraPitchRange.x, settings.cameraPitchRange.y);
            if (cinemachineCamera != null)
                cinemachineCamera.Lens.FieldOfView = settings.cameraFieldOfView;
        }

        void Update()
        {
            HandleCursor();
            bool canLook = lookAction != null && Cursor.lockState == CursorLockMode.Locked && (session == null || !session.UiOpen);
            Vector2 look = canLook ? lookAction.ReadValue<Vector2>() : Vector2.zero;
            if (sideYaw is float target && orbital != null && settings != null)
            {
                if (look.sqrMagnitude > 0.01f) sideYaw = null; // the player takes the camera back
                else
                {
                    float step = settings.sideViewTurnSpeed * Time.deltaTime;
                    orbital.HorizontalAxis.Value = Mathf.MoveTowardsAngle(orbital.HorizontalAxis.Value, target, step);
                    orbital.VerticalAxis.Value = Mathf.MoveTowards(orbital.VerticalAxis.Value, sidePitch, step * 0.4f);
                    if (Mathf.Abs(Mathf.DeltaAngle(orbital.HorizontalAxis.Value, target)) < 0.5f) sideYaw = null;
                    return;
                }
            }
            if (!canLook)
                return;
            bool fromMouse = lookAction.activeControl?.device is Pointer;
            Vector2 delta = fromMouse
                ? look * (settings.mouseSensitivity * GameSettings.MouseSensitivity)
                : look * (settings.gamepadLookSpeed * GameSettings.MouseSensitivity * Time.deltaTime);
            if (settings.invertY != GameSettings.InvertY)
                delta.y = -delta.y;

            orbital.HorizontalAxis.Value = Mathf.Repeat(orbital.HorizontalAxis.Value + delta.x + 180f, 360f) - 180f;
            orbital.VerticalAxis.Value = Mathf.Clamp(orbital.VerticalAxis.Value - delta.y,
                settings.cameraPitchRange.x, settings.cameraPitchRange.y);
        }

        void HandleCursor()
        {
            var keyboard = Keyboard.current;
            var mouse = Mouse.current;
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
                LockCursor(false);
            else if (mouse != null && mouse.leftButton.wasPressedThisFrame && Cursor.lockState != CursorLockMode.Locked && (session == null || !session.UiOpen))
                LockCursor(true);
        }

        static void LockCursor(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

#if UNITY_EDITOR
        void OnValidate()
        {
            if (Application.isPlaying)
            {
                orbital = GetComponent<CinemachineOrbitalFollow>();
                cinemachineCamera = GetComponent<CinemachineCamera>();
                ApplySettings();
            }
        }
#endif
    }
}
