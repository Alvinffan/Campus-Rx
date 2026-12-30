using UnityEngine;

namespace CampusRx.Core
{
    /// <summary>
    /// The metro train on the elevated line outside the campus (built by OuterCityBuilder): runs in from the far end
    /// of the line, stops at the station, runs back out, waits out of sight and comes again. Cars follow the line
    /// one behind the other. No service at night. Purely scenery.
    /// </summary>
    public sealed class MetroTrain : MonoBehaviour
    {
        [SerializeField] GameSession session;
        [SerializeField] Vector3[] path = new Vector3[0];
        [Tooltip("Distance along the path where the train stops (the station).")]
        [SerializeField] float stationAt;
        [SerializeField] Transform[] cars = new Transform[0];
        [SerializeField, Min(1f)] float carLength = 12f;
        [SerializeField, Min(0.1f)] float speed = 14f;
        [SerializeField, Min(0f)] float dwellSeconds = 25f;
        [SerializeField, Min(0f)] float awaySeconds = 50f;
        [SerializeField] Vector2Int serviceHours = new Vector2Int(6, 23);

        float[] cum;
        float s, timer;
        int phase; // 0 in, 1 dwell, 2 out, 3 away

        void Awake()
        {
            EnsureCum();
            s = 0f; phase = 3; timer = Random.Range(0f, awaySeconds);
            Place();
        }

        void Update()
        {
            if (path.Length < 2 || cars.Length == 0) return;
            float dt = Time.deltaTime;
            switch (phase)
            {
                case 0:
                    s = Mathf.MoveTowards(s, stationAt, Speed(stationAt - s) * dt);
                    if (s >= stationAt - 0.01f) { phase = 1; timer = dwellSeconds; }
                    break;
                case 1:
                    if ((timer -= dt) <= 0f) phase = 2;
                    break;
                case 2:
                    s = Mathf.MoveTowards(s, 0f, Speed(stationAt - s) * dt);
                    if (s <= 0.01f) { phase = 3; timer = awaySeconds; }
                    break;
                default:
                    if ((timer -= dt) <= 0f && InService()) phase = 0;
                    break;
            }
            Place();
        }

        // Slow near the station, full speed away from it.
        float Speed(float toStation) => Mathf.Lerp(2.5f, speed, Mathf.Clamp01(Mathf.Abs(toStation) / 60f));

        bool InService()
        {
            if (session == null || session.Clock == null) return true;
            int h = session.Clock.Now.MinuteOfDay / 60;
            return h >= serviceHours.x && h < serviceHours.y;
        }

        void EnsureCum()
        {
            if (cum != null && cum.Length == path.Length) return;
            cum = new float[path.Length];
            for (int i = 1; i < path.Length; i++) cum[i] = cum[i - 1] + Vector3.Distance(path[i - 1], path[i]);
        }

        void Place()
        {
            EnsureCum();
            if (path.Length < 2) return;
            bool hidden = phase == 3;
            for (int i = 0; i < cars.Length; i++)
            {
                if (cars[i] == null) continue;
                if (cars[i].gameObject.activeSelf == hidden) cars[i].gameObject.SetActive(!hidden);
                if (hidden) continue;
                // Car i: its centre is i car-lengths behind the head (the head points towards the station).
                float d = Mathf.Max(0f, s - (i + 0.5f) * carLength);
                Sample(d, out var pos, out var dir);
                cars[i].SetPositionAndRotation(pos, Quaternion.LookRotation(dir, Vector3.up));
            }
        }

        void Sample(float d, out Vector3 pos, out Vector3 dir)
        {
            int lo = 0, hi = cum.Length - 1;
            while (hi - lo > 1) { int mid = (lo + hi) >> 1; if (cum[mid] <= d) lo = mid; else hi = mid; }
            float seg = Mathf.Max(1e-4f, cum[hi] - cum[lo]);
            pos = Vector3.Lerp(path[lo], path[hi], Mathf.Clamp01((d - cum[lo]) / seg));
            dir = path[hi] - path[lo];
            if (dir.sqrMagnitude < 1e-6f) dir = Vector3.forward;
        }

#if UNITY_EDITOR
        public void Configure(GameSession owner, Vector3[] line, float stopAt, Transform[] carTransforms, float length)
        {
            session = owner; path = line; stationAt = stopAt; cars = carTransforms; carLength = length;
        }
        public void DebugArrive() { phase = 1; s = stationAt; timer = 999f; Place(); }
#endif
    }
}
