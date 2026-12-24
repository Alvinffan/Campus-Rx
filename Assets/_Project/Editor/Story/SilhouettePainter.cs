using System;
using System.IO;
using UnityEngine;

namespace CampusRx.Editor.Story
{
    /// <summary>
    /// Tiny anti-aliased vector painter for the prologue's flat silhouette art: shapes are signed-distance functions,
    /// coverage = clamp(0.5 - distance / softness). Coordinates are pixels with the origin at the TOP-left (y down).
    /// </summary>
    internal sealed class SilhouettePainter
    {
        public readonly int W, H;
        readonly Color[] px; // row 0 = top

        public SilhouettePainter(int w, int h, Color clear)
        {
            W = w; H = h;
            px = new Color[w * h];
            for (int i = 0; i < px.Length; i++) px[i] = clear;
        }

        void Blend(int x, int y, Color c, float a)
        {
            if (a <= 0f) return;
            int i = y * W + x;
            Color d = px[i];
            float sa = c.a * a, da = d.a * (1f - sa), oa = sa + da;
            if (oa <= 1e-6f) { px[i] = new Color(0, 0, 0, 0); return; }
            px[i] = new Color((c.r * sa + d.r * da) / oa, (c.g * sa + d.g * da) / oa, (c.b * sa + d.b * da) / oa, oa);
        }

        /// <summary>Vertical gradient through (t, colour) stops, t = 0 top .. 1 bottom, over the whole canvas.</summary>
        public void Gradient(params (float t, Color c)[] stops)
        {
            for (int y = 0; y < H; y++)
            {
                float t = y / (float)(H - 1);
                Color c = stops[0].c;
                for (int k = 0; k < stops.Length - 1; k++)
                    if (t >= stops[k].t && t <= stops[k + 1].t)
                    {
                        float u = Mathf.InverseLerp(stops[k].t, stops[k + 1].t, t);
                        c = Color.Lerp(stops[k].c, stops[k + 1].c, u * u * (3f - 2f * u));
                    }
                if (t > stops[stops.Length - 1].t) c = stops[stops.Length - 1].c;
                for (int x = 0; x < W; x++) Blend(x, y, c, 1f);
            }
        }

