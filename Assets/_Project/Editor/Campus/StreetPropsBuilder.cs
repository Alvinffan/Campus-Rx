using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace CampusRx.Editor.Campus
{
    /// <summary>
    /// Street furniture from the 「场景设定 · 常用道具」 sheet: courtyard lamps along roads, wooden benches and
    /// four-way sorting bins along the lake shores, vending machines by dorm and canteen doors.
    /// Geometry is merged per material per 80 m chunk; colliders are plain boxes.
    /// </summary>
    internal static class StreetPropsBuilder
    {
        public struct Door
        {
            public Vector2 position;
            public float yaw;
            public bool vending;
        }

        sealed class Batch
        {
            readonly Dictionary<(Vector2Int, Material), MeshBuilder> builders = new Dictionary<(Vector2Int, Material), MeshBuilder>();
            public MeshBuilder For(Vector2 p, Material m)
            {
                var key = (new Vector2Int(Mathf.FloorToInt(p.x / 80f), Mathf.FloorToInt(p.y / 80f)), m);
                if (!builders.TryGetValue(key, out var mb)) builders[key] = mb = new MeshBuilder();
                return mb;
            }
            public IEnumerable<KeyValuePair<(Vector2Int, Material), MeshBuilder>> All => builders;
        }

        sealed class Kit
        {
            public Material metal, wood, glow, lid, binBlue, binGreen, binRed, binGrey, vendBody, vendWindow, vendDark;
        }

        /// <returns>Ground positions of the props, so trees keep clear of them.</returns>
        public static List<Vector2> Build(Transform env, OsmCampusConfig config, List<(List<Vector2> pts, float width)> roads,
            List<List<Vector2>> water, List<List<Vector2>> footprints, List<Vector2> boundary, List<Door> doors, List<Mesh> meshes)
        {
            var kit = new Kit
            {
                metal = GreyboxKit.LoadOrCreateMaterial("M_Prop_Metal", new Color(0.25f, 0.27f, 0.28f)),
                wood = GreyboxKit.LoadOrCreateMaterial("M_Prop_BenchWood", new Color(0.65f, 0.47f, 0.31f)),
                glow = GreyboxKit.LoadOrCreateMaterial("M_Prop_LampGlow", new Color(0.95f, 0.89f, 0.69f)),
                lid = GreyboxKit.LoadOrCreateMaterial("M_Prop_BinLid", new Color(0.54f, 0.55f, 0.56f)),
                binBlue = GreyboxKit.LoadOrCreateMaterial("M_Prop_BinBlue", new Color(0.25f, 0.44f, 0.65f)),
                binGreen = GreyboxKit.LoadOrCreateMaterial("M_Prop_BinGreen", new Color(0.31f, 0.54f, 0.32f)),
                binRed = GreyboxKit.LoadOrCreateMaterial("M_Prop_BinRed", new Color(0.72f, 0.27f, 0.23f)),
                binGrey = GreyboxKit.LoadOrCreateMaterial("M_Prop_BinGrey", new Color(0.43f, 0.44f, 0.45f)),
                vendBody = GreyboxKit.LoadOrCreateMaterial("M_Prop_VendingBody", new Color(0.18f, 0.36f, 0.31f)),
                vendWindow = GreyboxKit.LoadOrCreateMaterial("M_Prop_VendingWindow", new Color(0.85f, 0.89f, 0.89f)),
                vendDark = GreyboxKit.LoadOrCreateMaterial("M_Prop_VendingDark", new Color(0.12f, 0.25f, 0.21f)),
            };
            if (kit.glow.HasProperty("_EmissionColor"))
            {
                kit.glow.EnableKeyword("_EMISSION");
                kit.glow.SetColor("_EmissionColor", kit.glow.GetColor("_BaseColor") * 0.6f);
            }

            var root = new GameObject("Street_Props").transform;
            root.SetParent(env);
            var colliders = new GameObject("Prop_Colliders").transform;
            colliders.SetParent(root);
            var batch = new Batch();
            var spots = new List<Vector2>();

            bool Free(Vector2 p, float clearance)
            {
                if (!PolygonUtil.Contains(boundary, p) || PolygonUtil.DistanceToOutline(boundary, p) < 2f) return false;
                if (water.Any(w => PolygonUtil.Contains(w, p) || PolygonUtil.DistanceToOutline(w, p) < 1.2f)) return false;
                if (footprints.Any(f => PolygonUtil.Contains(f, p) || PolygonUtil.DistanceToOutline(f, p) < clearance)) return false;
                if (doors.Any(d => (d.position - p).sqrMagnitude < 16f)) return false;
                return !spots.Any(s => (s - p).sqrMagnitude < 4f);
            }
            bool OnRoad(Vector2 p, float extra) => roads.Any(r => NearPolyline(p, r.pts, r.width * 0.5f + extra));

            // Lamps: every lampSpacing metres along roads wide enough to be lit, alternating sides.
            int lamps = 0;
            foreach (var r in roads.Where(r => r.width >= config.lampMinRoadWidth))
            {
                float carry = config.lampSpacing * 0.5f;
                int side = 1;
                for (int i = 1; i < r.pts.Count && lamps < config.maxLamps; i++)
                {
                    Vector2 a = r.pts[i - 1], b = r.pts[i];
                    float len = Vector2.Distance(a, b);
                    if (len < 0.1f) continue;
                    Vector2 dir = (b - a) / len, n = new Vector2(-dir.y, dir.x);
                    for (float s = carry; s < len && lamps < config.maxLamps; s += config.lampSpacing)
                    {
                        var p = a + dir * s + n * side * (r.width * 0.5f + 0.5f);
                        side = -side;
                        if (!Free(p, 1.0f) || OnRoad(p, 0.2f)) continue;
                        Lamp(batch, kit, p);
                        Collider(colliders, "Lamp", p, 0f, new Vector3(0.3f, 3.4f, 0.3f));
                        spots.Add(p);
                        lamps++;
                    }
                    carry = Mathf.Repeat(carry - len, config.lampSpacing);
                }
            }

            // Benches facing the water, a sorting bin beside every other one.
            int benches = 0;
            foreach (var w in water)
            {
                float perimeter = 0f;
                for (int i = 0; i < w.Count && benches < config.maxBenches; i++)
                {
                    Vector2 a = w[i], b = w[(i + 1) % w.Count];
                    float len = Vector2.Distance(a, b);
                    for (float s = Mathf.Repeat(-perimeter, config.benchSpacing); s < len && benches < config.maxBenches; s += config.benchSpacing)
                    {
                        Vector2 dir = (b - a) / len, n = new Vector2(-dir.y, dir.x);
                        var edge = a + dir * s;
                        // Outward normal: the side that is not inside the water polygon.
                        if (PolygonUtil.Contains(w, edge + n * 0.5f)) n = -n;
                        var p = edge + n * 2.6f;
                        if (!Free(p, 1.5f) || OnRoad(p, 0.3f)) continue;
                        float yaw = Mathf.Atan2(-n.x, -n.y) * Mathf.Rad2Deg; // face the water
                        Bench(batch, kit, p, yaw);
                        Collider(colliders, "Bench", p, yaw, new Vector3(1.6f, 0.9f, 0.6f));
                        spots.Add(p);
                        if (benches % 2 == 0)
                        {
                            var q = p + dir * 1.6f;
                            if (Free(q, 1.5f) && !OnRoad(q, 0.2f))
                            {
                                Bins(batch, kit, q, yaw);
                                Collider(colliders, "Bins", q, yaw, new Vector3(1.1f, 1.0f, 0.35f));
                                spots.Add(q);
                            }
                        }
                        benches++;
                    }
                    perimeter += len;
                }
            }

            // Vending machines beside dorm / canteen doors, against the wall.
            int vending = 0;
            foreach (var d in doors.Where(d => d.vending))
            {
                Vector3 f3 = Quaternion.Euler(0f, d.yaw, 0f) * Vector3.forward, r3 = Quaternion.Euler(0f, d.yaw, 0f) * Vector3.right;
                Vector2 f = new Vector2(f3.x, f3.z), right = new Vector2(r3.x, r3.z);
                var p = d.position + right * 3.2f + f * 0.55f;
                if (water.Any(w => PolygonUtil.Contains(w, p))) continue; // against the wall, so a road passing the door is fine
                Vending(batch, kit, p, d.yaw);
                Collider(colliders, "Vending", p, d.yaw, new Vector3(1.0f, 1.9f, 0.8f));
                spots.Add(p);
                vending++;
            }

            foreach (var kv in batch.All)
            {
                var mesh = kv.Value.ToMesh($"Props_{kv.Key.Item2.name}_{kv.Key.Item1.x}_{kv.Key.Item1.y}");
                if (mesh.vertexCount == 0) continue;
                var go = new GameObject(mesh.name);
                go.transform.SetParent(root, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = kv.Key.Item2;
                go.isStatic = true;
                meshes.Add(mesh);
            }
            Debug.Log($"[Campus Rx] Street props: {lamps} lamps, {benches} benches, {vending} vending machines.");
            return spots;
        }

        // ------------------------------------------------------------ shapes (metres, y up, local z = facing)

        static void Box(MeshBuilder mb, Vector2 p, float yaw, Vector3 local, Vector3 size)
        {
            // MeshBuilder.AddBox is axis-aligned, so rotated boxes go through AddOrientedBox.
            var rot = Quaternion.Euler(0f, yaw, 0f);
            mb.AddOrientedBox(new Vector3(p.x, 0f, p.y) + rot * local, size, rot);
        }

        static void Lamp(Batch b, Kit k, Vector2 p)
        {
            var m = b.For(p, k.metal);
            Box(m, p, 0f, new Vector3(0f, 0.08f, 0f), new Vector3(0.36f, 0.16f, 0.36f));
            Box(m, p, 0f, new Vector3(0f, 1.6f, 0f), new Vector3(0.12f, 3.2f, 0.12f));
            Box(m, p, 0f, new Vector3(0f, 3.55f, 0f), new Vector3(0.5f, 0.12f, 0.5f));
            Box(b.For(p, k.glow), p, 0f, new Vector3(0f, 3.35f, 0f), new Vector3(0.34f, 0.28f, 0.34f));
        }

        static void Bench(Batch b, Kit k, Vector2 p, float yaw)
        {
            var w = b.For(p, k.wood);
            var m = b.For(p, k.metal);
            Box(w, p, yaw, new Vector3(0f, 0.45f, 0.08f), new Vector3(1.6f, 0.05f, 0.18f));
            Box(w, p, yaw, new Vector3(0f, 0.45f, -0.14f), new Vector3(1.6f, 0.05f, 0.18f));
            Box(w, p, yaw, new Vector3(0f, 0.68f, -0.27f), new Vector3(1.6f, 0.12f, 0.04f));
            Box(w, p, yaw, new Vector3(0f, 0.86f, -0.27f), new Vector3(1.6f, 0.12f, 0.04f));
            foreach (float x in new[] { -0.68f, 0.68f })
            {
                Box(m, p, yaw, new Vector3(x, 0.22f, -0.03f), new Vector3(0.06f, 0.44f, 0.46f));
                Box(m, p, yaw, new Vector3(x, 0.66f, -0.3f), new Vector3(0.06f, 0.5f, 0.05f));
            }
        }

        static void Bins(Batch b, Kit k, Vector2 p, float yaw)
        {
            var mats = new[] { k.binBlue, k.binGreen, k.binRed, k.binGrey };
            for (int i = 0; i < 4; i++)
                Box(b.For(p, mats[i]), p, yaw, new Vector3(-0.39f + i * 0.26f, 0.45f, 0f), new Vector3(0.24f, 0.9f, 0.32f));
            Box(b.For(p, k.lid), p, yaw, new Vector3(0f, 0.93f, 0f), new Vector3(1.08f, 0.07f, 0.36f));
        }

        static void Vending(Batch b, Kit k, Vector2 p, float yaw)
        {
            Box(b.For(p, k.vendBody), p, yaw, new Vector3(0f, 0.92f, 0f), new Vector3(0.95f, 1.84f, 0.75f));
            Box(b.For(p, k.vendWindow), p, yaw, new Vector3(-0.1f, 1.15f, 0.38f), new Vector3(0.6f, 1.0f, 0.02f));
            var d = b.For(p, k.vendDark);
            Box(d, p, yaw, new Vector3(0.33f, 1.3f, 0.38f), new Vector3(0.14f, 0.36f, 0.02f));
            Box(d, p, yaw, new Vector3(-0.05f, 0.3f, 0.38f), new Vector3(0.55f, 0.18f, 0.02f));
        }

        static void Collider(Transform parent, string name, Vector2 p, float yaw, Vector3 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent);
            go.transform.SetPositionAndRotation(new Vector3(p.x, size.y * 0.5f, p.y), Quaternion.Euler(0f, yaw, 0f));
            go.AddComponent<BoxCollider>().size = size;
            go.isStatic = true;
        }

        static bool NearPolyline(Vector2 p, List<Vector2> pts, float lim)
        {
            for (int i = 1; i < pts.Count; i++)
                if (PolygonUtil.DistanceToSegment(p, pts[i - 1], pts[i]) < lim)
                    return true;
            return false;
        }
    }
}
