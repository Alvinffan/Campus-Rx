using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CampusRx.Editor.Campus
{
    /// <summary>
    /// Small mesh accumulator for the lab building: flat-shaded boxes, cylinders, prisms and wall strips,
    /// grouped by material into submeshes so a whole set of props is one renderer. UVs are in metres
    /// (walls: u along the wall, v = height; caps: x/z), so tiled textures keep their real-world size.
    /// </summary>
    internal sealed class LabMeshKit
    {
        sealed class Part
        {
            public readonly List<int> tris = new List<int>();
        }

        readonly List<Vector3> verts = new List<Vector3>();
        readonly List<Vector3> normals = new List<Vector3>();
        readonly List<Vector2> uvs = new List<Vector2>();
        readonly List<Material> order = new List<Material>();
        readonly Dictionary<Material, Part> parts = new Dictionary<Material, Part>();

        public bool IsEmpty => verts.Count == 0;

        Part P(Material m)
        {
            if (!parts.TryGetValue(m, out var p))
            {
                p = new Part();
                parts[m] = p;
                order.Add(m);
            }
            return p;
        }

        /// <summary>Triangle facing <paramref name="outward"/> (winding fixed like MeshBuilder).</summary>
        public void Tri(Material m, Vector3 a, Vector3 b, Vector3 c, Vector3 outward, Vector2 ua, Vector2 ub, Vector2 uc)
        {
            Vector3 n = Vector3.Cross(b - a, c - a);
            if (n.sqrMagnitude < 1e-12f) return;
            if (Vector3.Dot(n, outward) < 0f) { (b, c) = (c, b); (ub, uc) = (uc, ub); n = -n; }
            n.Normalize();
            int i = verts.Count;
            verts.Add(a); verts.Add(b); verts.Add(c);
            normals.Add(n); normals.Add(n); normals.Add(n);
            uvs.Add(ua); uvs.Add(ub); uvs.Add(uc);
            var t = P(m).tris;
            t.Add(i); t.Add(i + 1); t.Add(i + 2);
        }

        /// <summary>Quad a-b-c-d (in order around the edge) facing <paramref name="outward"/>.</summary>
        public void Quad(Material m, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward,
            Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud)
        {
            Tri(m, a, b, c, outward, ua, ub, uc);
            Tri(m, a, c, d, outward, ua, uc, ud);
        }

        /// <summary>Vertical wall quad from a to b (ground points), y0..y1, u starting at <paramref name="u0"/>.</summary>
        public void WallQuad(Material m, Vector2 a, Vector2 b, float y0, float y1, Vector3 outward, float u0 = 0f)
        {
            float len = Vector2.Distance(a, b);
            Quad(m, new Vector3(a.x, y0, a.y), new Vector3(b.x, y0, b.y), new Vector3(b.x, y1, b.y), new Vector3(a.x, y1, a.y), outward,
                new Vector2(u0, y0), new Vector2(u0 + len, y0), new Vector2(u0 + len, y1), new Vector2(u0, y1));
        }

        /// <summary>Horizontal quad (cap) with x/z UVs.</summary>
        public void FlatQuad(Material m, Vector2 a, Vector2 b, Vector2 c, Vector2 d, float y, bool up)
        {
            Quad(m, new Vector3(a.x, y, a.y), new Vector3(b.x, y, b.y), new Vector3(c.x, y, c.y), new Vector3(d.x, y, d.y),
                up ? Vector3.up : Vector3.down, a, b, c, d);
        }

        /// <summary>Axis-aligned or rotated box.</summary>
        public void Box(Material m, Vector3 centre, Vector3 size, Quaternion rot)
        {
            Vector3 h = size * 0.5f;
            Vector3 P3(float x, float y, float z) => centre + rot * new Vector3(x * h.x, y * h.y, z * h.z);
            // +X / -X
            Quad(m, P3(1, -1, -1), P3(1, -1, 1), P3(1, 1, 1), P3(1, 1, -1), rot * Vector3.right,
                new Vector2(-h.z, -h.y), new Vector2(h.z, -h.y), new Vector2(h.z, h.y), new Vector2(-h.z, h.y));
            Quad(m, P3(-1, -1, 1), P3(-1, -1, -1), P3(-1, 1, -1), P3(-1, 1, 1), rot * Vector3.left,
                new Vector2(-h.z, -h.y), new Vector2(h.z, -h.y), new Vector2(h.z, h.y), new Vector2(-h.z, h.y));
            // +Z / -Z
            Quad(m, P3(1, -1, 1), P3(-1, -1, 1), P3(-1, 1, 1), P3(1, 1, 1), rot * Vector3.forward,
                new Vector2(-h.x, -h.y), new Vector2(h.x, -h.y), new Vector2(h.x, h.y), new Vector2(-h.x, h.y));
            Quad(m, P3(-1, -1, -1), P3(1, -1, -1), P3(1, 1, -1), P3(-1, 1, -1), rot * Vector3.back,
                new Vector2(-h.x, -h.y), new Vector2(h.x, -h.y), new Vector2(h.x, h.y), new Vector2(-h.x, h.y));
            // +Y / -Y
            Quad(m, P3(-1, 1, -1), P3(1, 1, -1), P3(1, 1, 1), P3(-1, 1, 1), rot * Vector3.up,
                new Vector2(-h.x, -h.z), new Vector2(h.x, -h.z), new Vector2(h.x, h.z), new Vector2(-h.x, h.z));
            Quad(m, P3(-1, -1, 1), P3(1, -1, 1), P3(1, -1, -1), P3(-1, -1, -1), rot * Vector3.down,
                new Vector2(-h.x, h.z), new Vector2(h.x, h.z), new Vector2(h.x, -h.z), new Vector2(-h.x, -h.z));
        }

        public void Box(Material m, Vector3 centre, Vector3 size) => Box(m, centre, size, Quaternion.identity);

        /// <summary>Upright frustum (cylinder when r0 == r1) from <paramref name="baseCentre"/> up by <paramref name="height"/>.</summary>
        public void Cylinder(Material m, Vector3 baseCentre, float r0, float r1, float height, int sides = 10, bool caps = true)
        {
            Vector3 top = baseCentre + Vector3.up * height;
            for (int i = 0; i < sides; i++)
            {
                float a0 = i * Mathf.PI * 2f / sides, a1 = (i + 1) * Mathf.PI * 2f / sides;
                Vector3 d0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)), d1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1));
                Vector3 outward = (d0 + d1).normalized;
                float u0 = a0 * r0, u1 = a1 * r0;
                Quad(m, baseCentre + d0 * r0, baseCentre + d1 * r0, top + d1 * r1, top + d0 * r1, outward,
                    new Vector2(u0, 0f), new Vector2(u1, 0f), new Vector2(u1, height), new Vector2(u0, height));
                if (!caps) continue;
                if (r1 > 1e-4f)
                    Tri(m, top, top + d0 * r1, top + d1 * r1, Vector3.up, Vector2.zero, new Vector2(d0.x, d0.z) * r1, new Vector2(d1.x, d1.z) * r1);
                if (r0 > 1e-4f)
                    Tri(m, baseCentre, baseCentre + d0 * r0, baseCentre + d1 * r0, Vector3.down, Vector2.zero, new Vector2(d0.x, d0.z) * r0, new Vector2(d1.x, d1.z) * r0);
            }
        }

        /// <summary>Prism over a CCW polygon (walls + top cap, optional bottom cap). Walls use <paramref name="side"/>, caps <paramref name="cap"/>.</summary>
        public void Prism(Material side, Material cap, List<Vector2> poly, float y0, float y1, bool bottom = false)
        {
            float u = 0f;
            for (int i = 0; i < poly.Count; i++)
            {
                Vector2 a = poly[i], b = poly[(i + 1) % poly.Count];
                Vector2 e = b - a;
                if (e.sqrMagnitude < 1e-6f) continue;
                WallQuad(side, a, b, y0, y1, new Vector3(e.y, 0f, -e.x), u);
                u += e.magnitude;
            }
            if (cap == null) return;
            var t = PolygonUtil.Triangulate(poly);
            for (int i = 0; i + 2 < t.Count; i += 3)
            {
                Vector2 a = poly[t[i]], b = poly[t[i + 1]], c = poly[t[i + 2]];
                Tri(cap, new Vector3(a.x, y1, a.y), new Vector3(b.x, y1, b.y), new Vector3(c.x, y1, c.y), Vector3.up, a, b, c);
                if (bottom)
                    Tri(cap, new Vector3(a.x, y0, a.y), new Vector3(b.x, y0, b.y), new Vector3(c.x, y0, c.y), Vector3.down, a, b, c);
            }
        }

        /// <summary>Flat polygon facing up or down.</summary>
        public void Polygon(Material m, List<Vector2> poly, float y, bool up)
        {
            var t = PolygonUtil.Triangulate(poly);
            for (int i = 0; i + 2 < t.Count; i += 3)
            {
                Vector2 a = poly[t[i]], b = poly[t[i + 1]], c = poly[t[i + 2]];
                Tri(m, new Vector3(a.x, y, a.y), new Vector3(b.x, y, b.y), new Vector3(c.x, y, c.y), up ? Vector3.up : Vector3.down, a, b, c);
            }
        }

        /// <summary>
        /// Thick wall following the CCW polyline <paramref name="outer"/>, with <paramref name="inner"/> the same points
        /// moved inwards. Closed ring or open strip (open ends get jamb faces). Top and bottom faces included.
        /// </summary>
        public void Strip(Material outside, Material inside, Material top, List<Vector2> outer, List<Vector2> inner,
            float y0, float y1, bool closed)
        {
            int n = outer.Count;
            int segs = closed ? n : n - 1;
            float u = 0f;
            for (int i = 0; i < segs; i++)
            {
                int j = (i + 1) % n;
                Vector2 a = outer[i], b = outer[j], ai = inner[i], bi = inner[j];
                Vector2 e = b - a;
                if (e.sqrMagnitude < 1e-6f) continue;
                var outward = new Vector3(e.y, 0f, -e.x);
                WallQuad(outside, a, b, y0, y1, outward, u);
                WallQuad(inside, ai, bi, y0, y1, -outward, u);
                if (top != null)
                {
                    FlatQuad(top, a, b, bi, ai, y1, true);
                    FlatQuad(top, a, b, bi, ai, y0, false);
                }
                u += e.magnitude;
            }
            if (closed || top == null) return;
            // Jambs at both ends.
            Vector2 s = outer[1] - outer[0], f = outer[n - 1] - outer[n - 2];
            WallQuad(top, outer[0], inner[0], y0, y1, new Vector3(-s.x, 0f, -s.y));
            WallQuad(top, outer[n - 1], inner[n - 1], y0, y1, new Vector3(f.x, 0f, f.y));
        }

        /// <summary>Builds one GameObject with one mesh (a submesh per material). Adds the mesh to <paramref name="meshes"/>.</summary>
        public GameObject Build(Transform parent, string name, string meshName, List<Mesh> meshes)
        {
            var mesh = new Mesh { name = meshName, indexFormat = verts.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.subMeshCount = order.Count;
            for (int i = 0; i < order.Count; i++)
                mesh.SetTriangles(parts[order[i]].tris, i);
            mesh.RecalculateBounds();
            meshes?.Add(mesh);
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = order.ToArray();
            go.isStatic = true;
            return go;
        }

        // ------------------------------------------------------------------ shapes

        /// <summary>CCW rounded rectangle centred at the origin (x = half width, y = half depth).</summary>
        public static List<Vector2> RoundRect(float hx, float hz, float r, int cornerSegs)
        {
            r = Mathf.Clamp(r, 0f, Mathf.Min(hx, hz));
            var pts = new List<Vector2>();
            var centres = new[] { new Vector2(hx - r, -hz + r), new Vector2(hx - r, hz - r), new Vector2(-hx + r, hz - r), new Vector2(-hx + r, -hz + r) };
            float[] start = { -90f, 0f, 90f, 180f };
            for (int c = 0; c < 4; c++)
                for (int i = 0; i <= cornerSegs; i++)
                {
                    float a = (start[c] + 90f * i / cornerSegs) * Mathf.Deg2Rad;
                    pts.Add(centres[c] + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r);
                }
            return pts;
        }

        /// <summary>
        /// The same rounded rectangle as an open CCW polyline that starts at (-gap/2, hz) on the front (+z) edge
        /// and ends at (+gap/2, hz): a ring with a doorway in the middle of the front.
        /// </summary>
        public static List<Vector2> RoundRectOpenFront(float hx, float hz, float r, int cornerSegs, float gap)
        {
            // RoundRect runs CCW from the back-right corner; corner 2 (front-left) starts at index 2 * (cornerSegs + 1).
            var ring = RoundRect(hx, hz, r, cornerSegs);
            int start = 2 * (cornerSegs + 1);
            var pts = new List<Vector2> { new Vector2(-gap * 0.5f, hz) };
            for (int k = 0; k < ring.Count; k++)
                pts.Add(ring[(start + k) % ring.Count]);
            pts.Add(new Vector2(gap * 0.5f, hz));
            return pts;
        }
    }
}
