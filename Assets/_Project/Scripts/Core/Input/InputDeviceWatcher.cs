using UnityEngine;
using UnityEngine.InputSystem;

namespace CampusRx.Core
{
    /// <summary>
    /// On Game Systems: notices whether the player last used a gamepad or keyboard / mouse (key hints switch with it,
    /// see <see cref="InputGlyphs"/>) and applies the player's rebound keys (<see cref="KeyBindings"/>) to the input actions.
    /// </summary>
    public sealed class InputDeviceWatcher : MonoBehaviour
    {
        [SerializeField] InputActionAsset inputActions;
        [Tooltip("Stick deflection that counts as using the gamepad.")]
        [SerializeField, Range(0.1f, 0.9f)] float stickThreshold = 0.45f;
        [Tooltip("Mouse movement (pixels per frame) that counts as using keyboard / mouse.")]
        [SerializeField, Min(0f)] float mouseThreshold = 3f;

        void OnEnable()
        {
            KeyBindings.Changed += ApplyBindings;
            ApplyBindings();
        }

        void OnDisable() => KeyBindings.Changed -= ApplyBindings;

        void ApplyBindings()
        {
            if (inputActions == null) return;
            foreach (var e in KeyBindings.All)
                if (e.actionPath != null)
                    KeyBindings.ApplyTo(inputActions.FindAction(e.actionPath, throwIfNotFound: false), e.id);
        }

        void Update()
        {
            var pad = Gamepad.current;
            if (pad != null && pad.wasUpdatedThisFrame && !InputGlyphs.UsingGamepad)
            {
                bool used = pad.buttonSouth.isPressed || pad.buttonEast.isPressed || pad.buttonNorth.isPressed || pad.buttonWest.isPressed
                            || pad.startButton.isPressed || pad.selectButton.isPressed || pad.leftShoulder.isPressed || pad.rightShoulder.isPressed
                            || pad.leftTrigger.isPressed || pad.rightTrigger.isPressed
                            || pad.dpad.ReadValue().sqrMagnitude > 0.25f
                            || pad.leftStick.ReadValue().sqrMagnitude > stickThreshold * stickThreshold
                            || pad.rightStick.ReadValue().sqrMagnitude > stickThreshold * stickThreshold;
                if (used) InputGlyphs.SetGamepad(true);
            }
            if (!InputGlyphs.UsingGamepad) return;
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            if ((kb != null && kb.anyKey.wasPressedThisFrame)
                || (mouse != null && (mouse.leftButton.wasPressedThisFrame || mouse.delta.ReadValue().sqrMagnitude > mouseThreshold * mouseThreshold)))
                InputGlyphs.SetGamepad(false);
        }

#if UNITY_EDITOR
        public void Configure(InputActionAsset actions) => inputActions = actions;
#endif
    }
}
