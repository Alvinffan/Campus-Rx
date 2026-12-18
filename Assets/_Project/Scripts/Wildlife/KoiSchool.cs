using CampusRx.Core;
using UnityEngine;

namespace CampusRx.Wildlife
{
    /// <summary>
    /// Koi (锦鲤) wandering just under the surface of one lake or river. Each fish steers away from the shore by
    /// probing ahead, wiggles as it swims, and darts away when the player comes close to the bank.
    /// Fish are plain GameObjects sharing one procedurally built mesh; numbers and speeds come from WildlifeConfig.
    /// </summary>
    public sealed class KoiSchool : MonoBehaviour
    {
        [SerializeField] GameSession session;
        [SerializeField] WildlifeConfig config;
        [SerializeField] Vector2[] outline;
        [SerializeField] float waterLevel;
        [SerializeField] int count = 10;
        [SerializeField] int seed = 1;

        Transform[] fish;
        Vector2[] pos;
        float[] heading, speed, depth, phase, turnTimer, targetHeading, size;
        Rect bounds;
        Mesh mesh;
        System.Random rng;

        public void Configure(GameSession owner, WildlifeConfig settings, Vector2[] lakeOutline, float level, int fishCount, int randomSeed)
        {
            session = owner;
            config = settings;
            outline = lakeOutline;
            waterLevel = level;
            count = fishCount;
            seed = randomSeed;
        }

