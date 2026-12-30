using UnityEngine;

namespace CampusRx.Core
{
    /// <summary>
    /// Cars on the streets outside the wall (OuterCityBuilder): each car drives along one lane polyline (a major
    /// street, offset to the right-hand side), wraps round at the end, and the pool thins out at night. Scenery only:
    /// no colliders, no per-frame allocation.
    /// </summary>
    public sealed class OuterTraffic : MonoBehaviour
    {
        [System.Serializable]
        public sealed class Lane
        {
            public Vector3[] points = new Vector3[0];
            [HideInInspector] public float[] cum;
            public float Length => cum != null && cum.Length > 0 ? cum[cum.Length - 1] : 0f;
        }

        [SerializeField] GameSession session;
        [SerializeField] Lane[] lanes = new Lane[0];
        [SerializeField] Transform[] cars = new Transform[0];
        [SerializeField] int[] carLane = new int[0];
        [SerializeField] Vector2 speedRange = new Vector2(9f, 14f);
        [Tooltip("Share of cars on the road at night (23:00–6:00).")]
        [SerializeField, Range(0f, 1f)] float nightShare = 0.25f;

        float[] pos, speed;
        bool[] nightOff;

        void Awake()
        {
            foreach (var l in lanes)
            {
                l.cum = new float[l.points.Length];
                for (int i = 1; i < l.points.Length; i++) l.cum[i] = l.cum[i - 1] + Vector3.Distance(l.points[i - 1], l.points[i]);
            }
            pos = new float[cars.Length]; speed = new float[cars.Length]; nightOff = new bool[cars.Length];
            for (int i = 0; i < cars.Length; i++)
            {
                var l = lanes[carLane[i]];
                pos[i] = Random.value * l.Length;
                speed[i] = Random.Range(speedRange.x, speedRange.y);
                nightOff[i] = Random.value > nightShare;
            }
        }

        void Update()
        {
            bool night = false;
            if (session != null && session.Clock != null)
            {
                int h = session.Clock.Now.MinuteOfDay / 60;
                night = h >= 23 || h < 6;
            }
            float dt = Time.deltaTime;
            for (int i = 0; i < cars.Length; i++)
            {
                var car = cars[i];
                if (car == null) continue;
                bool show = !(night && nightOff[i]);
                if (car.gameObject.activeSelf != show) car.gameObject.SetActive(show);
                if (!show) continue;
                var l = lanes[carLane[i]];
                float len = l.Length;
                if (len < 1f) continue;
                pos[i] += speed[i] * dt;
                if (pos[i] > len) pos[i] -= len;
                Sample(l, pos[i], out var p, out var d);
                car.SetPositionAndRotation(p, Quaternion.LookRotation(d, Vector3.up));
            }
        }

        static void Sample(Lane l, float d, out Vector3 p, out Vector3 dir)
        {
            var cum = l.cum;
            int lo = 0, hi = cum.Length - 1;
            while (hi - lo > 1) { int mid = (lo + hi) >> 1; if (cum[mid] <= d) lo = mid; else hi = mid; }
            float seg = Mathf.Max(1e-4f, cum[hi] - cum[lo]);
            p = Vector3.Lerp(l.points[lo], l.points[hi], Mathf.Clamp01((d - cum[lo]) / seg));
            dir = l.points[hi] - l.points[lo];
            if (dir.sqrMagnitude < 1e-6f) dir = Vector3.forward;
        }

#if UNITY_EDITOR
        public void Configure(GameSession s, Lane[] laneList, Transform[] carList, int[] laneOfCar)
        {
            session = s; lanes = laneList; cars = carList; carLane = laneOfCar;
        }
        /// <summary>Editor shots / build: spread the cars along their lanes now.</summary>
        public void DebugPlace() { Awake(); Update(); }
#endif
    }
}
