using UnityEngine;

namespace CampusRx.Characters
{
    /// <summary>
    /// Procedural walk / run cycle for <see cref="CharacterRig"/>: legs and arms swing with ground speed
    /// (measured from movement, so it works for the player and NavMesh NPCs alike), plus a small bob and lean.
    /// </summary>
    [RequireComponent(typeof(CharacterRig))]
    public sealed class CharacterAnimator : MonoBehaviour
    {
        /// <summary>Forward raise (degrees) of an arm carrying a hand item; the rig counter-rotates the item.</summary>
        public const float HoldAngle = 35f;

        [Tooltip("Steps per metre (cadence scales with speed).")]
        [SerializeField] float stepsPerMetre = 1.35f;
        [SerializeField] float legSwing = 32f;
        [SerializeField] float armSwing = 28f;
        [Tooltip("Speed (m/s) for full swing; faster adds a run lean.")]
        [SerializeField] float fullSwingSpeed = 2.2f;
        [SerializeField] float runSpeed = 4f;
        [SerializeField] float bob = 0.035f;

        CharacterRig rig;
        Vector3 lastPos;
        float speed, phase, idleTime;

        void Awake()
        {
            rig = GetComponent<CharacterRig>();
            lastPos = transform.position;
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f || rig.Body == null) return;
            Vector3 d = transform.position - lastPos;
            lastPos = transform.position;
            d.y = 0f;
            float instant = d.magnitude / dt;
            if (instant > 20f) instant = 0f; // teleport
            speed = Mathf.Lerp(speed, instant, 1f - Mathf.Exp(-10f * dt));

            phase += speed * stepsPerMetre * Mathf.PI * dt;
            float amount = Mathf.Clamp01(speed / fullSwingSpeed);
            float run = Mathf.Clamp01((speed - fullSwingSpeed) / (runSpeed - fullSwingSpeed));
            float s = Mathf.Sin(phase);
            idleTime += dt;
            float breathe = Mathf.Sin(idleTime * 2f) * (1f - amount);

            float leg = s * legSwing * amount * (1f + 0.4f * run);
            float arm = s * armSwing * amount * (1f + 0.6f * run);
            if (rig.LegL != null) rig.LegL.localRotation = Quaternion.Euler(leg, 0f, 0f);
            if (rig.LegR != null) rig.LegR.localRotation = Quaternion.Euler(-leg, 0f, 0f);
            if (rig.ArmL != null)
                rig.ArmL.localRotation = rig.HoldArm == rig.ArmL
                    ? Quaternion.Euler(-HoldAngle + arm * 0.15f, 0f, -4f)
                    : Quaternion.Euler(-arm - 10f * run, 0f, -6f - breathe * 1.5f);
            if (rig.ArmR != null)
                rig.ArmR.localRotation = rig.HoldArm == rig.ArmR
                    ? Quaternion.Euler(-HoldAngle - arm * 0.15f, 0f, 4f)
                    : Quaternion.Euler(arm - 10f * run, 0f, 6f + breathe * 1.5f);
            if (rig.Head != null)
                rig.Head.localRotation = Quaternion.Euler(-4f * run + breathe * 1.2f, 0f, Mathf.Sin(phase) * 3f * amount);
            rig.Body.localPosition = new Vector3(0f, Mathf.Abs(Mathf.Cos(phase)) * bob * amount + breathe * 0.004f, 0f);
            rig.Body.localRotation = Quaternion.Euler(8f * run, 0f, 0f);
        }
    }
}
