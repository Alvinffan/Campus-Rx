using CampusRx.Core;
using CampusRx.Shop;
using CampusRx.UI;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace CampusRx.Exploration
{
    /// <summary>
    /// 无人机航拍: with the drone from the 校园超市, G (or d-pad down) launches it outdoors and the view switches to
    /// its camera (a CinemachineCamera that outranks the follow camera while flying). WASD / left stick fly,
    /// mouse / right stick turn and tilt, Space / C (triggers) climb and sink, F (X / □) takes a photo, G lands.
    /// The player stands still meanwhile (<see cref="GameSession.SetUiOpen"/>). A battery limits each flight and
    /// recharges on the ground; the drone stays within <see cref="DroneConfig.maxRange"/> of the player and
    /// won't fly through walls. Photo targets (校园地标) count when one is near the middle of the frame and the
    /// drone is high enough above it: they go into the "aerial" collectible set (phone 收藏).
    /// </summary>
    public sealed class DronePilot : MonoBehaviour
    {
        [SerializeField] GameSession session;
        [SerializeField] ShopService shop;
        [SerializeField] CollectibleService collectibles;
        [SerializeField] DroneConfig config;
        [SerializeField] HudStyle style;
        [SerializeField] InputActionAsset inputActions;
        [SerializeField] Transform drone;
        [SerializeField] Transform[] rotors;
        [SerializeField] CinemachineCamera droneCamera;
        [SerializeField] string[] targetIds = new string[0];
        [SerializeField] Transform[] targetPoints = new Transform[0];

        InputAction toggleAction, ascendAction, descendAction, photoAction, moveAction, lookAction;
        bool flying;
        float battery = 1f, yaw, pitch, hudTimer, rangeToastTimer;
        bool lowWarned;
        Vector3 velocity;
        string framedId;
        bool framedTooLow;

        GameObject hudRoot;
        Text statusText, frameText, helpText;
        readonly System.Collections.Generic.List<Image> frameImages = new System.Collections.Generic.List<Image>();
        Font font;
        bool ownsFont;

        public bool Flying => flying;
        public float Battery => battery;
        public Transform Drone => drone;
        public float Yaw => yaw;
        public float Pitch => pitch;
        public DroneConfig Config => config;
        /// <summary>Photo target position by id (tests).</summary>
        public Vector3? TargetPosition(string id)
        {
            for (int i = 0; i < targetIds.Length && i < targetPoints.Length; i++)
                if (targetIds[i] == id && targetPoints[i] != null) return targetPoints[i].position;
            return null;
        }
        /// <summary>Target currently framed well enough for a photo (null if none).</summary>
        public string FramedTarget => framedTooLow ? null : framedId;

        void OnEnable()
        {
            if (config == null) return;
            if (toggleAction == null)
            {
                toggleAction = Make("DroneToggle", KeyBindings.Path("drone", config.toggleBinding), config.toggleBindingGamepad);
                ascendAction = Make("DroneUp", config.ascendBinding, config.ascendBindingGamepad);
                descendAction = Make("DroneDown", config.descendBinding, config.descendBindingGamepad);
                photoAction = Make("DronePhoto", config.photoBinding, config.photoBindingGamepad);
                var map = inputActions != null ? inputActions.FindActionMap("Player") : null;
                moveAction = map?.FindAction("Move");
                lookAction = map?.FindAction("Look");
            }
            toggleAction.Enable(); ascendAction.Enable(); descendAction.Enable(); photoAction.Enable();
            KeyBindings.Changed += Rebind;
        }

        void Rebind() => toggleAction?.ApplyBindingOverride(0, KeyBindings.Path("drone", config.toggleBinding));

        static InputAction Make(string name, string binding, string pad)
        {
            var a = new InputAction(name, InputActionType.Button, binding);
            if (!string.IsNullOrEmpty(pad)) a.AddBinding(pad);
            return a;
        }

        void OnDisable()
        {
            KeyBindings.Changed -= Rebind;
            toggleAction?.Disable(); ascendAction?.Disable(); descendAction?.Disable(); photoAction?.Disable();
            if (flying) Land(null);
        }

        void OnDestroy()
        {
            toggleAction?.Dispose(); ascendAction?.Dispose(); descendAction?.Dispose(); photoAction?.Dispose();
            if (ownsFont && font != null) Destroy(font);
        }

        void Awake()
        {
            if (drone != null) drone.gameObject.SetActive(false);
            if (droneCamera != null) droneCamera.gameObject.SetActive(false);
        }

        void Update()
        {
            if (session == null || config == null) return;
            if (!flying)
            {
                battery = Mathf.Min(1f, battery + Time.deltaTime / config.rechargeSeconds);
                if (toggleAction.WasPressedThisFrame() && !session.InputLocked) Launch();
                return;
            }
            if (toggleAction.WasPressedThisFrame()) { Land("drone.landed"); return; }
            if (session.IsBusy) { Land(null); return; }
            battery -= Time.deltaTime / config.batterySeconds;
            if (!lowWarned && battery < config.lowBatteryWarning) { lowWarned = true; session.Toast("drone.low_battery"); }
            if (battery <= 0f) { battery = 0f; Land("drone.battery_empty"); return; }

            Vector2 move = moveAction != null ? moveAction.ReadValue<Vector2>() : Vector2.zero;
            Vector2 look = lookAction != null ? lookAction.ReadValue<Vector2>() : Vector2.zero;
            bool mouse = lookAction?.activeControl?.device is Pointer;
            Vector2 turn = mouse ? look * config.mouseSensitivity * GameSettings.MouseSensitivity
                                 : look * config.lookSpeedGamepad * GameSettings.MouseSensitivity * Time.deltaTime;
            if (GameSettings.InvertY) turn.y = -turn.y;
            Steer(move, turn, (ascendAction.IsPressed() ? 1f : 0f) - (descendAction.IsPressed() ? 1f : 0f), Time.deltaTime);

            if (photoAction.WasPressedThisFrame()) TakePhoto();
            hudTimer -= Time.deltaTime;
            if (hudTimer <= 0f) { hudTimer = 0.1f; UpdateFraming(); RefreshHud(); }
        }

        /// <summary>One flight step (also the playtest hook): move = strafe/forward, turn = yaw/pitch degrees, climb in -1..1.</summary>
        public void Steer(Vector2 move, Vector2 turn, float climb, float dt)
        {
            if (!flying || dt <= 0f) return;
            yaw = Mathf.Repeat(yaw + turn.x, 360f);
            pitch = Mathf.Clamp(pitch - turn.y, config.pitchRange.x, config.pitchRange.y);
            var flat = Quaternion.Euler(0f, yaw, 0f);
            Vector3 want = flat * new Vector3(move.x, 0f, move.y) * config.speed + Vector3.up * Mathf.Clamp(climb, -1f, 1f) * config.climbSpeed;
            velocity = Vector3.Lerp(velocity, want, 1f - Mathf.Exp(-config.acceleration * dt));

            Vector3 pos = drone.position, step = velocity * dt;
            if (step.sqrMagnitude > 1e-8f && Physics.SphereCast(pos, config.collisionRadius, step.normalized, out var hit, step.magnitude, ~0, QueryTriggerInteraction.Ignore))
            {
                step = step.normalized * Mathf.Max(0f, hit.distance - 0.05f);
                velocity = Vector3.ProjectOnPlane(velocity, hit.normal);
            }
            Vector3 next = pos + step;
            if (Physics.Raycast(next + Vector3.up * 0.5f, Vector3.down, out var below, config.groundClearance + 0.5f, ~0, QueryTriggerInteraction.Ignore))
                next.y = Mathf.Max(next.y, below.point.y + config.groundClearance);
            next.y = Mathf.Min(next.y, config.maxAltitude);
            var player = session.Player;
            if (player != null)
            {
                Vector3 off = next - player.position; off.y = 0f;
                if (off.magnitude > config.maxRange)
                {
                    next = new Vector3(player.position.x, next.y, player.position.z) + off.normalized * config.maxRange;
                    rangeToastTimer -= dt;
                    if (rangeToastTimer <= 0f) { rangeToastTimer = 4f; session.Toast("drone.out_of_range"); }
                }
            }
            drone.position = next;
            var local = Quaternion.Inverse(flat) * velocity;
            drone.rotation = flat * Quaternion.Euler(local.z * config.tiltPerSpeed, 0f, -local.x * config.tiltPerSpeed);
            if (rotors != null)
                foreach (var r in rotors)
                    if (r != null) r.Rotate(Vector3.up, config.rotorSpinDegreesPerSecond * dt, Space.Self);
            if (droneCamera != null)
                droneCamera.transform.SetPositionAndRotation(next + Vector3.down * 0.18f, Quaternion.Euler(pitch, yaw, 0f));
        }

        /// <summary>Launch from the player's position (G; also the playtest hook). Returns whether it took off.</summary>
        public bool Launch()
        {
            if (flying || drone == null || session.Player == null) return flying;
            if (shop == null || !shop.Owns(config.shopItemId)) { session.Toast("drone.need_buy"); return false; }
            if (Indoors()) { session.Toast("drone.no_indoors"); return false; }
            if (battery < config.minBatteryToLaunch) { session.Toast("drone.charging", Mathf.RoundToInt(battery * 100f)); return false; }
            var p = session.Player;
            yaw = p.eulerAngles.y;
            pitch = 20f;
            velocity = Vector3.zero;
            lowWarned = battery < config.lowBatteryWarning;
            drone.SetPositionAndRotation(p.position + p.forward * 1.2f + Vector3.up * 1.6f, Quaternion.Euler(0f, yaw, 0f));
            drone.gameObject.SetActive(true);
            if (droneCamera != null)
            {
                droneCamera.transform.SetPositionAndRotation(drone.position, Quaternion.Euler(pitch, yaw, 0f));
                droneCamera.gameObject.SetActive(true);
            }
            flying = true;
            session.SetUiOpen(true);
            BuildHud();
            hudRoot.SetActive(true);
            hudTimer = 0f;
            session.Toast("drone.launched");
            CampusRx.Quests.QuestEvents.Raise("drone.fly");
            return true;
        }

        /// <summary>Back to the player (G again, empty battery, or a scripted action).</summary>
        public void Land(string toastKey)
        {
            if (!flying) return;
            flying = false;
            if (drone != null) drone.gameObject.SetActive(false);
            if (droneCamera != null) droneCamera.gameObject.SetActive(false);
            if (hudRoot != null) hudRoot.SetActive(false);
            session.SetUiOpen(false);
            if (toastKey != null) session.Toast(toastKey);
        }

        /// <summary>Photo of the framed target (F; also the playtest hook). Returns whether a new photo was added.</summary>
        public bool TakePhoto()
        {
            if (!flying) return false;
            UpdateFraming();
            if (framedId == null) { session.Toast("drone.no_target"); return false; }
            if (framedTooLow) { session.Toast("drone.too_low", Mathf.RoundToInt(config.photoMinHeight)); return false; }
            CampusRx.Quests.QuestEvents.Raise("drone.photo");
            if (collectibles == null || !collectibles.Collect(config.photoSetId, framedId))
            {
                session.Toast("drone.already", Loc.Get($"collect.{config.photoSetId}.{framedId}"));
                return false;
            }
            return true;
        }

        void UpdateFraming()
        {
            framedId = null; framedTooLow = false;
            if (droneCamera == null || targetPoints == null) return;
            var cam = droneCamera.transform;
            float best = config.photoFrameAngle;
            for (int i = 0; i < targetPoints.Length && i < targetIds.Length; i++)
            {
                var t = targetPoints[i];
                if (t == null) continue;
                Vector3 to = t.position - cam.position;
                if (to.magnitude > config.photoMaxDistance) continue;
                float ang = Vector3.Angle(cam.forward, to);
                if (ang > best) continue;
                best = ang;
                framedId = targetIds[i];
                framedTooLow = cam.position.y - t.position.y < config.photoMinHeight;
            }
        }

        bool Indoors()
        {
            if (session.Campus == null) return false;
            var places = session.Campus.Places;
            for (int i = 0; i < places.Count; i++)
                if (places[i] != null && places[i].ContainsPoint(session.Player.position, 0.5f)) return true;
            return false;
        }

        void BuildHud()
        {
            if (hudRoot != null) return;
            font = UiFont.Create(style != null ? style.fontNames : new[] { "PingFang SC", "Microsoft YaHei", "Arial" }, 32, out ownsFont);
            var rt = UiBuild.CreateRect("DroneHud", transform);
            hudRoot = rt.gameObject;
            var canvas = hudRoot.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 60;
            var scaler = hudRoot.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            // Viewfinder corners around the photo zone.
            var frame = UiBuild.CreateRect("Frame", rt);
            UiBuild.Place(frame, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(420f, 420f));
            foreach (var (ax, ay) in new[] { (0f, 0f), (1f, 0f), (0f, 1f), (1f, 1f) })
            {
                var h = UiBuild.CreateImage("CornerH", frame, Color.white);
                UiBuild.Place(h.rectTransform, new Vector2(ax, ay), new Vector2(ax < 0.5f ? 30f : -30f, ay < 0.5f ? 2f : -2f), new Vector2(60f, 4f));
                var v = UiBuild.CreateImage("CornerV", frame, Color.white);
                UiBuild.Place(v.rectTransform, new Vector2(ax, ay), new Vector2(ax < 0.5f ? 2f : -2f, ay < 0.5f ? 30f : -30f), new Vector2(4f, 60f));
                frameImages.Add(h); frameImages.Add(v);
            }
            statusText = UiBuild.CreateText("Status", rt, font, 26, Color.white, TextAnchor.LowerLeft, style);
            UiBuild.Place(statusText.rectTransform, new Vector2(0f, 0f), new Vector2(330f, 150f), new Vector2(560f, 100f));
            frameText = UiBuild.CreateText("Framed", rt, font, 30, Color.white, TextAnchor.MiddleCenter, style);
            UiBuild.Place(frameText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, -250f), new Vector2(1000f, 50f));
            helpText = UiBuild.CreateText("Help", rt, font, 22, new Color(1f, 1f, 1f, 0.8f), TextAnchor.LowerCenter, style);
            UiBuild.Place(helpText.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 60f), new Vector2(1400f, 40f));
            helpText.text = Loc.Get("drone.help");
            hudRoot.SetActive(false);
        }

        void RefreshHud()
        {
            if (hudRoot == null || drone == null) return;
            float dist = 0f;
            if (session.Player != null) { var d = drone.position - session.Player.position; d.y = 0f; dist = d.magnitude; }
            statusText.text = Loc.Get("drone.status", Mathf.RoundToInt(battery * 100f), Mathf.RoundToInt(drone.position.y), Mathf.RoundToInt(dist),
                collectibles != null ? collectibles.Count(config.photoSetId) : 0, collectibles != null ? collectibles.Total(config.photoSetId) : 0);
            statusText.color = battery < config.lowBatteryWarning ? new Color(1f, 0.45f, 0.35f) : Color.white;
            string name = framedId != null ? Loc.Get($"collect.{config.photoSetId}.{framedId}") : null;
            bool done = framedId != null && collectibles != null && collectibles.Has(config.photoSetId, framedId);
            frameText.text = framedId == null ? "" : framedTooLow ? Loc.Get("drone.frame_low", name, Mathf.RoundToInt(config.photoMinHeight))
                : done ? Loc.Get("drone.frame_done", name) : Loc.Get("drone.frame_ready", name);
            var c = framedId == null ? new Color(1f, 1f, 1f, 0.6f) : framedTooLow || done ? new Color(1f, 0.85f, 0.4f) : new Color(0.45f, 1f, 0.55f);
            frameText.color = c;
            for (int i = 0; i < frameImages.Count; i++) frameImages[i].color = c;
        }

#if UNITY_EDITOR
        public void Configure(GameSession owner, ShopService shopService, CollectibleService collect, DroneConfig settings, HudStyle hudStyle,
            InputActionAsset actions, Transform droneRoot, Transform[] droneRotors, CinemachineCamera cam, string[] ids, Transform[] points)
        {
            session = owner; shop = shopService; collectibles = collect; config = settings; style = hudStyle; inputActions = actions;
            drone = droneRoot; rotors = droneRotors; droneCamera = cam; targetIds = ids; targetPoints = points;
        }

        public void DebugSetBattery(float value) => battery = Mathf.Clamp01(value);
#endif
    }
}
