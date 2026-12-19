using System.Collections.Generic;
using CampusRx.Core;
using UnityEngine;

namespace CampusRx.Wildlife
{
    /// <summary>
    /// The black swans of 镜湖 (Reference/天鹅*.jpeg): families of a mother, a father and a line of cygnets
    /// paddling around the lake; now and then a family climbs out and waddles along the lakeside path and back.
    /// One Update drives every bird (no per-bird scripts). Lake outline and shore routes are baked in by the
    /// campus builder.
    /// </summary>
    public sealed class SwanFlock : MonoBehaviour
    {
        [SerializeField] GameSession session;
        [SerializeField] WildlifeConfig config;
        [Tooltip("For feeding (swan feed from the campus shop); optional.")]
        [SerializeField] CampusRx.Shop.ShopService shop;
        [Tooltip("Lake outline on the ground (x, z), world space.")]
        [SerializeField] Vector2[] lake;
        [SerializeField] float waterHeight = 0.04f;
        [SerializeField] SwanRoute[] shoreRoutes;

        enum Mode { Swim, ToShore, Walk, Return }

        sealed class Bird
        {
            public Transform t;
            public Vector3 pos;
            public float heading;   // degrees, 0 = +Z
            public Bird leader;     // cygnets (and the father) follow someone
            public float bob;
        }

        sealed class Family
        {
            public Bird lead;
            public readonly List<Bird> members = new List<Bird>();
            public Mode mode;
            public Vector3 target;
            public SwanRoute route;
            public int routeIndex, routeDir;
            public float rest;
        }

        readonly List<Family> families = new List<Family>();
        readonly List<Bird> birds = new List<Bird>();
        Rect bounds;
        int toastDay = -1;

#if UNITY_EDITOR
        public void SetShop(CampusRx.Shop.ShopService service) => shop = service;
#endif

        public bool AnyFamilyOnLand
        {
            get
            {
                foreach (var f in families)
                    if (f.mode == Mode.Walk) return true;
                return false;
            }
        }

        /// <summary>Tests / story: send the first family onto land now, starting at the shore. Returns the land point it walks to.</summary>
        public Vector3? ForceShoreWalk()
        {
            if (shoreRoutes == null || shoreRoutes.Length == 0) return null;
            foreach (var fam in families)
            {
                if (fam.members.Count < 2) continue;
                fam.route = shoreRoutes[0];
                var start = fam.route.points[Mathf.Min(1, fam.route.points.Length - 1)];
                foreach (var b in fam.members) b.pos = start;
                fam.mode = Mode.Walk;
                fam.routeIndex = Mathf.Min(2, fam.route.points.Length - 1);
                fam.routeDir = 1;
                return fam.route.points[fam.route.points.Length - 1];
            }
            return null;
        }

        void Start()
        {
            if (config == null || lake == null || lake.Length < 3)
            {
                enabled = false;
                return;
            }
            float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
            foreach (var p in lake) { minX = Mathf.Min(minX, p.x); maxX = Mathf.Max(maxX, p.x); minY = Mathf.Min(minY, p.y); maxY = Mathf.Max(maxY, p.y); }
            bounds = Rect.MinMaxRect(minX, minY, maxX, maxY);

            for (int f = 0; f < config.swanFamilies + config.extraAdultSwans; f++)
            {
                bool loner = f >= config.swanFamilies;
                var fam = new Family { mode = Mode.Swim };
                var start = RandomWaterPoint();
                fam.lead = Spawn(AnimalBodies.Swan(transform, config.swanBody, config.swanBeak), start, null);
                fam.members.Add(fam.lead);
                if (!loner)
                {
                    Bird prev = fam.lead;
                    for (int c = 0; c < config.cygnetsPerFamily; c++)
                    {
                        prev = Spawn(AnimalBodies.Cygnet(transform, config.cygnetBody, config.swanBeak), start, prev);
                        fam.members.Add(prev);
                    }
                    fam.members.Add(Spawn(AnimalBodies.Swan(transform, config.swanBody, config.swanBeak), start, prev)); // father at the back
                    fam.lead.t.gameObject.AddComponent<SwanWatch>().Init(config, shop);
                }
                fam.target = RandomWaterPoint();
                families.Add(fam);
            }
        }

