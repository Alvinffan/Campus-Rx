using System.Collections.Generic;
using UnityEngine;

namespace CampusRx.Editor.Campus
{
    /// <summary>
    /// Paints the phone / full-screen campus map from the campus data, in the style of a printed campus map
    /// (Reference/部分地图.jpeg): pale green campus, white roads with grey edges, blue water, light grey-blue
    /// buildings with outlines, warm highlighted gameplay buildings, a blue running track. Supersampled 2x.
    /// The OSM builder fills <see cref="Pending"/>; PhoneSetup paints it instead of the old top-down photo render.
    /// </summary>
    internal static class MapPainter
    {
        internal sealed class Sketch
        {
            public List<Vector2> boundary;
            public readonly List<List<Vector2>> water = new List<List<Vector2>>();
            public readonly List<(string kind, List<Vector2> pts)> areas = new List<(string, List<Vector2>)>();
            public readonly List<(List<Vector2> pts, float width)> roads = new List<(List<Vector2>, float)>();
            public readonly List<List<Vector2>> buildings = new List<List<Vector2>>();
            public readonly List<List<Vector2>> places = new List<List<Vector2>>();
            public List<Vector2> track;
            // Outside the wall (OuterCityBuilder): streets (major = yellow), neighbour blocks, the metro / rail viaducts, the station.
            public readonly List<(List<Vector2> pts, float width, bool major)> outerRoads = new List<(List<Vector2>, float, bool)>();
            public readonly List<List<Vector2>> outerBuildings = new List<List<Vector2>>();
            public readonly List<(List<Vector2> pts, bool metro)> rails = new List<(List<Vector2>, bool)>();
            public List<Vector2> station;
        }

        /// <summary>Set by the OSM campus builder, consumed (and cleared) by PhoneSetup.</summary>
        internal static Sketch Pending;

        static Color32 C(string hex) => ColorUtility.TryParseHtmlString(hex, out var c) ? (Color32)c : new Color32(255, 0, 255, 255);

        static readonly Color32 Outside = C("#E6E9E1"), Campus = C("#DCEBD2"), Grass = C("#CBE5BE"), Wood = C("#B5D8A8"),
            Pitch = C("#A9D59F"), PitchLine = C("#F4FAF0"), Parking = C("#E2E3E2"),
            WaterFill = C("#A7CBEA"), WaterEdge = C("#86B2DA"), RoadEdge = C("#C3CCD6"), Road = C("#FFFFFF"),
            Building = C("#E3E7EE"), BuildingEdge = C("#AEB8C6"), Place = C("#F5E2BE"), PlaceEdge = C("#CFA86E"),
            Track = C("#7FA6DA"), TrackInner = C("#A9D59F"), Wall = C("#B9BFB5"),
            OuterBuilding = C("#DDDAD2"), OuterBuildingEdge = C("#C2BEB4"), MajorRoad = C("#FBE3A0"), MajorRoadEdge = C("#E2C77E"),
            Metro = C("#1E9BDB"), Rail = C("#9AA1AA"), StationFill = C("#1E9BDB");

        public static Texture2D Paint(Sketch s, Vector2 min, Vector2 max, int resolution)
        {
            const int ss = 2;
            int n = resolution * ss;
            var px = new Color32[n * n];
            var painter = new Raster(px, n, min, max);

            painter.Clear(Outside);
            foreach (var b in s.outerBuildings) { painter.Fill(b, OuterBuilding); painter.Stroke(b, 0.5f, OuterBuildingEdge, closed: true); }
            foreach (var (pts, width, major) in s.outerRoads) painter.Stroke(pts, width + 1.4f, major ? MajorRoadEdge : RoadEdge, closed: false);
            foreach (var (pts, width, major) in s.outerRoads) painter.Stroke(pts, width, major ? MajorRoad : Road, closed: false);
            if (s.boundary != null) { painter.Fill(s.boundary, Campus); painter.Stroke(s.boundary, 1.2f, Wall, closed: true); }
            foreach (var (kind, pts) in s.areas)
            {
                switch (kind)
                {
                    case "grass": painter.Fill(pts, Grass); break;
                    case "wood": case "scrub": painter.Fill(pts, Wood); break;
                    case "pitch": painter.Fill(pts, Pitch); painter.Stroke(pts, 0.5f, PitchLine, closed: true); break;
                    case "parking": painter.Fill(pts, Parking); break;
                    case "pool": painter.Fill(pts, WaterFill); break;
                }
            }
            if (s.track != null && s.track.Count >= 3)
            {
                painter.Fill(s.track, Track);
                var c = Centroid(s.track);
                var inner = new List<Vector2>();
                foreach (var p in s.track) inner.Add(c + (p - c) * 0.78f);
                painter.Fill(inner, TrackInner);
            }
            foreach (var w in s.water) painter.Fill(w, WaterFill);
            foreach (var w in s.water) painter.Stroke(w, 0.8f, WaterEdge, closed: true);
            foreach (var (pts, width) in s.roads) painter.Stroke(pts, width + 1.4f, RoadEdge, closed: false);
            foreach (var (pts, width) in s.roads) painter.Stroke(pts, width, Road, closed: false);
            foreach (var b in s.buildings) { painter.Fill(b, Building); painter.Stroke(b, 0.5f, BuildingEdge, closed: true); }
            foreach (var b in s.places) { painter.Fill(b, Place); painter.Stroke(b, 0.7f, PlaceEdge, closed: true); }
            foreach (var (pts, metro) in s.rails) painter.Stroke(pts, metro ? 2.6f : 2.2f, metro ? Metro : Rail, closed: false);
            if (s.station != null) { painter.Fill(s.station, StationFill); painter.Stroke(s.station, 0.8f, Road, closed: true); }

            // Box-filter down to the output size.
            var outPx = new Color32[resolution * resolution];
            for (int y = 0; y < resolution; y++)
                for (int x = 0; x < resolution; x++)
                {
                    int r = 0, g = 0, b = 0;
                    for (int j = 0; j < ss; j++)
                        for (int i = 0; i < ss; i++)
                        {
                            var c = px[(y * ss + j) * n + x * ss + i];
                            r += c.r; g += c.g; b += c.b;
                        }
                    int k = ss * ss;
                    outPx[y * resolution + x] = new Color32((byte)(r / k), (byte)(g / k), (byte)(b / k), 255);
                }
            var tex = new Texture2D(resolution, resolution, TextureFormat.RGB24, false);
            tex.SetPixels32(outPx);
            tex.Apply();
            return tex;
        }

