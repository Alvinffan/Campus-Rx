using UnityEngine;

namespace CampusRx.Core
{
    /// <summary>
    /// Real light from street lamps, cheaply: a few point lights that follow the lamps nearest the
    /// player and only shine when the lamp glass glows (night). 200+ real lights would be too costly.
    /// </summary>
    public sealed class LampLightPool : MonoBehaviour
    {
        [SerializeField] GameSession session;
        [SerializeField] DayLighting lighting;
        [Tooltip("Light positions: just under each lamp head.")]
        [SerializeField] Vector3[] lamps;
        [SerializeField, Min(1)] int poolSize = 8;
        [SerializeField, Min(1f)] float range = 12f;
        [Tooltip("Light intensity at full glow (lamp glow multiplier 2.5). Lamps hang about 3 m up, so the ground gets about intensity / 9.")]
        [SerializeField, Min(0f)] float intensity = 10f;
        [SerializeField] Color color = new Color(1f, 0.85f, 0.62f);
        [SerializeField, Min(0.05f)] float reassignInterval = 0.5f;

        Light[] pool;
        int[] nearest;
        float[] best;
        float nextAssign;

        void Awake()
        {
            pool = new Light[poolSize];
            nearest = new int[poolSize];
            best = new float[poolSize];
            for (int i = 0; i < poolSize; i++)
            {
                var go = new GameObject($"LampLight_{i}");
                go.transform.SetParent(transform, false);
                var l = go.AddComponent<Light>();
                l.type = LightType.Point;
                l.range = range;
                l.color = color;
                l.shadows = LightShadows.None;
                l.enabled = false;
                pool[i] = l;
            }
        }

        void Update()
        {
            if (lamps == null || lamps.Length == 0 || lighting == null) return;
            float glow = Mathf.Clamp01(lighting.LampGlow / 2.5f);
            bool on = glow > 0.05f;
            if (on && session != null && session.Player != null && Time.time >= nextAssign)
            {
                nextAssign = Time.time + reassignInterval;
                FindNearest(session.Player.position);
                for (int i = 0; i < pool.Length; i++)
                    if (nearest[i] >= 0) pool[i].transform.position = lamps[nearest[i]];
            }
            for (int i = 0; i < pool.Length; i++)
            {
                pool[i].enabled = on && nearest[i] >= 0;
                pool[i].intensity = intensity * glow;
            }
        }

        void FindNearest(Vector3 p)
        {
            for (int i = 0; i < pool.Length; i++) { best[i] = float.MaxValue; nearest[i] = -1; }
            for (int k = 0; k < lamps.Length; k++)
            {
                float d = (lamps[k] - p).sqrMagnitude;
                for (int i = 0; i < pool.Length; i++)
                {
                    if (d >= best[i]) continue;
                    for (int j = pool.Length - 1; j > i; j--) { best[j] = best[j - 1]; nearest[j] = nearest[j - 1]; }
                    best[i] = d; nearest[i] = k;
                    break;
                }
            }
        }
    }
}
