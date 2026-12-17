using System.Collections.Generic;
using UnityEngine;

namespace CampusRx.Characters
{
    /// <summary>
    /// Accumulates simple smooth shapes (ellipsoid, rounded box, frustum, torus arc) into one mesh with per-vertex
    /// colours, for the CampusRx/Toon shader. Vertex colour alpha = outline weight (0 = no outline).
    /// </summary>
    public sealed class ToonMeshBuilder
    {
        readonly List<Vector3> verts = new List<Vector3>();
        readonly List<Vector3> normals = new List<Vector3>();
        readonly List<Color32> colors = new List<Color32>();
        readonly List<int> tris = new List<int>();

        public bool IsEmpty => verts.Count == 0;

        static readonly bool Linear = QualitySettings.activeColorSpace == ColorSpace.Linear;

        /// <summary>Style colours are sRGB hex values; vertex colours are read raw, so convert in linear projects.</summary>
        Color32 C(Color c, float outline)
        {
            Color32 k = Linear ? c.linear : c;
            k.a = (byte)Mathf.RoundToInt(Mathf.Clamp01(outline) * 255f);
            return k;
        }

        /// <summary>Ellipsoid with radii r, rotated by rot.</summary>
        public void Ellipsoid(Vector3 center, Vector3 r, Color color, float outline = 1f, Quaternion? rotation = null, int seg = 14)
        {
            var rot = rotation ?? Quaternion.identity;
            int rings = Mathf.Max(4, seg / 2 + 1), baseIndex = verts.Count;
            var col = C(color, outline);
            for (int i = 0; i <= rings; i++)
            {
                float v = Mathf.PI * i / rings;
                for (int j = 0; j <= seg; j++)
                {
                    float u = 2f * Mathf.PI * j / seg;
                    var d = new Vector3(Mathf.Sin(v) * Mathf.Cos(u), Mathf.Cos(v), Mathf.Sin(v) * Mathf.Sin(u));
                    var p = Vector3.Scale(d, r);
                    var n = new Vector3(d.x / Mathf.Max(r.x, 1e-4f), d.y / Mathf.Max(r.y, 1e-4f), d.z / Mathf.Max(r.z, 1e-4f)).normalized;
                    verts.Add(center + rot * p);
                    normals.Add(rot * n);
                    colors.Add(col);
                }
            }
            for (int i = 0; i < rings; i++)
                for (int j = 0; j < seg; j++)
                {
                    int a = baseIndex + i * (seg + 1) + j, b = a + seg + 1;
                    tris.Add(a); tris.Add(a + 1); tris.Add(b);
                    tris.Add(a + 1); tris.Add(b + 1); tris.Add(b);
                }
        }

        /// <summary>Upper part of an ellipsoid (fraction 0.5 = hemisphere) with a flat bottom cap.</summary>
        public void Dome(Vector3 center, Vector3 r, Color color, float fraction = 0.5f, Quaternion? rotation = null, int seg = 16)
        {
            var rot = rotation ?? Quaternion.identity;
            int rings = Mathf.Max(3, seg / 2), baseIndex = verts.Count;
            var col = C(color, 1f);
            float vMax = Mathf.PI * Mathf.Clamp01(fraction);
            for (int i = 0; i <= rings; i++)
            {
                float v = vMax * i / rings;
                for (int j = 0; j <= seg; j++)
                {
                    float u = 2f * Mathf.PI * j / seg;
                    var d = new Vector3(Mathf.Sin(v) * Mathf.Cos(u), Mathf.Cos(v), Mathf.Sin(v) * Mathf.Sin(u));
                    verts.Add(center + rot * Vector3.Scale(d, r));
                    normals.Add(rot * new Vector3(d.x / r.x, d.y / r.y, d.z / r.z).normalized);
                    colors.Add(col);
                }
            }
            for (int i = 0; i < rings; i++)
                for (int j = 0; j < seg; j++)
                {
                    int a = baseIndex + i * (seg + 1) + j, b = a + seg + 1;
                    tris.Add(a); tris.Add(a + 1); tris.Add(b);
                    tris.Add(a + 1); tris.Add(b + 1); tris.Add(b);
                }
            float yb = Mathf.Cos(vMax) * r.y, rr = Mathf.Sin(vMax);
            Cap(center + rot * new Vector3(0f, yb, 0f), rr, Vector3.down, rot, new Vector2(r.x, r.z), col, seg, false);
        }

