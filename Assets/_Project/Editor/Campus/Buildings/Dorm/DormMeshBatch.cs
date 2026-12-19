using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CampusRx.Editor.Campus
{
    /// <summary>
    /// Collects axis-aligned boxes per material into one mesh each (the dorm shell has thousands of pieces),
    /// plus box colliders on one object and oriented ramp colliders. Building-local space.
    /// </summary>
    internal sealed class DormMeshBatch
    {
        sealed class Bucket
        {
            public readonly List<Vector3> v = new List<Vector3>();
            public readonly List<Vector3> n = new List<Vector3>();
            public readonly List<int> t = new List<int>();
        }

        readonly Dictionary<Material, Bucket> buckets = new Dictionary<Material, Bucket>();
        readonly List<(Vector3 c, Vector3 s)> colliders = new List<(Vector3, Vector3)>();
        readonly List<(Vector3 c, Vector3 s)> guards = new List<(Vector3, Vector3)>();
        readonly List<(Vector3 c, Vector3 s, Quaternion r)> ramps = new List<(Vector3, Vector3, Quaternion)>();

        /// <summary>Box by its min/max corners.</summary>
        public void Range(Material m, float xa, float xb, float ya, float yb, float za, float zb, bool collider = false) =>
            Box(m, new Vector3((xa + xb) * 0.5f, (ya + yb) * 0.5f, (za + zb) * 0.5f), new Vector3(Mathf.Abs(xb - xa), Mathf.Abs(yb - ya), Mathf.Abs(zb - za)), collider);

        public void Box(Material m, Vector3 c, Vector3 s, bool collider = false) => OrientedBox(m, c, s, Quaternion.identity, collider);

        public void OrientedBox(Material m, Vector3 c, Vector3 s, Quaternion r, bool collider = false)
        {
            if (s.x <= 0.001f || s.y <= 0.001f || s.z <= 0.001f) return;
            if (collider) colliders.Add((c, s));
            if (m == null) return;
            if (!buckets.TryGetValue(m, out var b)) buckets[m] = b = new Bucket();
            Vector3 h = s * 0.5f;
            Vector3 P(float x, float y, float z) => c + r * new Vector3(x * h.x, y * h.y, z * h.z);
            void Face(Vector3 a, Vector3 bb, Vector3 cc, Vector3 dd, Vector3 nrm)
            {
                int i = b.v.Count;
                b.v.Add(a); b.v.Add(bb); b.v.Add(cc); b.v.Add(dd);
                for (int k = 0; k < 4; k++) b.n.Add(nrm);
                // Unity: a triangle faces Cross(b - a, c - a) (clockwise seen from the front). This used to be flipped, so every
                // box showed its far faces (the ground-floor slab's visible face sat under the ground: grass showed through).
                if (Vector3.Dot(Vector3.Cross(bb - a, cc - a), nrm) >= 0f) { b.t.Add(i); b.t.Add(i + 1); b.t.Add(i + 2); b.t.Add(i); b.t.Add(i + 2); b.t.Add(i + 3); }
                else { b.t.Add(i); b.t.Add(i + 2); b.t.Add(i + 1); b.t.Add(i); b.t.Add(i + 3); b.t.Add(i + 2); }
            }
            Face(P(-1, 1, -1), P(1, 1, -1), P(1, 1, 1), P(-1, 1, 1), r * Vector3.up);
            Face(P(-1, -1, -1), P(-1, -1, 1), P(1, -1, 1), P(1, -1, -1), r * Vector3.down);
            Face(P(-1, -1, -1), P(1, -1, -1), P(1, 1, -1), P(-1, 1, -1), r * Vector3.back);
            Face(P(-1, -1, 1), P(-1, 1, 1), P(1, 1, 1), P(1, -1, 1), r * Vector3.forward);
            Face(P(1, -1, -1), P(1, -1, 1), P(1, 1, 1), P(1, 1, -1), r * Vector3.right);
            Face(P(-1, -1, -1), P(-1, 1, -1), P(-1, 1, 1), P(-1, -1, 1), r * Vector3.left);
        }

        /// <summary>Invisible collider only.</summary>
        public void Solid(float xa, float xb, float ya, float yb, float za, float zb) => Range(null, xa, xb, ya, yb, za, zb, true);

        /// <summary>Invisible guard (railings, balcony opening) on Ignore Raycast, so the camera passes through.</summary>
        public void Guard(float xa, float xb, float ya, float yb, float za, float zb) =>
            guards.Add((new Vector3((xa + xb) * 0.5f, (ya + yb) * 0.5f, (za + zb) * 0.5f), new Vector3(Mathf.Abs(xb - xa), Mathf.Abs(yb - ya), Mathf.Abs(zb - za))));

        /// <summary>Invisible walkable ramp whose top surface runs from <paramref name="a"/> to <paramref name="b"/> (centre line).</summary>
        public void Ramp(Vector3 a, Vector3 b, float width)
        {
            Vector3 dir = b - a;
            var rot = Quaternion.LookRotation(dir.normalized, Vector3.up);
            Vector3 normal = rot * Vector3.up;
            const float thick = 0.25f;
            ramps.Add(((a + b) * 0.5f - normal * thick * 0.5f, new Vector3(width, thick, dir.magnitude + 0.1f), rot));
        }

        public void Build(Transform parent, string prefix, List<Mesh> meshes)
        {
            foreach (var kv in buckets)
            {
                var mesh = new Mesh { name = $"{prefix}_{kv.Key.name}", indexFormat = kv.Value.v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                mesh.SetVertices(kv.Value.v);
                mesh.SetNormals(kv.Value.n);
                mesh.SetTriangles(kv.Value.t, 0);
                mesh.RecalculateBounds();
                meshes?.Add(mesh);
                var go = new GameObject($"{prefix}_{kv.Key.name}");
                go.transform.SetParent(parent, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = kv.Key;
                go.isStatic = true;
            }
            AddColliders(parent, $"{prefix}_Colliders", colliders, 0);
            AddColliders(parent, $"{prefix}_Guards", guards, 2);
            for (int i = 0; i < ramps.Count; i++)
            {
                var go = new GameObject($"{prefix}_Ramp_{i}");
                go.transform.SetParent(parent, false);
                go.transform.localPosition = ramps[i].c;
                go.transform.localRotation = ramps[i].r;
                go.AddComponent<BoxCollider>().size = ramps[i].s;
                go.isStatic = true;
            }
        }

        static void AddColliders(Transform parent, string name, List<(Vector3 c, Vector3 s)> list, int layer)
        {
            if (list.Count == 0) return;
            var go = new GameObject(name) { layer = layer };
            go.transform.SetParent(parent, false);
            go.isStatic = true;
            foreach (var (c, s) in list)
            {
                var bc = go.AddComponent<BoxCollider>();
                bc.center = c;
                bc.size = s;
            }
        }
    }
}
