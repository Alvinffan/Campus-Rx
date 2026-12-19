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

        /// <summary>Current lamp glow multiplier (0 by day, up to the curve's peak at night).</summary>
        public float LampGlow { get; private set; }

        /// <summary>0 = clear, 1 = heavy rain: dims the sun, greys the sky, ambient and fog (set by the weather).</summary>
        public float Overcast { get; set; }

        const float NoonSkyGrey = 0.77f; // ambientSky grey at midday (#B8C8D6)
        static readonly Color OvercastGrey = new Color(0.55f, 0.58f, 0.62f);
        static readonly int SkyZenithId = Shader.PropertyToID("_CampusSkyZenith");
        static readonly int SkyHorizonId = Shader.PropertyToID("_CampusSkyHorizon");
        Material lampMaterial;
        Material skyMaterial;

        void Awake()
        {
            // Own copy of the skybox so play mode never edits the asset.
            if (RenderSettings.skybox != null && RenderSettings.skybox.HasProperty("_Zenith"))
            {
                skyMaterial = new Material(RenderSettings.skybox) { name = "Sky (runtime)" };
                RenderSettings.skybox = skyMaterial;
            }
            if (lampRenderers == null || lampRenderers.Length == 0 || lampRenderers[0] == null) return;
            lampMaterial = new Material(lampRenderers[0].sharedMaterial) { name = "LampGlow (runtime)" };
            lampMaterial.EnableKeyword("_EMISSION");
            foreach (var r in lampRenderers)
                if (r != null) r.sharedMaterial = lampMaterial;
        }

        void OnDestroy()
        {
            if (lampMaterial != null) Destroy(lampMaterial);
            if (skyMaterial != null) Destroy(skyMaterial);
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

        /// <summary>Towards a flat grey of the same brightness (a bit darker) as the overcast grows.</summary>
        Color Grey(Color c)
        {
            if (Overcast <= 0.001f) return c;
            float lum = c.r * 0.3f + c.g * 0.59f + c.b * 0.11f;
            var g = OvercastGrey * (lum / 0.58f) * 0.8f;
            g.a = c.a;
            return Color.Lerp(c, g, Overcast * 0.85f);
        }

        void Apply(float hour)
        {
            float t = hour / 24f;
            if (sun != null)
            {
                float yaw = config.sunYawAtNoon + (hour - 12f) * config.yawPerHour;
                sun.transform.rotation = Quaternion.Euler(config.sunPitch.Evaluate(hour), yaw, 0f);
                float intensity = config.sunIntensity.Evaluate(hour);
                intensity *= Mathf.Lerp(1f, 0.3f, Overcast);
                sun.intensity = intensity;
                sun.color = config.sunColor.Evaluate(t);
                sun.shadows = intensity > 0.02f && GameSettings.Shadows ? LightShadows.Soft : LightShadows.None;
            }
            Color ambientSky = Grey(config.ambientSky.Evaluate(t));
            TrilightProbe.Apply(ambientSky, Grey(config.ambientEquator.Evaluate(t)), Grey(config.ambientGround.Evaluate(t)));
            // The reflection cubemap is the noon sky: fade it with the sky light so glass goes dark at night.
            RenderSettings.reflectionIntensity = Mathf.Clamp(ambientSky.grayscale / NoonSkyGrey, 0.05f, 1f);
            RenderSettings.fogColor = Grey(config.fogColor.Evaluate(t));
            if (skyMaterial != null)
            {
                Color zenith = Grey(config.skyZenith.Evaluate(t)), horizon = Grey(config.skyHorizon.Evaluate(t));
                skyMaterial.SetColor("_Zenith", zenith);
                skyMaterial.SetColor("_Horizon", horizon);
                Shader.SetGlobalColor(SkyZenithId, zenith); // water reflections (CampusRx/Water)
                Shader.SetGlobalColor(SkyHorizonId, horizon);
                skyMaterial.SetColor("_Ground", RenderSettings.fogColor);
                skyMaterial.SetFloat("_Stars", config.stars.Evaluate(hour));
                if (sun != null)
                {
                    skyMaterial.SetVector("_SunDir", -sun.transform.forward);
                    skyMaterial.SetColor("_SunColor", sun.color);
                }
            }
            LampGlow = config.lampGlow.Evaluate(hour);
            if (lampMaterial != null)
                lampMaterial.SetColor("_EmissionColor", config.lampColor * config.lampGlow.Evaluate(hour));
        }
    }
}