        public void Sphere(Vector3 center, float radius, Color color, float outline = 1f, int seg = 14) =>
            Ellipsoid(center, Vector3.one * radius, color, outline, null, seg);

        /// <summary>Box of full size `size` with rounded edges of radius `radius` (clamped to half the smallest side).</summary>
        public void RoundedBox(Vector3 center, Vector3 size, float radius, Color color, float outline = 1f, Quaternion? rotation = null, int n = 7)
        {
            var rot = rotation ?? Quaternion.identity;
            var h = size * 0.5f;
            radius = Mathf.Min(radius, Mathf.Min(h.x, Mathf.Min(h.y, h.z)));
            var inner = new Vector3(h.x - radius, h.y - radius, h.z - radius);
            var col = C(color, outline);
            // Six faces of a subdivided cube; each grid point is pushed onto the rounded surface.
            Vector3[] faceN = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
            foreach (var fn in faceN)
            {
                Vector3 ax1 = fn.x != 0 ? Vector3.forward : Vector3.right;
                Vector3 ax2 = Vector3.Cross(fn, ax1);
                int baseIndex = verts.Count;
                for (int i = 0; i <= n; i++)
                    for (int j = 0; j <= n; j++)
                    {
                        // Cluster samples towards the edges where the curvature is.
                        float s = Bias(i / (float)n) * 2f - 1f, t = Bias(j / (float)n) * 2f - 1f;
                        var unit = fn + ax1 * s + ax2 * t; // on the [-1,1] cube surface
                        var p = Vector3.Scale(unit, h);
                        var q = new Vector3(Mathf.Clamp(p.x, -inner.x, inner.x), Mathf.Clamp(p.y, -inner.y, inner.y), Mathf.Clamp(p.z, -inner.z, inner.z));
                        var d = p - q;
                        var nrm = d.sqrMagnitude > 1e-10f ? d.normalized : fn;
                        verts.Add(center + rot * (q + nrm * radius));
                        normals.Add(rot * nrm);
                        colors.Add(col);
                    }
                for (int i = 0; i < n; i++)
                    for (int j = 0; j < n; j++)
                    {
                        int a = baseIndex + i * (n + 1) + j, b = a + n + 1;
                        tris.Add(a); tris.Add(b); tris.Add(a + 1);
                        tris.Add(a + 1); tris.Add(b); tris.Add(b + 1);
                    }
            }
        }

        static float Bias(float x) => 0.5f - 0.5f * Mathf.Cos(x * Mathf.PI) * 0.65f - (0.5f - x) * 0.35f;

        /// <summary>Capped cone frustum standing on `bottom` along the rotated up axis.</summary>
        public void Frustum(Vector3 bottom, float rBottom, float rTop, float height, Color color, float outline = 1f, Quaternion? rotation = null,
            int seg = 16, Vector2? squash = null)
        {
            var rot = rotation ?? Quaternion.identity;
            var sq = squash ?? Vector2.one; // x / z scale of the cross-section
            var col = C(color, outline);
            float slope = (rBottom - rTop) / Mathf.Max(height, 1e-4f);
            int side = verts.Count;
            for (int k = 0; k <= 1; k++)
                for (int j = 0; j <= seg; j++)
                {
                    float u = 2f * Mathf.PI * j / seg, r = k == 0 ? rBottom : rTop;
                    var dir = new Vector3(Mathf.Cos(u) * sq.x, 0f, Mathf.Sin(u) * sq.y);
                    verts.Add(bottom + rot * (dir * r + Vector3.up * (k * height)));
                    normals.Add(rot * new Vector3(Mathf.Cos(u) / sq.x, slope, Mathf.Sin(u) / sq.y).normalized);
                    colors.Add(col);
                }
            for (int j = 0; j < seg; j++)
            {
                int a = side + j, b = side + seg + 1 + j;
                tris.Add(a); tris.Add(b); tris.Add(a + 1);
                tris.Add(a + 1); tris.Add(b); tris.Add(b + 1);
            }
            Cap(bottom, rBottom, Vector3.down, rot, sq, col, seg, false);
            if (rTop > 1e-4f) Cap(bottom + rot * Vector3.up * height, rTop, Vector3.up, rot, sq, col, seg, true);
        }

