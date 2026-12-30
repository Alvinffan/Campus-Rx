using System.Collections.Generic;
using UnityEngine;

namespace CampusRx.Editor.Campus
{
    /// <summary>2D polygon helpers for the OSM campus builder (x = east, y = north).</summary>
    internal static class PolygonUtil
    {
        public static float SignedArea(IList<Vector2> p)
        {
            float a = 0f;
            for (int i = 0, j = p.Count - 1; i < p.Count; j = i++)
                a += (p[j].x * p[i].y) - (p[i].x * p[j].y);
            return a * 0.5f;
        }

        public static Vector2 Centroid(IList<Vector2> p)
        {
            var c = Vector2.zero;
            foreach (var v in p) c += v;
            return c / Mathf.Max(1, p.Count);
        }

        public static bool Contains(IList<Vector2> poly, Vector2 pt)
        {
            bool c = false;
            for (int i = 0, j = poly.Count - 1; i < poly.Count; j = i++)
                if ((poly[i].y > pt.y) != (poly[j].y > pt.y) &&
                    pt.x < (poly[j].x - poly[i].x) * (pt.y - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x)
                    c = !c;
            return c;
        }

        public static float DistanceToSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float t = ab.sqrMagnitude < 1e-6f ? 0f : Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            return Vector2.Distance(p, a + ab * t);
        }

        public static float DistanceToOutline(IList<Vector2> poly, Vector2 p)
        {
            float best = float.MaxValue;
            for (int i = 0, j = poly.Count - 1; i < poly.Count; j = i++)
                best = Mathf.Min(best, DistanceToSegment(p, poly[j], poly[i]));
            return best;
        }

        /// <summary>Remove consecutive duplicates; make counter-clockwise.</summary>
        public static List<Vector2> Clean(IList<Vector2> src)
        {
            var p = new List<Vector2>();
            foreach (var v in src)
                if (p.Count == 0 || (p[p.Count - 1] - v).sqrMagnitude > 0.0001f)
                    p.Add(v);
            if (p.Count > 2 && (p[0] - p[p.Count - 1]).sqrMagnitude <= 0.0001f)
                p.RemoveAt(p.Count - 1);
            if (SignedArea(p) < 0f)
                p.Reverse();
            return p;
        }

        /// <summary>Ear clipping of a simple CCW polygon; falls back to a fan if the polygon is self-intersecting.</summary>
        public static List<int> Triangulate(IList<Vector2> p)
        {
            var tris = new List<int>();
            var idx = new List<int>();
            for (int i = 0; i < p.Count; i++) idx.Add(i);
            int guard = p.Count * p.Count + 10;
            while (idx.Count > 3 && guard-- > 0)
            {
                bool clipped = false;
                for (int k = 0; k < idx.Count; k++)
                {
                    int i0 = idx[(k + idx.Count - 1) % idx.Count], i1 = idx[k], i2 = idx[(k + 1) % idx.Count];
                    Vector2 a = p[i0], b = p[i1], c = p[i2];
                    if (Cross(b - a, c - b) <= 1e-6f) continue; // reflex
                    bool empty = true;
                    foreach (int o in idx)
                        if (o != i0 && o != i1 && o != i2 && p[o] != a && p[o] != b && p[o] != c && InTriangle(p[o], a, b, c)) { empty = false; break; }
                    if (!empty) continue;
                    tris.Add(i0); tris.Add(i1); tris.Add(i2);
                    idx.RemoveAt(k);
                    clipped = true;
                    break;
                }
                if (!clipped) break;
            }
            if (idx.Count == 3) { tris.Add(idx[0]); tris.Add(idx[1]); tris.Add(idx[2]); }
            else for (int k = 1; k + 1 < idx.Count; k++) { tris.Add(idx[0]); tris.Add(idx[k]); tris.Add(idx[k + 1]); }
            return tris;
        }

        static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;

        public static float Area(IList<Vector2> p) => Mathf.Abs(SignedArea(p));

        static bool SegmentsCross(Vector2 a, Vector2 b, Vector2 c, Vector2 d)
        {
            float d1 = Cross(b - a, c - a), d2 = Cross(b - a, d - a), d3 = Cross(d - c, a - c), d4 = Cross(d - c, b - c);
            return ((d1 > 0f && d2 < 0f) || (d1 < 0f && d2 > 0f)) && ((d3 > 0f && d4 < 0f) || (d3 < 0f && d4 > 0f));
        }