        Bird Spawn(Transform t, Vector3 at, Bird leader)
        {
            var b = new Bird { t = t, pos = at, heading = Random.Range(0f, 360f), leader = leader, bob = Random.value * 10f };
            t.position = at;
            birds.Add(b);
            return b;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            Vector3 player = session != null && session.Player != null ? session.Player.position : new Vector3(1e6f, 0f, 1e6f);
            foreach (var fam in families)
                UpdateFamily(fam, dt, player);
            foreach (var b in birds)
            {
                if (b.leader != null)
                    Follow(b, dt);
                b.bob += dt;
                b.t.SetPositionAndRotation(b.pos + Vector3.up * (Mathf.Sin(b.bob * 2.1f) * 0.012f), Quaternion.Euler(0f, b.heading, 0f));
            }
        }

        void UpdateFamily(Family fam, float dt, Vector3 player)
        {
            var lead = fam.lead;
            switch (fam.mode)
            {
                case Mode.Swim:
                    if (fam.rest > 0f) { fam.rest -= dt; break; }
                    if (Flat(player - lead.pos).sqrMagnitude < config.swanShyRadius * config.swanShyRadius)
                        fam.target = AwayFrom(lead.pos, player);
                    if (MoveTowards(lead, fam.target, config.swimSpeed, dt))
                    {
                        fam.target = RandomWaterPoint();
                        fam.rest = Random.Range(1f, 6f);
                    }
                    if (fam.members.Count > 1 && shoreRoutes != null && shoreRoutes.Length > 0 && IsDaytime()
                        && Random.value < config.shoreWalkChancePerSecond * dt && !AnyFamilyOnLand)
                    {
                        fam.route = shoreRoutes[Random.Range(0, shoreRoutes.Length)];
                        fam.mode = Mode.ToShore;
                    }
                    break;
                case Mode.ToShore:
                    if (MoveTowards(lead, fam.route.points[0], config.swimSpeed, dt))
                    {
                        fam.mode = Mode.Walk;
                        fam.routeIndex = 1;
                        fam.routeDir = 1;
                        if (session != null && Flat(player - lead.pos).magnitude < config.walkToastRadius && session.Clock != null
                            && session.Clock.Now.Day != toastDay)
                        {
                            toastDay = session.Clock.Now.Day;
                            session.Toast("wildlife.swans_on_road");
                        }
                    }
                    break;
                case Mode.Walk:
                    var pts = fam.route.points;
                    if (MoveTowards(lead, pts[fam.routeIndex], config.swanWalkSpeed, dt))
                    {
                        if (fam.routeIndex == pts.Length - 1) fam.routeDir = -1;
                        fam.routeIndex += fam.routeDir;
                        if (fam.routeIndex <= 0)
                        {
                            fam.mode = Mode.Return;
                            fam.target = pts[0];
                        }
                    }
                    break;
                case Mode.Return:
                    if (MoveTowards(lead, fam.target, config.swimSpeed, dt))
                    {
                        fam.mode = Mode.Swim;
                        fam.target = RandomWaterPoint();
                    }
                    break;
            }
            // Height: on the water while inside the lake, on the path otherwise, up the slipway in between.
            foreach (var b in fam.members)
            {
                float y = Contains(new Vector2(b.pos.x, b.pos.z)) ? waterHeight : 0.02f;
                if (fam.route != null && fam.route.points != null && fam.route.points.Length > 1 && fam.mode != Mode.Swim)
                    y = Mathf.Max(y, SlipwayHeight(fam.route, b.pos, y));
                b.pos.y = y;
            }
        }

        /// <summary>Slipway surface: from <see cref="SlipwayStartDepth"/> under the water at points[0] up to the bank top at the shore (points[1]).</summary>
        public const float SlipwayStartDepth = -0.15f, SlipwayTop = 0.06f;