        void Cap(Vector3 centre, float r, Vector3 n, Quaternion rot, Vector2 sq, Color32 col, int seg, bool up)
        {
            int c = verts.Count;
            verts.Add(centre); normals.Add(rot * n); colors.Add(col);
            for (int j = 0; j <= seg; j++)
            {
                float u = 2f * Mathf.PI * j / seg;
                verts.Add(centre + rot * new Vector3(Mathf.Cos(u) * sq.x * r, 0f, Mathf.Sin(u) * sq.y * r));
                normals.Add(rot * n); colors.Add(col);
            }
            for (int j = 0; j < seg; j++)
            {
                if (up) { tris.Add(c); tris.Add(c + j + 2); tris.Add(c + j + 1); }
                else { tris.Add(c); tris.Add(c + j + 1); tris.Add(c + j + 2); }
            }
        }

        /// <summary>Torus (or an arc of one, angles in degrees) lying in the rotated XY plane, centred at `center`.</summary>
        public void Torus(Vector3 center, float major, float minor, Color color, float outline = 1f, Quaternion? rotation = null,
            float fromDeg = 0f, float toDeg = 360f, int seg = 20, int tube = 6)
        {
            var rot = rotation ?? Quaternion.identity;
            var col = C(color, outline);
            int baseIndex = verts.Count;
            for (int i = 0; i <= seg; i++)
            {
                float a = Mathf.Deg2Rad * Mathf.Lerp(fromDeg, toDeg, i / (float)seg);
                var ring = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                for (int j = 0; j <= tube; j++)
                {
                    float b = 2f * Mathf.PI * j / tube;
                    var n = ring * Mathf.Cos(b) + Vector3.forward * Mathf.Sin(b);
                    verts.Add(center + rot * (ring * major + n * minor));
                    normals.Add(rot * n);
                    colors.Add(col);
                }
            }
            for (int i = 0; i < seg; i++)
                for (int j = 0; j < tube; j++)
                {
                    int a = baseIndex + i * (tube + 1) + j, b = a + tube + 1;
                    tris.Add(a); tris.Add(b); tris.Add(a + 1);
                    tris.Add(a + 1); tris.Add(b); tris.Add(b + 1);
                }
            if (toDeg - fromDeg < 359f)
            {
                // Round the arc ends.
                for (int e = 0; e < 2; e++)
                {
                    float a = Mathf.Deg2Rad * (e == 0 ? fromDeg : toDeg);
                    Sphere(center + rot * (new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * major), minor, color, outline, 6);
                }
            }
        }

        /// <summary>A stick between two points (capsule-ish: thin frustum with rounded ends).</summary>
        public void Stick(Vector3 a, Vector3 b, float radius, Color color, float outline = 1f)
        {
            var d = b - a;
            if (d.sqrMagnitude < 1e-8f) return;
            Frustum(a, radius, radius, d.magnitude, color, outline, Quaternion.FromToRotation(Vector3.up, d), 8);
        }

        public Mesh ToMesh(string name)
        {
            var mesh = new Mesh { name = name };
            if (verts.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetColors(colors);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            mesh.UploadMeshData(true);
            return mesh;
        }
    }
}