        /// <summary>
        /// A CCW <paramref name="outer"/> polygon with holes cut in it, as one "keyhole" polygon for <see cref="Triangulate"/>:
        /// each hole (made CW) is joined to the outline by a zero-width bridge between the nearest mutually visible vertices.
        /// </summary>
        public static List<Vector2> WithHoles(List<Vector2> outer, IEnumerable<List<Vector2>> holes)
        {
            var poly = new List<Vector2>(outer);
            foreach (var src in holes)
            {
                if (src == null || src.Count < 3) continue;
                var h = new List<Vector2>(src);
                if (SignedArea(h) > 0f) h.Reverse();
                int bi = -1, bj = -1; float best = float.MaxValue;
                for (int i = 0; i < poly.Count; i++)
                    for (int j = 0; j < h.Count; j++)
                    {
                        float d = (poly[i] - h[j]).sqrMagnitude;
                        if (d >= best) continue;
                        Vector2 a = poly[i], b = h[j];
                        bool blocked = false;
                        for (int e = 0; e < poly.Count && !blocked; e++) blocked = SegmentsCross(a, b, poly[e], poly[(e + 1) % poly.Count]);
                        for (int e = 0; e < h.Count && !blocked; e++) blocked = SegmentsCross(a, b, h[e], h[(e + 1) % h.Count]);
                        if (blocked) continue;
                        best = d; bi = i; bj = j;
                    }
                if (bi < 0) continue;
                var merged = new List<Vector2>(poly.Count + h.Count + 2);
                for (int i = 0; i <= bi; i++) merged.Add(poly[i]);
                for (int k = 0; k <= h.Count; k++) merged.Add(h[(bj + k) % h.Count]);
                for (int i = bi; i < poly.Count; i++) merged.Add(poly[i]);
                poly = merged;
            }
            return poly;
        }

        static bool InTriangle(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            float d1 = Cross(b - a, p - a), d2 = Cross(c - b, p - b), d3 = Cross(a - c, p - c);
            return d1 >= 0f && d2 >= 0f && d3 >= 0f;
        }

        public static List<Vector2> ConvexHull(IList<Vector2> pts)
        {
            var s = new List<Vector2>(pts);
            s.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
            var h = new List<Vector2>();
            for (int pass = 0; pass < 2; pass++)
            {
                int start = h.Count;
                foreach (var v in s)
                {
                    while (h.Count >= start + 2 && Cross(h[h.Count - 1] - h[h.Count - 2], v - h[h.Count - 2]) <= 0f)
                        h.RemoveAt(h.Count - 1);
                    h.Add(v);
                }
                h.RemoveAt(h.Count - 1);
                s.Reverse();
            }
            return h;
        }

        /// <summary>Minimum-area oriented rectangle: centre, unit axis (along its first side) and full size along (axis, perpendicular).</summary>
        public static void OrientedBox(IList<Vector2> pts, out Vector2 centre, out Vector2 axis, out Vector2 size)
        {
            var hull = ConvexHull(pts);
            float bestArea = float.MaxValue;
            centre = Centroid(pts); axis = Vector2.right; size = Vector2.one;
            for (int i = 0; i < hull.Count; i++)
            {
                Vector2 e = hull[(i + 1) % hull.Count] - hull[i];
                if (e.sqrMagnitude < 1e-6f) continue;
                Vector2 u = e.normalized, v = new Vector2(-u.y, u.x);
                float minU = float.MaxValue, maxU = float.MinValue, minV = float.MaxValue, maxV = float.MinValue;
                foreach (var q in hull)
                {
                    float a = Vector2.Dot(q, u), b = Vector2.Dot(q, v);
                    minU = Mathf.Min(minU, a); maxU = Mathf.Max(maxU, a); minV = Mathf.Min(minV, b); maxV = Mathf.Max(maxV, b);
                }
                float area = (maxU - minU) * (maxV - minV);
                if (area < bestArea)
                {
                    bestArea = area;
                    axis = u;
                    size = new Vector2(maxU - minU, maxV - minV);
                    centre = u * (minU + maxU) * 0.5f + v * (minV + maxV) * 0.5f;
                }
            }
        }
    }
}