        float SlipwayHeight(SwanRoute route, Vector3 p, float fallback)
        {
            Vector3 a = route.points[0], b = route.points[1];
            Vector3 ab = Flat(b - a), ap = Flat(p - a);
            float len2 = ab.sqrMagnitude;
            if (len2 < 0.01f) return fallback;
            float t = Vector3.Dot(ap, ab) / len2;
            if (t < 0f || t > 1f || (ap - ab * t).magnitude > 1.0f) return fallback;
            return Mathf.Lerp(waterHeight + SlipwayStartDepth, SlipwayTop, t);
        }

        void Follow(Bird b, float dt)
        {
            Vector3 to = Flat(b.leader.pos - b.pos);
            float d = to.magnitude;
            float gap = config.cygnetSpacing;
            if (d > gap)
            {
                float speed = Mathf.Min(config.swimSpeed * 2.5f, (d - gap) * 2f);
                b.pos += to / d * speed * dt;
                b.heading = Mathf.MoveTowardsAngle(b.heading, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, config.swanTurnRate * 2f * dt);
            }
        }

        /// <returns>True when arrived.</returns>
        bool MoveTowards(Bird b, Vector3 target, float speed, float dt)
        {
            Vector3 to = Flat(target - b.pos);
            float d = to.magnitude;
            if (d < 0.3f) return true;
            float want = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
            b.heading = Mathf.MoveTowardsAngle(b.heading, want, config.swanTurnRate * dt);
            float align = Mathf.Clamp01(Mathf.Cos(Mathf.DeltaAngle(b.heading, want) * Mathf.Deg2Rad));
            var step = Quaternion.Euler(0f, b.heading, 0f) * Vector3.forward * speed * Mathf.Max(0.2f, align) * dt;
            b.pos += step;
            return false;
        }

        bool IsDaytime()
        {
            if (session == null || session.Clock == null) return true;
            int m = session.Clock.Now.MinuteOfDay;
            return m >= config.shoreWalkFrom.Minutes && m < config.shoreWalkUntil.Minutes;
        }

        Vector3 RandomWaterPoint()
        {
            for (int i = 0; i < 40; i++)
            {
                var p = new Vector2(Random.Range(bounds.xMin, bounds.xMax), Random.Range(bounds.yMin, bounds.yMax));
                if (Contains(p) && DistanceToShore(p) > config.shoreMargin)
                    return new Vector3(p.x, waterHeight, p.y);
            }
            var c = Vector2.zero;
            foreach (var v in lake) c += v;
            c /= lake.Length;
            return new Vector3(c.x, waterHeight, c.y);
        }

        Vector3 AwayFrom(Vector3 from, Vector3 threat)
        {
            Vector3 dir = Flat(from - threat).normalized;
            for (float dist = 6f; dist > 1f; dist -= 1f)
            {
                var p = from + dir * dist;
                if (Contains(new Vector2(p.x, p.z))) return new Vector3(p.x, waterHeight, p.z);
            }
            return RandomWaterPoint();
        }

        bool Contains(Vector2 pt)
        {
            bool c = false;
            for (int i = 0, j = lake.Length - 1; i < lake.Length; j = i++)
                if ((lake[i].y > pt.y) != (lake[j].y > pt.y) &&
                    pt.x < (lake[j].x - lake[i].x) * (pt.y - lake[i].y) / (lake[j].y - lake[i].y) + lake[i].x)
                    c = !c;
            return c;
        }

        float DistanceToShore(Vector2 p)
        {
            float best = float.MaxValue;
            for (int i = 0, j = lake.Length - 1; i < lake.Length; j = i++)
            {
                Vector2 a = lake[j], ab = lake[i] - a;
                float t = ab.sqrMagnitude < 1e-6f ? 0f : Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
                best = Mathf.Min(best, Vector2.Distance(p, a + ab * t));
            }
            return best;
        }

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

#if UNITY_EDITOR
        /// <summary>Editor-only setup from the campus builder.</summary>
        public void Configure(GameSession owner, WildlifeConfig settings, Vector2[] lakeOutline, float water, SwanRoute[] routes)
        {
            session = owner; config = settings; lake = lakeOutline; waterHeight = water; shoreRoutes = routes;
        }
#endif
    }
}
