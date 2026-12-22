using UnityEngine;

namespace CampusRx.Core
{
    /// <summary>
    /// Says "the lake is deep, keep back" when the player walks up to a lake or river bank. The banks
    /// themselves are invisible walls; this just explains why you can't go further. Polygons are the
    /// water outlines (XZ), packed into one array with start indices.
    /// </summary>
    public sealed class ShoreWarning : MonoBehaviour
    {
        const string WarningKey = "campus.lake_warning";

        [SerializeField] GameSession session;
        [SerializeField] Vector2[] points;
        [SerializeField] int[] starts;
        [Tooltip("Distance from the water edge (m) at which the warning shows.")]
        [SerializeField, Min(0.1f)] float warnDistance = 0.4f;
        [Tooltip("Seconds before the warning can show again.")]
        [SerializeField, Min(1f)] float cooldown = 25f;
        [Tooltip("Seconds between distance checks.")]
        [SerializeField, Min(0.05f)] float checkInterval = 0.3f;

        float nextCheck, nextWarn;

        void Update()
        {
            if (session == null || session.Player == null || points == null || starts == null) return;
            if (Time.time < nextCheck) return;
            nextCheck = Time.time + checkInterval;
            if (Time.time < nextWarn) return;
            Vector3 p3 = session.Player.position;
            var p = new Vector2(p3.x, p3.z);
            if (NearAnyEdge(p) && !OnBridge(p3))
            {
                nextWarn = Time.time + cooldown;
                session.Toast(WarningKey);
            }
        }

        /// <summary>Standing on a bridge deck over the water: no warning there.</summary>
        static bool OnBridge(Vector3 p)
        {
            if (!Physics.Raycast(p + Vector3.up * 0.5f, Vector3.down, out var hit, 3f, ~0, QueryTriggerInteraction.Ignore)) return false;
            for (var t = hit.collider.transform; t != null; t = t.parent)
                if (t.name.StartsWith("Bridge_")) return true;
            return false;
        }

        bool NearAnyEdge(Vector2 p)
        {
            float lim = warnDistance * warnDistance;
            for (int s = 0; s < starts.Length; s++)
            {
                int a0 = starts[s], end = s + 1 < starts.Length ? starts[s + 1] : points.Length;
                for (int i = a0; i < end; i++)
                {
                    Vector2 a = points[i], b = points[i + 1 < end ? i + 1 : a0];
                    Vector2 ab = b - a;
                    float t = ab.sqrMagnitude < 1e-6f ? 0f : Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
                    if ((a + ab * t - p).sqrMagnitude < lim) return true;
                }
            }
            return false;
        }
    }
}