        static Vector2 Centroid(List<Vector2> pts)
        {
            var c = Vector2.zero;
            foreach (var p in pts) c += p;
            return c / Mathf.Max(1, pts.Count);
        }

        /// <summary>World-space polygon fill and thick strokes into a square pixel buffer (row 0 = min z).</summary>
        sealed class Raster
        {
            readonly Color32[] px;
            readonly int n;
            readonly Vector2 min;
            readonly float scale; // pixels per metre
            readonly List<float> xs = new List<float>();

            public Raster(Color32[] buffer, int size, Vector2 worldMin, Vector2 worldMax)
            {
                px = buffer; n = size; min = worldMin;
                scale = size / Mathf.Max(1f, Mathf.Max(worldMax.x - worldMin.x, worldMax.y - worldMin.y));
            }

            Vector2 P(Vector2 w) => (w - min) * scale;

            public void Clear(Color32 c) { for (int i = 0; i < px.Length; i++) px[i] = c; }

            public void Fill(List<Vector2> world, Color32 c)
            {
                if (world == null || world.Count < 3) return;
                var pts = new Vector2[world.Count];
                float y0 = float.MaxValue, y1 = float.MinValue;
                for (int i = 0; i < pts.Length; i++) { pts[i] = P(world[i]); y0 = Mathf.Min(y0, pts[i].y); y1 = Mathf.Max(y1, pts[i].y); }
                int ya = Mathf.Max(0, Mathf.FloorToInt(y0)), yb = Mathf.Min(n - 1, Mathf.CeilToInt(y1));
                for (int y = ya; y <= yb; y++)
                {
                    float sy = y + 0.5f;
                    xs.Clear();
                    for (int i = 0, j = pts.Length - 1; i < pts.Length; j = i++)
                    {
                        Vector2 a = pts[i], b = pts[j];
                        if ((a.y > sy) == (b.y > sy)) continue;
                        xs.Add(a.x + (sy - a.y) / (b.y - a.y) * (b.x - a.x));
                    }
                    xs.Sort();
                    for (int k = 0; k + 1 < xs.Count; k += 2)
                    {
                        int xa = Mathf.Max(0, Mathf.CeilToInt(xs[k] - 0.5f)), xb = Mathf.Min(n - 1, Mathf.FloorToInt(xs[k + 1] - 0.5f));
                        int row = y * n;
                        for (int x = xa; x <= xb; x++) px[row + x] = c;
                    }
                }
            }

            /// <summary>Polyline <paramref name="widthMetres"/> wide with round joins and caps.</summary>
            public void Stroke(List<Vector2> world, float widthMetres, Color32 c, bool closed)
            {
                if (world == null || world.Count < 2) return;
                float r = Mathf.Max(0.6f, widthMetres * scale * 0.5f);
                int count = closed ? world.Count : world.Count - 1;
                for (int i = 0; i < count; i++)
                    Segment(P(world[i]), P(world[(i + 1) % world.Count]), r, c);
            }

            void Segment(Vector2 a, Vector2 b, float r, Color32 c)
            {
                int x0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.x, b.x) - r)), x1 = Mathf.Min(n - 1, Mathf.CeilToInt(Mathf.Max(a.x, b.x) + r));
                int y0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.y, b.y) - r)), y1 = Mathf.Min(n - 1, Mathf.CeilToInt(Mathf.Max(a.y, b.y) + r));
                Vector2 ab = b - a;
                float len2 = Mathf.Max(1e-6f, ab.sqrMagnitude), r2 = r * r;
                for (int y = y0; y <= y1; y++)
                {
                    int row = y * n;
                    for (int x = x0; x <= x1; x++)
                    {
                        var p = new Vector2(x + 0.5f, y + 0.5f);
                        float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / len2);
                        if ((a + ab * t - p).sqrMagnitude <= r2) px[row + x] = c;
                    }
                }
            }
        }
    }
}
