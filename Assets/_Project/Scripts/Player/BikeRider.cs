using CampusRx.Characters;
using CampusRx.Core;
using CampusRx.Shop;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CampusRx.Player
{
    /// <summary>
    /// The bicycle from the 校园超市: B (or LB) gets on / off outdoors. Riding multiplies walking speed, shows the bike
    /// under the player and poses the rig (sitting, pedalling, hands on the bars). You get off automatically when going
    /// into a building or when an action starts.
    /// </summary>
    public sealed class BikeRider : MonoBehaviour
    {
        [SerializeField] GameSession session;
        [SerializeField] ShopService shop;
        [SerializeField] ShopConfig config;
        [SerializeField] PlayerController controller;
        [SerializeField] CharacterRig rig;
        [SerializeField] CharacterAnimator animator;
        [SerializeField] GameObject bikeModel;
        [Tooltip("Wheels spun while riding.")]
        [SerializeField] Transform[] wheels;

        InputAction toggleAction;
        bool riding;
        float checkTimer, pedal;
        Vector3 lastPos;

        public bool Riding => riding;

        void Awake()
        {
            if (bikeModel != null) bikeModel.SetActive(false);
        }

        void OnEnable()
        {
            if (config == null) return;
            if (toggleAction == null)
            {
                toggleAction = new InputAction("ToggleBike", InputActionType.Button, KeyBindings.Path("bike", config.bikeToggleBinding));
                if (!string.IsNullOrEmpty(config.bikeToggleBindingGamepad)) toggleAction.AddBinding(config.bikeToggleBindingGamepad);
            }
            toggleAction.Enable();
            KeyBindings.Changed += Rebind;
        }

        void Rebind() => toggleAction?.ApplyBindingOverride(0, KeyBindings.Path("bike", config.bikeToggleBinding));

        void OnDisable()
        {
            KeyBindings.Changed -= Rebind;
            toggleAction?.Disable();
            if (riding) SetRiding(false, null);
        }

        void OnDestroy() => toggleAction?.Dispose();

        void Update()
        {
            if (session == null || shop == null || config == null) return;
            if (toggleAction != null && toggleAction.WasPressedThisFrame() && !session.InputLocked)
                Toggle();
            if (!riding) return;
            if (session.IsBusy) { SetRiding(false, null); return; }
            checkTimer -= Time.deltaTime;
            if (checkTimer <= 0f)
            {
                checkTimer = 0.25f;
                if (Indoors()) SetRiding(false, "bike.off_indoors");
            }
        }

        /// <summary>Get on / off (the B key; also the playtest hook). Returns whether the player now rides.</summary>
        public bool Toggle()
        {
            if (riding) { SetRiding(false, "bike.off"); return false; }
            if (!shop.OwnsBike) { session.Toast("bike.need_buy"); return false; }
            if (Indoors()) { session.Toast("bike.no_indoors"); return false; }
            SetRiding(true, "bike.on");
            CampusRx.Quests.QuestEvents.Raise("bike.ride");
            return true;
        }

        bool Indoors()
        {
            if (session.Campus == null) return false;
            var places = session.Campus.Places;
            for (int i = 0; i < places.Count; i++)
                if (places[i] != null && places[i].ContainsPoint(transform.position, 0.5f)) return true;
            return false;
        }

        void SetRiding(bool on, string toastKey)
        {
            riding = on;
            if (controller != null) controller.SpeedMultiplier = on ? config.bikeSpeedMultiplier : 1f;
            if (bikeModel != null) bikeModel.SetActive(on);
            if (animator != null) animator.enabled = !on;
            if (!on && rig != null && rig.Body != null && rig.Body.parent != null)
                rig.Body.parent.localPosition = Vector3.zero;
            lastPos = transform.position;
            if (toastKey != null) session.Toast(toastKey);
        }

        void LateUpdate()
        {
            if (!riding || rig == null || rig.Body == null) return;
            Vector3 d = transform.position - lastPos; d.y = 0f;
            lastPos = transform.position;
            float dist = d.magnitude < 3f ? d.magnitude : 0f;
            pedal += dist * config.bikePedalPerMetre * Mathf.PI * 2f;
            float s = Mathf.Sin(pedal);
            var rigRoot = rig.Body.parent;
            if (rigRoot != null) rigRoot.localPosition = new Vector3(0f, config.bikeSeatLift, 0f);
            rig.Body.localPosition = Vector3.zero;
            rig.Body.localRotation = Quaternion.Euler(12f, 0f, 0f); // lean towards the bars
            if (rig.LegL != null) rig.LegL.localRotation = Quaternion.Euler(-45f + s * config.bikePedalAngle, 0f, 0f);
            if (rig.LegR != null) rig.LegR.localRotation = Quaternion.Euler(-45f - s * config.bikePedalAngle, 0f, 0f);
            if (rig.ArmL != null) rig.ArmL.localRotation = Quaternion.Euler(-65f, 0f, -8f);
            if (rig.ArmR != null) rig.ArmR.localRotation = Quaternion.Euler(-65f, 0f, 8f);
            if (wheels != null)
                foreach (var w in wheels)
                    if (w != null) w.Rotate(Vector3.right, dist / 0.28f * Mathf.Rad2Deg, Space.Self);
        }

#if UNITY_EDITOR
        public void Configure(GameSession owner, ShopService shopService, ShopConfig settings, PlayerController playerController,
            CharacterRig playerRig, CharacterAnimator playerAnimator, GameObject bike, Transform[] bikeWheels)
        {
            session = owner; shop = shopService; config = settings; controller = playerController;
            rig = playerRig; animator = playerAnimator; bikeModel = bike; wheels = bikeWheels;
        }
#endif
    }
}
