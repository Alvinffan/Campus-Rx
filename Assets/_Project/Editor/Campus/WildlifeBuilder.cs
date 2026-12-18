using System.Collections.Generic;
using System.Linq;
using CampusRx.Core;
using CampusRx.Wildlife;
using UnityEditor;
using UnityEngine;

namespace CampusRx.Editor.Campus
{
    /// <summary>Campus animals for the OSM campus: black swans on 镜湖 with shore-walk routes, and cat spawn spots.</summary>
    internal static class WildlifeBuilder
    {
        const string ConfigPath = GreyboxKit.Root + "/Data/Wildlife/WildlifeConfig.asset";
        static readonly HashSet<string> WalkRoads = new HashSet<string> { "footway", "path", "pedestrian", "residential", "unclassified", "service", "living_street" };

        static Material KoiMaterial(string name, string hex)
        {
            ColorUtility.TryParseHtmlString(hex, out var c);
            var m = GreyboxKit.LoadOrCreateMaterial(name, c);
            m.SetFloat("_Cull", 0f); // simple procedural mesh: draw both sides
            m.SetFloat("_Smoothness", 0.55f);
            EditorUtility.SetDirty(m);
            return m;
        }

        public static void Build(GameSession session, List<(string name, List<Vector2> pts)> water, List<(string type, float width, List<Vector2> pts)> roads,
            List<List<Vector2>> footprints, List<Vector2> boundary, float waterHeight, string swanLake)
        {
            var config = GreyboxKit.LoadOrCreate<WildlifeConfig>(ConfigPath);
            if (config.swanBody == null) config.swanBody = GreyboxKit.LoadOrCreateMaterial("M_Swan_Black", new Color(0.06f, 0.06f, 0.07f));
            if (config.swanBeak == null) config.swanBeak = GreyboxKit.LoadOrCreateMaterial("M_Swan_Beak", new Color(0.80f, 0.12f, 0.12f));
            if (config.cygnetBody == null) config.cygnetBody = GreyboxKit.LoadOrCreateMaterial("M_Swan_Cygnet", new Color(0.86f, 0.86f, 0.84f));
            if (config.catCoats == null || config.catCoats.Length == 0)
                config.catCoats = new[]
                {
                    GreyboxKit.LoadOrCreateMaterial("M_Cat_Orange", new Color(0.92f, 0.58f, 0.25f)),
                    GreyboxKit.LoadOrCreateMaterial("M_Cat_Black", new Color(0.08f, 0.08f, 0.09f)),
                    GreyboxKit.LoadOrCreateMaterial("M_Cat_White", new Color(0.94f, 0.93f, 0.90f)),
                    GreyboxKit.LoadOrCreateMaterial("M_Cat_Grey", new Color(0.50f, 0.50f, 0.52f)),
                    GreyboxKit.LoadOrCreateMaterial("M_Cat_Tabby", new Color(0.55f, 0.45f, 0.33f)),
                };
            if (config.koiMaterials == null || config.koiMaterials.Length == 0)
            {
                config.koiMaterials = new[]
                {
                    KoiMaterial("M_Koi_Orange", "#E8752A"), KoiMaterial("M_Koi_White", "#EDEBE6"), KoiMaterial("M_Koi_Gold", "#E9B74A"),
                    KoiMaterial("M_Koi_Red", "#C9452F"), KoiMaterial("M_Koi_Black", "#2E2E30"), KoiMaterial("M_Koi_Orange2", "#F08C3C"),
                };
                EditorUtility.SetDirty(config);
            }
            if (config.catDetail == null) config.catDetail = GreyboxKit.LoadOrCreateMaterial("M_Cat_Nose", new Color(0.90f, 0.55f, 0.60f));
            EditorUtility.SetDirty(config);

            var root = new GameObject("Wildlife").transform;

            // Koi in every water body, numbers by area.
            int school = 0;
            foreach (var w in water)
            {
                float area = Mathf.Abs(PolygonUtil.SignedArea(w.pts));
                int n = Mathf.Clamp(Mathf.RoundToInt(area / 100f * config.koiPerHundredSquareMetres), config.koiMinPerWater, config.koiMaxPerWater);
                if (area < 30f) continue;
                var go = new GameObject($"Koi_{(string.IsNullOrEmpty(w.name) ? school.ToString() : w.name)}");
                go.AddComponent<KoiSchool>().Configure(session, config, w.pts.ToArray(), waterHeight, n, 7919 * (school + 1));
                school++;
            }
            Debug.Log($"[Campus Rx] Koi schools: {school}.");

            var lake = water.FirstOrDefault(w => w.name == swanLake);
            if (lake.pts != null)
            {
                var flock = new GameObject($"Swans_{swanLake}").AddComponent<SwanFlock>();
                flock.transform.SetParent(root);
                var routes = ShoreRoutes(lake.pts, roads, 3);
                flock.Configure(session, config, lake.pts.ToArray(), waterHeight + 0.01f, routes.ToArray());
                Debug.Log($"[Campus Rx] Swans on {swanLake}: {routes.Count} shore routes.");
            }
            else Debug.LogWarning($"[Campus Rx] Lake '{swanLake}' not found; no swans.");

            var spots = CatSpots(roads, water, footprints, boundary);
            var spawner = new GameObject("Cats").AddComponent<CatSpawner>();
            spawner.transform.SetParent(root);
            spawner.Configure(session, config, spots.ToArray());
            Debug.Log($"[Campus Rx] Cats: {spots.Count} candidate spots, {config.catCount} cats.");
        }

