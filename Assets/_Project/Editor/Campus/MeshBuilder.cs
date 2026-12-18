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

        public bool IsEmpty => verts.Count == 0;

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

        /// <summary>Flat-shaded box rotated by <paramref name="rot"/> (props placed at an angle).</summary>
        public void AddOrientedBox(Vector3 centre, Vector3 size, Quaternion rot)
        {
            Vector3 h = size * 0.5f;
            Vector3 P(float x, float y, float z) => centre + rot * new Vector3(x * h.x, y * h.y, z * h.z);
            Vector3[] c = { P(-1, -1, -1), P(1, -1, -1), P(1, -1, 1), P(-1, -1, 1), P(-1, 1, -1), P(1, 1, -1), P(1, 1, 1), P(-1, 1, 1) };
            Quad(c[4], c[5], c[6], c[7], rot * Vector3.up);
            Quad(c[0], c[1], c[5], c[4], rot * Vector3.back);
            Quad(c[1], c[2], c[6], c[5], rot * Vector3.right);
            Quad(c[2], c[3], c[7], c[6], rot * Vector3.forward);
            Quad(c[3], c[0], c[4], c[7], rot * Vector3.left);
        }

        /// <summary>Smooth-shaded low-poly ellipsoid (lon x lat segments): soft rounded tree crowns.</summary>
        public void AddBlob(Vector3 centre, Vector3 radii, float yawDeg, int lon = 8, int lat = 5)
        {
            int start = verts.Count;
            float yaw = yawDeg * Mathf.Deg2Rad;
            for (int j = 0; j <= lat; j++)
            {
                float v = Mathf.PI * j / lat; // 0 = top
                for (int i = 0; i <= lon; i++)
                {
                    float u = yaw + 2f * Mathf.PI * i / lon;
                    var n = new Vector3(Mathf.Sin(v) * Mathf.Cos(u), Mathf.Cos(v), Mathf.Sin(v) * Mathf.Sin(u));
                    verts.Add(centre + Vector3.Scale(n, radii));
                    normals.Add(new Vector3(n.x / radii.x, n.y / radii.y, n.z / radii.z).normalized);
                    uvs.Add(new Vector2((float)i / lon, (float)j / lat));
                }
            }
            var list = tris[Mathf.Clamp(Submesh, 0, 1)];
            for (int j = 0; j < lat; j++)
                for (int i = 0; i < lon; i++)
                {
                    int a = start + j * (lon + 1) + i, b = a + 1, c = a + lon + 1, d = c + 1;
                    if (j > 0) { list.Add(a); list.Add(b); list.Add(c); }
                    if (j < lat - 1) { list.Add(b); list.Add(d); list.Add(c); }
                }
        }

        /// <summary>Smooth-sided cone standing on <paramref name="baseCentre"/> (cedar tiers).</summary>
        public void AddCone(Vector3 baseCentre, float radius, float height, float yawDeg, int sides = 8)
        {
            var list = tris[Mathf.Clamp(Submesh, 0, 1)];
            float slope = radius / height;
            Vector3 apex = baseCentre + Vector3.up * height;
            for (int i = 0; i < sides; i++)
            {
                float a0 = (yawDeg * Mathf.Deg2Rad) + 2f * Mathf.PI * i / sides, a1 = a0 + 2f * Mathf.PI / sides, am = (a0 + a1) * 0.5f;
                Vector3 d0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)), d1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1));
                Vector3 dm = new Vector3(Mathf.Cos(am), 0f, Mathf.Sin(am));
                int s = verts.Count;
                verts.Add(baseCentre + d0 * radius); normals.Add((d0 + Vector3.up * slope).normalized);
                verts.Add(baseCentre + d1 * radius); normals.Add((d1 + Vector3.up * slope).normalized);
                verts.Add(apex); normals.Add((dm + Vector3.up * slope).normalized);
                uvs.Add(Vector2.zero); uvs.Add(Vector2.right); uvs.Add(Vector2.up);
                list.Add(s); list.Add(s + 2); list.Add(s + 1);
            }
            // underside
            int c = verts.Count;
            verts.Add(baseCentre); normals.Add(Vector3.down); uvs.Add(Vector2.zero);
            for (int i = 0; i <= sides; i++)
            {
                float a = (yawDeg * Mathf.Deg2Rad) + 2f * Mathf.PI * i / sides;
                verts.Add(baseCentre + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * radius); normals.Add(Vector3.down); uvs.Add(Vector2.zero);
                if (i > 0) { list.Add(c); list.Add(c + i); list.Add(c + i + 1); }
            }
        }

        /// <summary>Quad a-b-c-d (in order around it) facing <paramref name="outward"/>; UVs = world xz in metres.</summary>
        public void AddQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward) => Quad(a, b, c, d, outward);

        /// <summary>Quad with explicit UVs (e.g. metres along a wall and metres up).</summary>
        public void AddQuadUV(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud)
        {
            Tri(a, b, c, outward, ua, ub, uc);
            Tri(a, c, d, outward, ua, uc, ud);
        }

        /// <summary>
        /// One quad (foliage card) with its own vertex normal, e.g. pointing out of a tree crown so alpha-cut
        /// leaves light like one soft volume. UV 0..1 (flipU mirrors it for variety).
        /// </summary>
        public void AddCard(Vector3 centre, Vector3 halfRight, Vector3 halfUp, Vector3 normal, bool flipU = false)
        {
            int s = verts.Count;
            verts.Add(centre - halfRight - halfUp);
            verts.Add(centre + halfRight - halfUp);
            verts.Add(centre + halfRight + halfUp);
            verts.Add(centre - halfRight + halfUp);
            for (int k = 0; k < 4; k++) normals.Add(normal);
            float u0 = flipU ? 1f : 0f, u1 = 1f - u0;
            uvs.Add(new Vector2(u0, 0f)); uvs.Add(new Vector2(u1, 0f)); uvs.Add(new Vector2(u1, 1f)); uvs.Add(new Vector2(u0, 1f));
            var list = tris[Mathf.Clamp(Submesh, 0, 1)];
            list.Add(s); list.Add(s + 2); list.Add(s + 1);
            list.Add(s); list.Add(s + 3); list.Add(s + 2);
        }

        /// <summary>Tapered cylinder from a to b with smooth normals; UV u = metres around, v = metres along.</summary>
        public void AddTaperedCylinder(Vector3 a, Vector3 b, float radiusA, float radiusB, int sides = 7)
        {
            Vector3 axis = b - a;
            float len = axis.magnitude;
            if (len < 1e-4f) return;
            Vector3 dir = axis / len;
            Vector3 side = Vector3.Cross(dir, Mathf.Abs(dir.y) < 0.95f ? Vector3.up : Vector3.right).normalized;
            Vector3 fwd = Vector3.Cross(side, dir);
            int s = verts.Count;
            float circ = Mathf.PI * (radiusA + radiusB);
            for (int i = 0; i <= sides; i++)
            {
                float t = 2f * Mathf.PI * i / sides;
                Vector3 n = side * Mathf.Cos(t) + fwd * Mathf.Sin(t);
                verts.Add(a + n * radiusA); normals.Add(n); uvs.Add(new Vector2(circ * i / sides, 0f));
                verts.Add(b + n * radiusB); normals.Add(n); uvs.Add(new Vector2(circ * i / sides, len));
            }
            var list = tris[Mathf.Clamp(Submesh, 0, 1)];
            for (int i = 0; i < sides; i++)
            {
                int i0 = s + i * 2, i1 = i0 + 1, i2 = i0 + 2, i3 = i0 + 3;
                list.Add(i0); list.Add(i1); list.Add(i3);
                list.Add(i0); list.Add(i3); list.Add(i2);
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
