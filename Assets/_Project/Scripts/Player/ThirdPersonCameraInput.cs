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
        }

        void OnDisable() => LockCursor(false);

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
            if (lookAction == null || Cursor.lockState != CursorLockMode.Locked || (session != null && session.UiOpen))
                return;

            Vector2 look = lookAction.ReadValue<Vector2>();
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