        /// <summary>Fill an SDF over its bounding box (pixels).</summary>
        public void Fill(Func<Vector2, float> sdf, Rect bounds, Color c, float soft = 1f)
        {
            int x0 = Mathf.Max(0, Mathf.FloorToInt(bounds.xMin - soft - 1)), x1 = Mathf.Min(W - 1, Mathf.CeilToInt(bounds.xMax + soft + 1));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(bounds.yMin - soft - 1)), y1 = Mathf.Min(H - 1, Mathf.CeilToInt(bounds.yMax + soft + 1));
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    float d = sdf(new Vector2(x + 0.5f, y + 0.5f));
                    float a = Mathf.Clamp01(0.5f - d / soft);
                    if (soft > 1.5f) a = a * a * (3f - 2f * a);
                    Blend(x, y, c, a);
                }
        }

        public void Rect(float x, float y, float w, float h, Color c, float radius = 0f, float soft = 1f)
        {
            Vector2 centre = new Vector2(x + w * 0.5f, y + h * 0.5f), half = new Vector2(w * 0.5f, h * 0.5f);
            float r = Mathf.Min(radius, Mathf.Min(half.x, half.y));
            Fill(p =>
            {
                Vector2 q = new Vector2(Mathf.Abs(p.x - centre.x), Mathf.Abs(p.y - centre.y)) - half + new Vector2(r, r);
                return new Vector2(Mathf.Max(q.x, 0f), Mathf.Max(q.y, 0f)).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0f) - r;
            }, new Rect(x, y, w, h), c, soft);
        }

        public void Circle(float cx, float cy, float r, Color c, float soft = 1f) =>
            Fill(p => (p - new Vector2(cx, cy)).magnitude - r, new Rect(cx - r, cy - r, 2 * r, 2 * r), c, soft);

        public void Ellipse(float cx, float cy, float rx, float ry, Color c, float soft = 1f) =>
            Fill(p =>
            {
                Vector2 q = new Vector2((p.x - cx) / rx, (p.y - cy) / ry);
                return (q.magnitude - 1f) * Mathf.Min(rx, ry);
            }, new Rect(cx - rx, cy - ry, 2 * rx, 2 * ry), c, soft);

        /// <summary>A segment with round caps (limbs, poles).</summary>
        public void Capsule(Vector2 a, Vector2 b, float r, Color c, float soft = 1f)
        {
            Vector2 ab = b - a;
            float len2 = Mathf.Max(ab.sqrMagnitude, 1e-6f);
            Fill(p =>
            {
                float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / len2);
                return (p - (a + ab * t)).magnitude - r;
            }, new Rect(Mathf.Min(a.x, b.x) - r, Mathf.Min(a.y, b.y) - r, Mathf.Abs(ab.x) + 2 * r, Mathf.Abs(ab.y) + 2 * r), c, soft);
        }

        /// <summary>A limb that narrows from radius <paramref name="ra"/> at a to <paramref name="rb"/> at b (uneven capsule).</summary>
        public void Taper(Vector2 a, Vector2 b, float ra, float rb, Color c, float soft = 1f)
        {
            Vector2 pb = b - a;
            float h = Mathf.Max(pb.sqrMagnitude, 1e-4f), diff = ra - rb;
            if (diff * diff >= h) { Capsule(a, b, Mathf.Max(ra, rb), c, soft); return; }
            Vector2 cc = new Vector2(Mathf.Sqrt(h - diff * diff), diff);
            float r = Mathf.Max(ra, rb);
            Fill(p0 =>
            {
                Vector2 p = p0 - a;
                Vector2 q = new Vector2(Vector2.Dot(p, new Vector2(pb.y, -pb.x)), Vector2.Dot(p, pb)) / h;
                q.x = Mathf.Abs(q.x);
                float k = cc.x * q.y - cc.y * q.x, m = Vector2.Dot(cc, q), n = Vector2.Dot(q, q);
                if (k < 0f) return Mathf.Sqrt(h * n) - ra;
                if (k > cc.x) return Mathf.Sqrt(h * (n + 1f - 2f * q.y)) - rb;
                return m - ra;
            }, new Rect(Mathf.Min(a.x, b.x) - r, Mathf.Min(a.y, b.y) - r, Mathf.Abs(pb.x) + 2 * r, Mathf.Abs(pb.y) + 2 * r), c, soft);
        }

        /// <summary>Arbitrary polygon (even-odd), exact distance to the edges.</summary>
        public void Polygon(Vector2[] v, Color c, float soft = 1f)
        {
            float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
            foreach (var p in v) { minX = Mathf.Min(minX, p.x); minY = Mathf.Min(minY, p.y); maxX = Mathf.Max(maxX, p.x); maxY = Mathf.Max(maxY, p.y); }
            Fill(p =>
            {
                float d = (p - v[0]).sqrMagnitude, s = 1f;
                for (int i = 0, j = v.Length - 1; i < v.Length; j = i, i++)
                {
                    Vector2 e = v[j] - v[i], w = p - v[i];
                    Vector2 b = w - e * Mathf.Clamp01(Vector2.Dot(w, e) / Mathf.Max(e.sqrMagnitude, 1e-6f));
                    d = Mathf.Min(d, b.sqrMagnitude);
                    bool c1 = p.y >= v[i].y, c2 = p.y < v[j].y, c3 = e.x * w.y > e.y * w.x;
                    if ((c1 && c2 && c3) || (!c1 && !c2 && !c3)) s = -s;
                }
                return s * Mathf.Sqrt(d);
            }, new Rect(minX, minY, maxX - minX, maxY - minY), c, soft);
        }

        public void SavePng(string assetPath)
        {
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
            var flipped = new Color[px.Length];
            for (int y = 0; y < H; y++) Array.Copy(px, y * W, flipped, (H - 1 - y) * W, W);
            tex.SetPixels(flipped);
            tex.Apply();
            Directory.CreateDirectory(Path.GetDirectoryName(assetPath));
            File.WriteAllBytes(assetPath, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
        }
    }
}