        void Awake()
        {
            if (config == null || outline == null || outline.Length < 3 || count <= 0) { enabled = false; return; }
            rng = new System.Random(seed);
            float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
            foreach (var p in outline)
            {
                minX = Mathf.Min(minX, p.x); maxX = Mathf.Max(maxX, p.x);
                minY = Mathf.Min(minY, p.y); maxY = Mathf.Max(maxY, p.y);
            }
            bounds = Rect.MinMaxRect(minX, minY, maxX, maxY);
            mesh = BuildFishMesh();

            fish = new Transform[count];
            pos = new Vector2[count];
            heading = new float[count]; speed = new float[count]; depth = new float[count];
            phase = new float[count]; turnTimer = new float[count]; targetHeading = new float[count]; size = new float[count];
            var mats = config.koiMaterials;
            for (int i = 0; i < count; i++)
            {
                pos[i] = RandomInside();
                heading[i] = targetHeading[i] = R(0f, 360f);
                speed[i] = config.koiSpeed * R(0.7f, 1.2f);
                depth[i] = R(config.koiDepth.x, config.koiDepth.y);
                phase[i] = R(0f, 10f);
                turnTimer[i] = R(1f, 5f);
                size[i] = R(config.koiLength.x, config.koiLength.y);
                var go = new GameObject("Koi");
                go.transform.SetParent(transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>();
                if (mats != null && mats.Length > 0) mr.sharedMaterial = mats[rng.Next(mats.Length)];
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                go.transform.localScale = Vector3.one * size[i];
                fish[i] = go.transform;
            }
        }

        void OnDestroy()
        {
            if (mesh != null) Destroy(mesh);
        }

        // Lazily (re)created: survives a script reload while playing, which clears non-serialized fields.
        float R(float a, float b) => a + (b - a) * (float)(rng ??= new System.Random(name.GetHashCode())).NextDouble();

        Vector2 RandomInside()
        {
            for (int k = 0; k < 200; k++)
            {
                var p = new Vector2(R(bounds.xMin, bounds.xMax), R(bounds.yMin, bounds.yMax));
                if (Contains(p) && Contains(p + Vector2.right * 1.5f) && Contains(p - Vector2.right * 1.5f)
                    && Contains(p + Vector2.up * 1.5f) && Contains(p - Vector2.up * 1.5f))
                    return p;
            }
            return bounds.center;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            Vector3 player = session != null && session.Player != null ? session.Player.position : new Vector3(1e6f, 0f, 1e6f);
            var p2 = new Vector2(player.x, player.z);
            float flee2 = config.koiFleeRadius * config.koiFleeRadius;
            float t = Time.time;
            for (int i = 0; i < count; i++)
            {
                Vector2 p = pos[i];
                float wantSpeed = config.koiSpeed;
                // Wander: pick a new heading now and then.
                turnTimer[i] -= dt;
                if (turnTimer[i] <= 0f)
                {
                    targetHeading[i] = heading[i] + R(-70f, 70f);
                    turnTimer[i] = R(2f, 6f);
                }
                // Flee from the player near the bank.
                Vector2 away = p - p2;
                if (away.sqrMagnitude < flee2)
                {
                    targetHeading[i] = Mathf.Atan2(away.x, away.y) * Mathf.Rad2Deg;
                    wantSpeed = config.koiFleeSpeed;
                }
                // Keep off the shore: probe ahead and to the sides, turn towards open water.
                float look = config.koiShoreLookAhead;
                Vector2 fwd = Dir(heading[i]);
                if (!Contains(p + fwd * look))
                {
                    bool left = Contains(p + Dir(heading[i] - 50f) * look);
                    bool right = Contains(p + Dir(heading[i] + 50f) * look);
                    targetHeading[i] = heading[i] + (left && !right ? -90f : right && !left ? 90f : 150f);
                    turnTimer[i] = R(1f, 3f);
                }
                heading[i] = Mathf.MoveTowardsAngle(heading[i], targetHeading[i], config.koiTurnRate * (wantSpeed > config.koiSpeed ? 2.5f : 1f) * dt);
                speed[i] = Mathf.MoveTowards(speed[i], wantSpeed, 3f * dt);
                Vector2 next = p + Dir(heading[i]) * speed[i] * dt;
                if (Contains(next)) pos[i] = next; // never leave the water
                else targetHeading[i] = heading[i] + 180f;

                // Swim wiggle: yaw oscillation faster when fleeing, slight bob.
                float freq = 3f + speed[i] * 4f;
                float wiggle = Mathf.Sin(t * freq + phase[i]) * (6f + speed[i] * 6f);
                var tr = fish[i];
                tr.SetPositionAndRotation(
                    new Vector3(pos[i].x, waterLevel - depth[i] + Mathf.Sin(t * 0.7f + phase[i]) * 0.03f, pos[i].y),
                    Quaternion.Euler(0f, heading[i] + wiggle, 0f));
            }
        }

        static Vector2 Dir(float deg)
        {
            float r = deg * Mathf.Deg2Rad;
            return new Vector2(Mathf.Sin(r), Mathf.Cos(r));
        }

        bool Contains(Vector2 pt)
        {
            if (!bounds.Contains(pt)) return false;
            bool inside = false;
            for (int i = 0, j = outline.Length - 1; i < outline.Length; j = i++)
            {
                Vector2 a = outline[i], b = outline[j];
                if ((a.y > pt.y) != (b.y > pt.y) && pt.x < (b.x - a.x) * (pt.y - a.y) / (b.y - a.y) + a.x)
                    inside = !inside;
            }
            return inside;
        }

        /// <summary>
        /// Unit-length koi facing +Z, built to read from above (how players see them): a body broadest at the
        /// shoulders with a blunt snout, pectoral and pelvic fins spread sideways, a broad flowing tail fanned out
        /// both flat and upright, and a long low dorsal fin.
        /// </summary>
        static Mesh BuildFishMesh()
        {
            const int rings = 11, around = 10;
            var v = new System.Collections.Generic.List<Vector3>();
            var tris = new System.Collections.Generic.List<int>();
            for (int r = 0; r < rings; r++)
            {
                float t = r / (float)(rings - 1);           // 0 tail .. 1 head
                float z = Mathf.Lerp(-0.40f, 0.5f, t);
                // Thick from the shoulders (t ~ 0.72) forward, rounded snout, slim tail stalk.
                float girth = t < 0.72f ? Mathf.Lerp(0.18f, 1f, Mathf.SmoothStep(0f, 1f, t / 0.72f)) : Mathf.Sqrt(Mathf.Max(0f, 1f - Mathf.Pow((t - 0.72f) / 0.28f, 2f)));
                girth = Mathf.Max(girth, r == rings - 1 ? 0f : 0.12f);
                float w = 0.12f * girth, h = 0.115f * girth;
                for (int a = 0; a < around; a++)
                {
                    float ang = a * Mathf.PI * 2f / around;
                    float y = Mathf.Sin(ang) * h;
                    v.Add(new Vector3(Mathf.Cos(ang) * w, y < 0f ? y * 0.8f : y, z)); // flatter belly
                }
            }
            for (int r = 0; r < rings - 1; r++)
                for (int a = 0; a < around; a++)
                {
                    int i0 = r * around + a, i1 = r * around + (a + 1) % around, i2 = i0 + around, i3 = i1 + around;
                    tris.Add(i0); tris.Add(i2); tris.Add(i1);
                    tris.Add(i1); tris.Add(i2); tris.Add(i3);
                }
            void Tri(Vector3 p0, Vector3 p1, Vector3 p2)
            {
                int s0 = v.Count;
                v.Add(p0); v.Add(p1); v.Add(p2);
                tris.Add(s0); tris.Add(s0 + 1); tris.Add(s0 + 2); // the material draws both sides
            }
            // Tail: a broad flowing fan, mostly flat so it shows from above, with an upright lobe pair.
            Vector3 root = new Vector3(0f, 0.01f, -0.38f);
            Vector3 notch = new Vector3(0f, 0.015f, -0.56f);
            foreach (float side in new[] { -1f, 1f })
            {
                Tri(root, new Vector3(0.16f * side, 0.03f, -0.70f), notch);
                Tri(root, new Vector3(0.06f * side, 0.02f, -0.48f), new Vector3(0.16f * side, 0.03f, -0.70f));
            }
            Tri(root, new Vector3(0f, 0.12f, -0.64f), notch);
            Tri(root, notch, new Vector3(0f, -0.09f, -0.62f));
            // Pectoral fins behind the gills, spread sideways and a little down; small pelvic fins further back.
            foreach (float side in new[] { -1f, 1f })
            {
                Tri(new Vector3(0.09f * side, -0.04f, 0.26f), new Vector3(0.23f * side, -0.07f, 0.12f), new Vector3(0.08f * side, -0.05f, 0.14f));
                Tri(new Vector3(0.07f * side, -0.06f, -0.02f), new Vector3(0.15f * side, -0.08f, -0.12f), new Vector3(0.06f * side, -0.06f, -0.10f));
            }
            // Long low dorsal fin.
            Tri(new Vector3(0f, 0.11f, 0.18f), new Vector3(0f, 0.17f, 0.02f), new Vector3(0f, 0.07f, -0.22f));
            Tri(new Vector3(0f, 0.11f, 0.18f), new Vector3(0f, 0.07f, -0.22f), new Vector3(0f, 0.10f, -0.05f));
            var m = new Mesh { name = "Koi (runtime)" };
            m.SetVertices(v);
            m.SetTriangles(tris, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }
    }
}
