using UnityEngine;

namespace CampusRx.Core
{
    /// <summary>
    /// Morning / noon / evening / night lighting over the game day. Curves and gradients are keyed by
    /// hour of day (curves: x = 0..24; gradients: t = hour / 24). Used by <see cref="DayLighting"/>.
    /// Colours follow the 「场景设定」 sheet: low-saturation daylight, warm sunrise and sunset, blue night.
    /// </summary>
    [CreateAssetMenu(menuName = "Campus Rx/Day Lighting Config")]
    public sealed class DayLightingConfig : ScriptableObject
    {
        [Header("Sun")]
        public AnimationCurve sunIntensity = new AnimationCurve(
            new Keyframe(0f, 0f), new Keyframe(5.8f, 0f), new Keyframe(6.6f, 0.55f), new Keyframe(8.5f, 1.3f),
            new Keyframe(12f, 1.6f), new Keyframe(16.5f, 1.35f), new Keyframe(18.3f, 0.55f), new Keyframe(19.1f, 0f), new Keyframe(24f, 0f));
        [Tooltip("Sun elevation in degrees; below 0 at night so the procedural sky goes dark.")]
        public AnimationCurve sunPitch = new AnimationCurve(
            new Keyframe(0f, -40f), new Keyframe(6f, -3f), new Keyframe(7f, 10f), new Keyframe(12.5f, 55f),
            new Keyframe(18f, 10f), new Keyframe(19f, -3f), new Keyframe(24f, -40f));
        [Tooltip("Sun compass direction at noon; it turns yawPerHour degrees each hour.")]
        public float sunYawAtNoon = -35f;
        public float yawPerHour = 15f;
        public Gradient sunColor = G(
            (0f, "#8FA3C8"), (0.24f, "#8FA3C8"), (0.28f, "#FFB98A"), (0.35f, "#FFE9CF"),
            (0.5f, "#FFF4E0"), (0.71f, "#FFE2B8"), (0.77f, "#FF9F6B"), (0.8f, "#8FA3C8"));

        [Header("Ambient (trilight) and fog")]
        public Gradient ambientSky = G((0f, "#1C2540"), (0.24f, "#2A3352"), (0.29f, "#9A98AC"), (0.36f, "#B8C8D6"),
            (0.7f, "#B8C8D6"), (0.77f, "#C29A8A"), (0.82f, "#2A3352"), (1f, "#1C2540"));
        public Gradient ambientEquator = G((0f, "#161C2E"), (0.24f, "#1E2538"), (0.29f, "#8E8A90"), (0.36f, "#A9B2A6"),
            (0.7f, "#A9B2A6"), (0.77f, "#A88C7A"), (0.82f, "#1E2538"), (1f, "#161C2E"));
        public Gradient ambientGround = G((0f, "#0E1218"), (0.27f, "#3A3C38"), (0.36f, "#6E7A5E"), (0.72f, "#6E7A5E"),
            (0.8f, "#2A2A2A"), (1f, "#0E1218"));
        public Gradient fogColor = G((0f, "#1C2436"), (0.24f, "#2A3248"), (0.29f, "#D8C8C0"), (0.36f, "#DCE6EA"),
            (0.7f, "#DCE6EA"), (0.77f, "#E3C2A8"), (0.82f, "#2A3248"), (1f, "#1C2436"));

        [Header("Sky (CampusRx/Sky skybox)")]
        public Gradient skyZenith = G((0f, "#05070F"), (0.23f, "#0A1020"), (0.27f, "#6C7FA6"), (0.34f, "#5B8FCB"),
            (0.72f, "#5B8FCB"), (0.77f, "#6F7FA8"), (0.81f, "#141C33"), (1f, "#05070F"));
        public Gradient skyHorizon = G((0f, "#141B2E"), (0.23f, "#1C2440"), (0.27f, "#F0C2A0"), (0.34f, "#D3E2EC"),
            (0.72f, "#D3E2EC"), (0.77f, "#F2A878"), (0.81f, "#28304A"), (1f, "#141B2E"));
        [Tooltip("Star brightness over the day (x = hour).")]
        public AnimationCurve stars = new AnimationCurve(
            new Keyframe(0f, 1f), new Keyframe(5f, 1f), new Keyframe(6.3f, 0f), new Keyframe(19.2f, 0f), new Keyframe(20.5f, 1f), new Keyframe(24f, 1f));

        [Header("Street lamps")]
        [Tooltip("Emission multiplier of the lamp glass over the day (lit from dusk to dawn).")]
        public AnimationCurve lampGlow = new AnimationCurve(
            new Keyframe(0f, 2.5f), new Keyframe(6f, 2.5f), new Keyframe(7f, 0.15f), new Keyframe(18f, 0.15f), new Keyframe(19f, 2.5f), new Keyframe(24f, 2.5f));
        public Color lampColor = new Color(1f, 0.86f, 0.6f);

        [Tooltip("How fast the light follows the clock (per second); time jumps snap instantly.")]
        [Min(0.1f)] public float blendSpeed = 1.5f;

        static Gradient G(params (float t, string hex)[] keys)
        {
            var colours = new GradientColorKey[keys.Length];
            for (int i = 0; i < keys.Length; i++)
            {
                ColorUtility.TryParseHtmlString(keys[i].hex, out var c);
                colours[i] = new GradientColorKey(c, keys[i].t);
            }
            var g = new Gradient();
            g.SetKeys(colours, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
            return g;
        }
    }
}
