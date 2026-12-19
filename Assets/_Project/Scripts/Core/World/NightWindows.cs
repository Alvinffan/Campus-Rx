using UnityEngine;

namespace CampusRx.Core
{
    /// <summary>
    /// Lit windows at night: the generated window-glow quads (one mesh per building, about 40 % of the facade
    /// windows) are shown while the street lamps glow and brighten with them. One shared runtime material.
    /// </summary>
    public sealed class NightWindows : MonoBehaviour
    {
        [SerializeField] DayLighting lighting;
        [SerializeField] Renderer[] renderers;
        [SerializeField] Color color = new Color(1f, 0.70f, 0.40f);
        [Tooltip("HDR brightness at full night (above 1 blooms a little).")]
        [SerializeField, Min(0f)] float intensity = 1.1f;
        [Tooltip("Lamp glow (DayLighting.LampGlow, 0–2.5) below which the windows are hidden.")]
        [SerializeField, Min(0f)] float showAboveGlow = 0.05f;

        [System.Serializable]
        public sealed class GlowMaterial
        {
            public Material material;
            [Tooltip("Emission at full night (the material has _EMISSION on with black emission by day).")]
            [ColorUsage(false, true)] public Color color = new Color(0.6f, 0.45f, 0.28f);
        }
        [Tooltip("Whole materials that glow at night (the library's glass walls).")]
        [SerializeField] GlowMaterial[] glowMaterials = new GlowMaterial[0];
        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        float lastGlow = -1f;

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        Material runtime;
        bool shown = true;

        void Awake()
        {
            if (renderers == null || renderers.Length == 0 || renderers[0] == null) return;
            runtime = new Material(renderers[0].sharedMaterial) { name = "NightWindows (runtime)" };
            foreach (var r in renderers) if (r != null) r.sharedMaterial = runtime;
            Show(false);
        }

        void OnDestroy()
        {
            if (runtime != null) Destroy(runtime);
            SetGlow(0f);
        }

        void OnApplicationQuit() => SetGlow(0f);

        void SetGlow(float k)
        {
            if (glowMaterials == null) return;
            foreach (var g in glowMaterials)
                if (g?.material != null)
                {
                    // The keyword can get dropped when other editor tools touch the material, so set it here.
                    g.material.EnableKeyword("_EMISSION");
                    g.material.SetColor(EmissionId, g.color * k);
                }
        }

        void Update()
        {
            if (lighting == null) return;
            float glow = lighting.LampGlow;
            float k = glow > showAboveGlow ? Mathf.Clamp01(glow / 2.5f) : 0f;
            if (!Mathf.Approximately(k, lastGlow)) { lastGlow = k; SetGlow(k); }
            if (runtime == null) return;
            bool on = glow > showAboveGlow;
            if (on != shown) Show(on);
            if (on) runtime.SetColor(BaseColorId, color * (intensity * Mathf.Clamp01(glow / 2.5f)));
        }

        void Show(bool on)
        {
            shown = on;
            foreach (var r in renderers) if (r != null) r.enabled = on;
        }

#if UNITY_EDITOR
        public void Configure(DayLighting dayLighting, Renderer[] windowRenderers, GlowMaterial[] glowing)
        { lighting = dayLighting; renderers = windowRenderers; glowMaterials = glowing; }
        public float GlowLevel => Mathf.Max(0f, lastGlow);
        public int RendererCount => renderers != null ? renderers.Length : 0;
        public bool Shown => shown;
#endif
    }
}
