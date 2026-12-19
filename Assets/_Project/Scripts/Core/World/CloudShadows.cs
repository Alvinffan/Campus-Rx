using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace CampusRx.Core
{
    /// <summary>
    /// Drifting cloud shadows: a tiling cloud cookie on the sun (made by Editor/Art/CloudShadowSetup), its offset moved
    /// with the wind. Off at night (no sun) and under a full overcast (the rain dims everything anyway).
    /// </summary>
    [RequireComponent(typeof(Light))]
    public sealed class CloudShadows : MonoBehaviour
    {
        [SerializeField] DayLighting lighting;
        [SerializeField] Texture2D cookie;
        [Tooltip("World size of one cookie tile, metres.")]
        [SerializeField] Vector2 tileSize = new Vector2(420f, 420f);
        [Tooltip("Cloud drift, metres per real second.")]
        [SerializeField] Vector2 drift = new Vector2(2.4f, 0.9f);
        [Tooltip("Hide the cloud shadows above this overcast (0–1).")]
        [SerializeField, Range(0f, 1f)] float hideAboveOvercast = 0.6f;
        [Tooltip("Hide when the sun is dimmer than this (night).")]
        [SerializeField, Min(0f)] float minSunIntensity = 0.05f;

        Light sun;
        UniversalAdditionalLightData data;
        Vector2 offset;

        void Awake()
        {
            sun = GetComponent<Light>();
            data = GetComponent<UniversalAdditionalLightData>();
            if (data == null) data = gameObject.AddComponent<UniversalAdditionalLightData>();
        }

        void OnDisable() { if (sun != null) sun.cookie = null; }

        void Update()
        {
            if (cookie == null || sun == null) return;
            bool show = sun.intensity > minSunIntensity && (lighting == null || lighting.Overcast < hideAboveOvercast);
            var want = show ? cookie : null;
            if (sun.cookie != want) sun.cookie = want;
            if (!show) return;
            offset += drift * Time.deltaTime;
            offset.x = Mathf.Repeat(offset.x, tileSize.x);
            offset.y = Mathf.Repeat(offset.y, tileSize.y);
            data.lightCookieSize = tileSize;
            data.lightCookieOffset = offset;
        }

#if UNITY_EDITOR
        public void Configure(DayLighting dayLighting, Texture2D cloudCookie) { lighting = dayLighting; cookie = cloudCookie; }
        public bool Showing => sun != null && sun.cookie != null;
#endif
    }
}
