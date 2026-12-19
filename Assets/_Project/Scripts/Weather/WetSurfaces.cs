using UnityEngine;

namespace CampusRx.Weather
{
    /// <summary>
    /// Wet ground in the rain: paving, roads and the like get darker and glossier while it rains and dry off over
    /// <see cref="drySeconds"/> afterwards. Edits the shared materials (one change for all renderers) and puts the
    /// original values back when destroyed, so play mode never leaves the assets wet.
    /// </summary>
    public sealed class WetSurfaces : MonoBehaviour
    {
        [System.Serializable]
        public sealed class Entry
        {
            public Material material;
            [Tooltip("Smoothness when soaked.")]
            [Range(0f, 1f)] public float wetSmoothness = 0.7f;
            [Tooltip("Base colour multiplier when soaked.")]
            [Range(0f, 1f)] public float wetDarken = 0.72f;
        }

        [SerializeField] Entry[] surfaces = new Entry[0];
        [Tooltip("Real seconds of rain to get fully wet.")]
        [SerializeField, Min(0.1f)] float wetSeconds = 20f;
        [Tooltip("Real seconds to dry after the rain stops.")]
        [SerializeField, Min(0.1f)] float drySeconds = 90f;

        static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        float[] dry;
        Color[] dryColor;
        float wetness = -1f;

        public float Wetness => Mathf.Max(0f, wetness);

        void Awake()
        {
            dry = new float[surfaces.Length];
            dryColor = new Color[surfaces.Length];
            for (int i = 0; i < surfaces.Length; i++)
            {
                var m = surfaces[i]?.material;
                if (m == null) continue;
                dry[i] = m.HasProperty(SmoothnessId) ? m.GetFloat(SmoothnessId) : 0f;
                dryColor[i] = m.HasProperty(BaseColorId) ? m.GetColor(BaseColorId) : Color.white;
            }
        }

        void Update()
        {
            float target = WeatherService.RainAmount > 0.5f ? 1f : 0f;
            float before = wetness;
            if (wetness < 0f) wetness = 0f;
            wetness = Mathf.MoveTowards(wetness, target, Time.deltaTime / (target > wetness ? wetSeconds : drySeconds));
            if (Mathf.Approximately(before, wetness)) return;
            Apply(wetness);
        }

        void Apply(float w)
        {
            for (int i = 0; i < surfaces.Length; i++)
            {
                var e = surfaces[i];
                if (e?.material == null) continue;
                e.material.SetFloat(SmoothnessId, Mathf.Lerp(dry[i], e.wetSmoothness, w));
                var c = dryColor[i];
                float k = Mathf.Lerp(1f, e.wetDarken, w);
                e.material.SetColor(BaseColorId, new Color(c.r * k, c.g * k, c.b * k, c.a));
            }
        }

        void OnDestroy() { if (dry != null) Apply(0f); }
        void OnApplicationQuit() { if (dry != null) Apply(0f); }

#if UNITY_EDITOR
        public void Configure(Entry[] entries) => surfaces = entries;
        public void DebugSetWetness(float w) { wetness = w; Apply(w); }
#endif
    }
}