        static List<SwanRoute> ShoreRoutes(List<Vector2> lake, List<(string type, float width, List<Vector2> pts)> roads, int max)
        {
            var candidates = new List<(int vi, Vector2 roadPt, int road, int seg, float dist)>();
            for (int i = 0; i < lake.Count; i++)
            {
                var v = lake[i];
                float best = float.MaxValue; int bestRoad = -1, bestSeg = -1; Vector2 bestPt = default;
                for (int r = 0; r < roads.Count; r++)
                {
                    if (!WalkRoads.Contains(roads[r].type)) continue;
                    var pts = roads[r].pts;
                    for (int s = 1; s < pts.Count; s++)
                    {
                        var c = Closest(v, pts[s - 1], pts[s]);
                        float d = Vector2.Distance(v, c);
                        if (d < best && !PolygonUtil.Contains(lake, c)) { best = d; bestRoad = r; bestSeg = s; bestPt = c; }
                    }
                }
                if (bestRoad >= 0 && best < 8f && best > 0.5f)
                    candidates.Add((i, bestPt, bestRoad, bestSeg, best));
            }
            // Greedy: closest-to-path first, at least 25 m apart.
            var chosen = new List<(int vi, Vector2 roadPt, int road, int seg, float dist)>();
            foreach (var c in candidates.OrderBy(c => c.dist))
            {
                if (chosen.Count >= max) break;
                if (chosen.All(o => Vector2.Distance(lake[o.vi], lake[c.vi]) > 25f)) chosen.Add(c);
            }

            var routes = new List<SwanRoute>();
            foreach (var c in chosen)
            {
                var v = lake[c.vi];
                Vector2 outward = (c.roadPt - v).normalized;
                Vector2 inWater = v - outward * 2.5f;
                if (!PolygonUtil.Contains(lake, inWater)) continue;
                var pts = new List<Vector3> { V(inWater, 0.04f), V(v + outward * 0.8f, 0.02f), V(c.roadPt, 0.02f) };
                // Walk ~15 m along the path from there.
                var road = roads[c.road].pts;
                float left = 15f;
                Vector2 cur = c.roadPt;
                for (int s = c.seg; s < road.Count && left > 0f; s++)
                {
                    float d = Vector2.Distance(cur, road[s]);
                    if (d >= left) { pts.Add(V(cur + (road[s] - cur).normalized * left, 0.02f)); left = 0f; break; }
                    pts.Add(V(road[s], 0.02f));
                    left -= d;
                    cur = road[s];
                }
                routes.Add(new SwanRoute { points = pts.ToArray() });
            }
            return routes;
        }

        static List<Vector3> CatSpots(List<(string type, float width, List<Vector2> pts)> roads, List<(string name, List<Vector2> pts)> water,
            List<List<Vector2>> footprints, List<Vector2> boundary)
        {
            var spots = new List<Vector3>();
            var rng = new System.Random(7);
            foreach (var r in roads.Where(r => WalkRoads.Contains(r.type)))
                for (int s = 1; s < r.pts.Count; s++)
                {
                    Vector2 a = r.pts[s - 1], b = r.pts[s];
                    float len = Vector2.Distance(a, b);
                    if (len < 0.1f) continue;
                    Vector2 dir = (b - a) / len, n = new Vector2(-dir.y, dir.x);
                    for (float t = 10f; t < len; t += 30f)
                    {
                        var p = a + dir * t + n * (rng.NextDouble() < 0.5 ? -1f : 1f) * (r.width * 0.5f + 1.2f);
                        if (!PolygonUtil.Contains(boundary, p)) continue;
                        if (water.Any(w => PolygonUtil.Contains(w.pts, p) || PolygonUtil.DistanceToOutline(w.pts, p) < 2f)) continue;
                        if (footprints.Any(f => PolygonUtil.Contains(f, p))) continue;
                        spots.Add(V(p, 0f));
                    }
                }
            return spots.OrderBy(_ => rng.Next()).Take(120).ToList();
        }

        static Vector2 Closest(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float t = ab.sqrMagnitude < 1e-6f ? 0f : Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            return a + ab * t;
        }

        static Vector3 V(Vector2 p, float y) => new Vector3(p.x, y, p.y);
    }
}
