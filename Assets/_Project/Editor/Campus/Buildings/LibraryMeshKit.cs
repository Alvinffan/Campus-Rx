using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CampusRx.Editor.Campus
{
    /// <summary>
    /// Flat-shaded mesh accumulator for the library and museum: any number of submeshes and metre UVs on every
    /// face (vertical faces: u = metres along the wall, v = height; horizontal faces: u = x, v = z), so tiled
    /// stone / glass textures keep their scale on every side.
    /// </summary>
    internal sealed class LibraryMeshKit
    {
        readonly List<Vector3> verts = new List<Vector3>();
        readonly List<Vector3> normals = new List<Vector3>();
        readonly List<Vector2> uvs = new List<Vector2>();
        readonly List<int>[] tris;

        public int Sub { get; set; }

        public LibraryMeshKit(int submeshes)
        {
            tris = new List<int>[submeshes];
            for (int i = 0; i < submeshes; i++) tris[i] = new List<int>();
        }

        static Vector2 Uv(Vector3 p, Vector3 n)
        {
            if (Mathf.Abs(n.y) > 0.6f) return new Vector2(p.x, p.z);
            var t = Vector3.Cross(Vector3.up, new Vector3(n.x, 0f, n.z)).normalized;
            return new Vector2(Vector3.Dot(p, t), p.y);
        }

        public void Tri(Vector3 a, Vector3 b, Vector3 c, Vector3 outward)
        {
            Vector3 n = Vector3.Cross(b - a, c - a);
            if (n.sqrMagnitude < 1e-10f) return;
            if (Vector3.Dot(n, outward) < 0f) { (b, c) = (c, b); n = -n; }
            n.Normalize();
            int i = verts.Count;
            verts.Add(a); verts.Add(b); verts.Add(c);
            normals.Add(n); normals.Add(n); normals.Add(n);
            uvs.Add(Uv(a, n)); uvs.Add(Uv(b, n)); uvs.Add(Uv(c, n));
            var list = tris[Mathf.Clamp(Sub, 0, tris.Length - 1)];
            list.Add(i); list.Add(i + 1); list.Add(i + 2);
        }

        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward)
        {
            Tri(a, b, c, outward);
            Tri(a, c, d, outward);
        }

        /// <summary>Axis-aligned box between two corners (any order).</summary>
        public void Box(Vector3 p, Vector3 q, bool bottom = false)
        {
            Vector3 lo = Vector3.Min(p, q), hi = Vector3.Max(p, q);
            if (hi.x - lo.x < 1e-4f || hi.y - lo.y < 1e-4f || hi.z - lo.z < 1e-4f) return;
            Vector3 C(int x, int y, int z) => new Vector3(x == 0 ? lo.x : hi.x, y == 0 ? lo.y : hi.y, z == 0 ? lo.z : hi.z);
            Quad(C(0, 1, 0), C(1, 1, 0), C(1, 1, 1), C(0, 1, 1), Vector3.up);
            if (bottom) Quad(C(0, 0, 0), C(1, 0, 0), C(1, 0, 1), C(0, 0, 1), Vector3.down);
            Quad(C(0, 0, 0), C(1, 0, 0), C(1, 1, 0), C(0, 1, 0), Vector3.back);
            Quad(C(0, 0, 1), C(1, 0, 1), C(1, 1, 1), C(0, 1, 1), Vector3.forward);
            Quad(C(0, 0, 0), C(0, 0, 1), C(0, 1, 1), C(0, 1, 0), Vector3.left);
            Quad(C(1, 0, 0), C(1, 0, 1), C(1, 1, 1), C(1, 1, 0), Vector3.right);
        }

        /// <summary>
        /// Solid between y = lo(s) and y = hi(s) for s in [s0, s1], spanning e in [e0, e1]. alongX: s = x, e = z;
        /// otherwise s = z, e = x. The cap at e1 goes to <paramref name="capSub"/>, everything else to Sub.
        /// </summary>
        public void Swept(Func<float, float> lo, Func<float, float> hi, float s0, float s1, int n, float e0, float e1,
            bool alongX, int capSub = -1, bool bottom = false)
        {
            int keep = Sub;
            if (capSub < 0) capSub = Sub;
            Vector3 P(float s, float y, float e) => alongX ? new Vector3(s, y, e) : new Vector3(e, y, s);
            Vector3 eAxis = alongX ? Vector3.forward : Vector3.right;
            for (int i = 0; i < n; i++)
            {
                float a = Mathf.Lerp(s0, s1, i / (float)n), b = Mathf.Lerp(s0, s1, (i + 1) / (float)n);
                float la = lo(a), lb = lo(b), ha = hi(a), hb = hi(b);
                // caps
                Sub = capSub;
                Quad(P(a, la, e1), P(b, lb, e1), P(b, hb, e1), P(a, ha, e1), eAxis);
                Sub = keep;
                Quad(P(a, la, e0), P(b, lb, e0), P(b, hb, e0), P(a, ha, e0), -eAxis);
                // top
                float slope = (hb - ha) / Mathf.Max(1e-4f, b - a);
                Vector3 up = alongX ? new Vector3(-slope, 1f, 0f) : new Vector3(0f, 1f, -slope);
                Quad(P(a, ha, e0), P(b, hb, e0), P(b, hb, e1), P(a, ha, e1), up);
                if (bottom)
                {
                    float sl = (lb - la) / Mathf.Max(1e-4f, b - a);
                    Vector3 dn = alongX ? new Vector3(sl, -1f, 0f) : new Vector3(0f, -1f, sl);
                    Quad(P(a, la, e0), P(b, lb, e0), P(b, lb, e1), P(a, la, e1), dn);
                }
            }
            Vector3 sAxis = alongX ? Vector3.right : Vector3.forward;
            Quad(P(s0, lo(s0), e0), P(s0, lo(s0), e1), P(s0, hi(s0), e1), P(s0, hi(s0), e0), -sAxis);
            Quad(P(s1, lo(s1), e0), P(s1, lo(s1), e1), P(s1, hi(s1), e1), P(s1, hi(s1), e0), sAxis);
            Sub = keep;
        }

        public Mesh ToMesh(string name)
        {
            var m = new Mesh { name = name };
            if (verts.Count > 65000) m.indexFormat = IndexFormat.UInt32;
            m.SetVertices(verts);
            m.SetNormals(normals);
            m.SetUVs(0, uvs);
            m.subMeshCount = tris.Length;
            for (int i = 0; i < tris.Length; i++) m.SetTriangles(tris[i], i);
            m.RecalculateBounds();
            return m;
        }
    }

    /// <summary>
    /// One building face for grid facades: origin = centre of the face on the outer plane at the ground,
    /// t = to the right seen from outside, n = outward. Face-local (u along, v = y, w outward).
    /// </summary>
    internal readonly struct LibraryFace
    {
        public readonly Vector3 origin, t, n;
        public readonly float length;

        public LibraryFace(Vector3 origin, Vector3 n, float length)
        {
            this.origin = origin; this.n = n; this.length = length;
            t = Vector3.Cross(Vector3.up, n).normalized;
        }

        public Vector3 P(float u, float v, float w) => origin + t * u + n * w + Vector3.up * v;

        /// <summary>The four outer faces of an axis-aligned rectangle (x0..x1, z0..z1): front(+z), right, back, left.</summary>
        public static LibraryFace[] Around(float x0, float x1, float z0, float z1)
        {
            float cx = (x0 + x1) * 0.5f, cz = (z0 + z1) * 0.5f;
            return new[]
            {
                new LibraryFace(new Vector3(cx, 0f, z1), Vector3.forward, x1 - x0),
                new LibraryFace(new Vector3(x1, 0f, cz), Vector3.right, z1 - z0),
                new LibraryFace(new Vector3(cx, 0f, z0), Vector3.back, x1 - x0),
                new LibraryFace(new Vector3(x0, 0f, cz), Vector3.left, z1 - z0),
            };
        }

        public void Box(LibraryMeshKit kit, float u0, float u1, float v0, float v1, float w0, float w1) =>
            kit.Box(P(u0, v0, w0), P(u1, v1, w1));

        /// <summary>
        /// Stone grid over a recessed glass core: <paramref name="cols"/> left→right, negative = solid stone
        /// (full height), positive = window column (a stone slab at the bottom of each row). Widths are scaled
        /// to the face length. Frame depth = recess (outer plane at w = 0).
        /// </summary>
        public void Grid(LibraryMeshKit kit, int stoneSub, float[] cols, float y0, int rows, float rowH, float slabH, float recess)
        {
            float total = 0f;
            foreach (var c in cols) total += Mathf.Abs(c);
            float k = length / total, u = -length * 0.5f;
            int keep = kit.Sub;
            kit.Sub = stoneSub;
            foreach (var c in cols)
            {
                float wdt = Mathf.Abs(c) * k;
                if (c < 0f) Box(kit, u, u + wdt, y0, y0 + rows * rowH, -recess, 0f);
                else
                    for (int r = 0; r < rows; r++)
                        Box(kit, u - 0.01f, u + wdt + 0.01f, y0 + r * rowH, y0 + r * rowH + slabH, -recess, 0f);
                u += wdt;
            }
            kit.Sub = keep;
        }
    }
}
