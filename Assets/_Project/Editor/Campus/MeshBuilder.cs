using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CampusRx.Editor.Campus
{
    /// <summary>Accumulates flat-shaded geometry for the OSM campus (ground XZ = map x/y).</summary>
    internal sealed class MeshBuilder
    {
        readonly List<Vector3> verts = new List<Vector3>();
        readonly List<Vector3> normals = new List<Vector3>();
        readonly List<Vector2> uvs = new List<Vector2>();
        readonly List<int>[] tris = { new List<int>(), new List<int>() };

        /// <summary>Submesh new triangles go to (0 or 1). AddExtrusion uses 0 for walls, 1 for the roof.</summary>
        public int Submesh { get; set; }

        static Vector3 V(Vector2 p, float y) => new Vector3(p.x, y, p.y);

        /// <summary>Triangle with flat normal; winding fixed so the face points along <paramref name="outward"/>.</summary>
        void Tri(Vector3 a, Vector3 b, Vector3 c, Vector3 outward) =>
            Tri(a, b, c, outward, new Vector2(a.x, a.z), new Vector2(b.x, b.z), new Vector2(c.x, c.z));

        void Tri(Vector3 a, Vector3 b, Vector3 c, Vector3 outward, Vector2 ua, Vector2 ub, Vector2 uc)
        {
            Vector3 n = Vector3.Cross(b - a, c - a);
            if (Vector3.Dot(n, outward) < 0f) { (b, c) = (c, b); (ub, uc) = (uc, ub); n = -n; }
            n.Normalize();
            int i = verts.Count;
            verts.Add(a); verts.Add(b); verts.Add(c);
            normals.Add(n); normals.Add(n); normals.Add(n);
            uvs.Add(ua); uvs.Add(ub); uvs.Add(uc);
            var list = tris[Mathf.Clamp(Submesh, 0, 1)];
            list.Add(i); list.Add(i + 1); list.Add(i + 2);
        }

        void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward)
        {
            Tri(a, b, c, outward);
            Tri(a, c, d, outward);
        }

        public void AddFlatPolygon(List<Vector2> poly, float y)
        {
            if (poly.Count < 3) return;
            var t = PolygonUtil.Triangulate(poly);
            for (int i = 0; i + 2 < t.Count; i += 3)
                Tri(V(poly[t[i]], y), V(poly[t[i + 1]], y), V(poly[t[i + 2]], y), Vector3.up);
        }

        /// <summary>Prism: walls + flat roof. <paramref name="poly"/> must be CCW (PolygonUtil.Clean).</summary>
        public void AddExtrusion(List<Vector2> poly, float height) => AddExtrusion(poly, 0f, height);

        /// <summary>Prism from <paramref name="bottom"/> to <paramref name="top"/> (no floor face).</summary>
        public void AddExtrusion(List<Vector2> poly, float bottom, float top)
        {
            float height = top;
            int keep = Submesh;
            Submesh = 1;
            AddFlatPolygon(poly, height);
            Submesh = 0;
            // Walls: u = metres along the perimeter, v = metres up, so a tiled facade texture keeps its scale.
            float u = 0f;
            for (int i = 0; i < poly.Count; i++)
            {
                Vector2 a = poly[i], b = poly[(i + 1) % poly.Count];
                Vector2 e = b - a;
                float len = e.magnitude;
                if (len < 1e-3f) continue;
                var outward = new Vector3(e.y, 0f, -e.x); // right of a->b is outside for CCW
                // Snap each wall to whole facade bays so windows don't get cut at corners.
                float u1 = u + len;
                Vector2 t0 = new Vector2(u, bottom), t1 = new Vector2(u1, bottom), t2 = new Vector2(u1, height), t3 = new Vector2(u, height);
                Tri(V(a, bottom), V(b, bottom), V(b, height), outward, t0, t1, t2);
                Tri(V(a, bottom), V(b, height), V(a, height), outward, t0, t2, t3);
                u = u1;
            }
            Submesh = keep;
        }

        /// <summary>Flat road piece from a to b, extended by half its width at both ends so joints overlap.</summary>
        public void AddSegment(Vector2 a, Vector2 b, float width, float y)
        {
            Vector2 d = b - a;
            float len = d.magnitude;
            if (len < 0.01f) return;
            Vector2 dir = d / len, n = new Vector2(-dir.y, dir.x) * (width * 0.5f);
            Vector2 a2 = a - dir * width * 0.5f, b2 = b + dir * width * 0.5f;
            Quad(V(a2 - n, y), V(b2 - n, y), V(b2 + n, y), V(a2 + n, y), Vector3.up);
        }

        public void AddBox(Vector3 centre, Vector3 size)
        {
            Vector3 h = size * 0.5f;
            Vector3[] c =
            {
                centre + new Vector3(-h.x, -h.y, -h.z), centre + new Vector3(h.x, -h.y, -h.z), centre + new Vector3(h.x, -h.y, h.z), centre + new Vector3(-h.x, -h.y, h.z),
                centre + new Vector3(-h.x, h.y, -h.z), centre + new Vector3(h.x, h.y, -h.z), centre + new Vector3(h.x, h.y, h.z), centre + new Vector3(-h.x, h.y, h.z),
            };
            Quad(c[4], c[5], c[6], c[7], Vector3.up);
            Quad(c[0], c[1], c[5], c[4], Vector3.back);
            Quad(c[1], c[2], c[6], c[5], Vector3.right);
            Quad(c[2], c[3], c[7], c[6], Vector3.forward);
            Quad(c[3], c[0], c[4], c[7], Vector3.left);
        }

        /// <summary>Six-sided double cone with a short middle band: a cheap stylised tree crown.</summary>
        public void AddLowPolyCanopy(Vector3 centre, float radius, float halfHeight, float yawDeg)
        {
            const int sides = 6;
            var ring = new Vector3[sides];
            var ring2 = new Vector3[sides];
            for (int i = 0; i < sides; i++)
            {
                float a = (yawDeg + i * 360f / sides) * Mathf.Deg2Rad;
                var off = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * radius;
                ring[i] = centre + off + Vector3.down * halfHeight * 0.25f;
                ring2[i] = centre + off * 0.92f + Vector3.up * halfHeight * 0.25f;
            }
            Vector3 top = centre + Vector3.up * halfHeight, bottom = centre + Vector3.down * halfHeight * 0.8f;
            for (int i = 0; i < sides; i++)
            {
                int j = (i + 1) % sides;
                Vector3 mid = (ring[i] + ring[j]) * 0.5f - centre;
                Tri(ring2[i], ring2[j], top, (mid + Vector3.up * radius).normalized);
                Quad(ring[i], ring[j], ring2[j], ring2[i], mid.normalized);
                Tri(ring[i], ring[j], bottom, (mid + Vector3.down * radius).normalized);
            }
        }

        public Mesh ToMesh(string name)
        {
            var mesh = new Mesh { name = name, indexFormat = verts.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.subMeshCount = tris[1].Count > 0 ? 2 : 1;
            mesh.SetTriangles(tris[0], 0);
            if (tris[1].Count > 0) mesh.SetTriangles(tris[1], 1);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
