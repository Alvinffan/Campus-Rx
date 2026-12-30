using CampusRx.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CampusRx.Player
{
    /// <summary>
    /// Third-person walk / sprint / jump using a CharacterController.
    /// Movement is relative to the camera, and the character turns to face where it moves.
    /// Reads the "Player" action map (Move, Sprint, Jump) from the project's Input Actions asset.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class PlayerController : MonoBehaviour
    {
        [SerializeField] PlayerConfig settings;
        [SerializeField] InputActionAsset inputActions;
        [Tooltip("Camera used to decide which way is 'forward'. Defaults to Camera.main.")]
        [SerializeField] Transform cameraTransform;
        [Tooltip("Optional. While the session is busy (sleeping, in class) movement input is ignored.")]
        [SerializeField] GameSession session;

        CharacterController controller;
        InputAction moveAction;
        InputAction sprintAction;
        InputAction jumpAction;

        float currentSpeed;
        float verticalVelocity;
        float turnVelocity;

        /// <summary>Horizontal speed this frame, m/s. Useful for animation later.</summary>
        public float CurrentSpeed => currentSpeed;
        public bool IsGrounded => controller != null && controller.isGrounded;

        void Awake()
        {
            controller = GetComponent<CharacterController>();
            if (settings == null)
                Debug.LogError($"{nameof(PlayerController)} on '{name}' has no {nameof(PlayerConfig)} assigned.", this);
            if (inputActions == null)
            {
                Debug.LogError($"{nameof(PlayerController)} on '{name}' has no Input Actions asset assigned.", this);
                return;
            }

            var map = inputActions.FindActionMap("Player", throwIfNotFound: true);
            moveAction = map.FindAction("Move", throwIfNotFound: true);
            sprintAction = map.FindAction("Sprint", throwIfNotFound: true);
            jumpAction = map.FindAction("Jump", throwIfNotFound: true);
        }

        void OnEnable() => inputActions?.FindActionMap("Player")?.Enable();
        void OnDisable() => inputActions?.FindActionMap("Player")?.Disable();

        /// <summary>Walking speed multiplier (the bike sets it; 1 = on foot).</summary>
        public float SpeedMultiplier { get; set; } = 1f;
        /// <summary>No sprinting (set while ill, see CampusRx.Health.SicknessService).</summary>
        public bool SprintBlocked { get; set; }

        /// <summary>Scripted walking (promo recording, cutscenes): a world-space direction to walk in at walking
        /// speed, ignoring the player's input; null = normal control.</summary>
        public Vector3? AutoMove { get; set; }

        /// <summary>With <see cref="AutoMove"/>: sprint instead of walk (automation).</summary>
        public bool AutoSprint { get; set; }

        void Start()
        {
            if (cameraTransform == null && Camera.main != null)
                cameraTransform = Camera.main.transform;
        }

        void Update()
        {
            if (settings == null || moveAction == null)
                return;

            float dt = Time.deltaTime;
            bool busy = session != null && session.InputLocked;
            Vector2 input = busy ? Vector2.zero : Vector2.ClampMagnitude(moveAction.ReadValue<Vector2>(), 1f);
            bool sprinting = !busy && !SprintBlocked && sprintAction.IsPressed();
            float? autoYaw = null;
            if (AutoMove is Vector3 auto && new Vector2(auto.x, auto.z).sqrMagnitude > 0.0001f)
            {
                input = Vector2.up;
                sprinting = AutoSprint && !SprintBlocked;
                autoYaw = Mathf.Atan2(auto.x, auto.z) * Mathf.Rad2Deg;
            }

            // Speed: ease toward target so starts/stops don't feel robotic.
            bool boosted = SpeedMultiplier > 1.001f; // on the bike: steady pedalling, no sprint
            float targetSpeed = input.sqrMagnitude > 0.0001f
                ? (boosted ? settings.walkSpeed * SpeedMultiplier : sprinting ? settings.sprintSpeed : settings.walkSpeed) * input.magnitude
                : 0f;
            currentSpeed = Mathf.MoveTowards(currentSpeed, targetSpeed, settings.acceleration * dt);

            // Direction: camera-relative on the ground plane.
            Vector3 moveDir = Vector3.zero;
            if (input.sqrMagnitude > 0.0001f)
            {
                float camYaw = autoYaw ?? (cameraTransform != null ? cameraTransform.eulerAngles.y : 0f);
                float targetYaw = Mathf.Atan2(input.x, input.y) * Mathf.Rad2Deg + camYaw;
                float yaw = Mathf.SmoothDampAngle(transform.eulerAngles.y, targetYaw, ref turnVelocity, settings.turnSmoothTime);
                transform.rotation = Quaternion.Euler(0f, yaw, 0f);
                moveDir = Quaternion.Euler(0f, targetYaw, 0f) * Vector3.forward;
            }

            // Vertical: gravity + jump.
            if (controller.isGrounded)
            {
                if (verticalVelocity < 0f)
                    verticalVelocity = settings.groundedStickForce;
                if (!busy && jumpAction.WasPressedThisFrame())
                    verticalVelocity = Mathf.Sqrt(settings.jumpHeight * -2f * settings.gravity);
            }
            verticalVelocity += settings.gravity * dt;

            Vector3 velocity = moveDir * currentSpeed + Vector3.up * verticalVelocity;
            controller.Move(velocity * dt);
        }
    }
}
