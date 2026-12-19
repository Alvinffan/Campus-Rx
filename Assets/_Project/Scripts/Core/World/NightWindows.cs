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

        void OnDestroy() { if (runtime != null) Destroy(runtime); }

        void Update()
        {
            if (runtime == null || lighting == null) return;
            float glow = lighting.LampGlow;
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
        public void Configure(DayLighting dayLighting, Renderer[] windowRenderers) { lighting = dayLighting; renderers = windowRenderers; }
        public int RendererCount => renderers != null ? renderers.Length : 0;
        public bool Shown => shown;
#endif
    }
}
