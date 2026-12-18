using UnityEngine;
using UnityEngine.Rendering;

namespace CampusRx.Core
{
    /// <summary>
    /// Drives the sun, trilight ambient and fog from the game clock (早中晚 + night presets in
    /// <see cref="DayLightingConfig"/>). Blends smoothly while time runs and snaps on jumps (sleep, class).
    /// </summary>
    public sealed class DayLighting : MonoBehaviour
    {
        [SerializeField] GameClock clock;
        [SerializeField] Light sun;
        [SerializeField] DayLightingConfig config;
        [Tooltip("Merged street-lamp glass renderers; they share one runtime material whose glow follows the clock.")]
        [SerializeField] Renderer[] lampRenderers;

        float shownHour = -1f;
        Material lampMaterial;

        void Awake()
        {
            if (lampRenderers == null || lampRenderers.Length == 0 || lampRenderers[0] == null) return;
            lampMaterial = new Material(lampRenderers[0].sharedMaterial) { name = "LampGlow (runtime)" };
            lampMaterial.EnableKeyword("_EMISSION");
            foreach (var r in lampRenderers)
                if (r != null) r.sharedMaterial = lampMaterial;
        }

        void OnDestroy()
        {
            if (lampMaterial != null) Destroy(lampMaterial);
        }

        void OnEnable()
        {
            if (clock != null) clock.Jumped += OnJumped;
            RenderSettings.ambientMode = AmbientMode.Trilight;
        }

        void OnDisable()
        {
            if (clock != null) clock.Jumped -= OnJumped;
        }

        void OnJumped(GameTime from, GameTime to) => shownHour = -1f;

        void Update()
        {
            if (clock == null || config == null) return;
            float target = clock.Now.MinuteOfDay / 60f;
            if (shownHour < 0f)
                shownHour = target;
            else
            {
                // Move forward around the 24 h circle, never backwards through the night.
                float delta = Mathf.Repeat(target - shownHour, 24f);
                if (delta > 12f) delta = 0f;
                shownHour = Mathf.Repeat(shownHour + delta * Mathf.Clamp01(config.blendSpeed * Time.deltaTime), 24f);
            }
            Apply(shownHour);
        }

        void Apply(float hour)
        {
            float t = hour / 24f;
            if (sun != null)
            {
                float yaw = config.sunYawAtNoon + (hour - 12f) * config.yawPerHour;
                sun.transform.rotation = Quaternion.Euler(config.sunPitch.Evaluate(hour), yaw, 0f);
                float intensity = config.sunIntensity.Evaluate(hour);
                sun.intensity = intensity;
                sun.color = config.sunColor.Evaluate(t);
                sun.shadows = intensity > 0.02f ? LightShadows.Soft : LightShadows.None;
            }
            RenderSettings.ambientSkyColor = config.ambientSky.Evaluate(t);
            RenderSettings.ambientEquatorColor = config.ambientEquator.Evaluate(t);
            RenderSettings.ambientGroundColor = config.ambientGround.Evaluate(t);
            RenderSettings.fogColor = config.fogColor.Evaluate(t);
            if (lampMaterial != null)
                lampMaterial.SetColor("_EmissionColor", config.lampColor * config.lampGlow.Evaluate(hour));
        }
    }
}
