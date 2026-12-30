using System.Collections.Generic;
using System.Linq;
using CampusRx.Core;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace CampusRx.Editor.Campus
{
    /// <summary>
    /// The real city around the campus from OSM (CampusOsm.json outerRoads / rails / stations, scaled like the campus):
    /// streets outside the wall with lane markings, the elevated metro line 1 and high-speed rail viaducts on piers, the
    /// elevated metro station by the south gate (「南方药科大学站」) and a metro train that comes and goes. No colliders:
    /// it is scenery seen over the wall, from upper floors and from the drone. Returns the strips the far tree belts
    /// and towers must keep clear of.
    /// </summary>
    internal static class OuterCityBuilder
    {
        // Carriageway widths in game metres (the campus is compressed, so these are narrower than real).
        static readonly Dictionary<string, float> Widths = new Dictionary<string, float>
        {
            { "motorway", 16f }, { "trunk", 14f }, { "primary", 14f }, { "secondary", 10f }, { "tertiary", 8f },
            { "residential", 5.5f }, { "unclassified", 5f }, { "living_street", 4.5f },
        };
        const float MetroHeight = 9f, RailHeight = 14f, MetroWidth = 7.5f, RailWidth = 10f, PierStep = 16f;

        public static List<(Vector2 a, Vector2 b, float half)> Build(Transform env, OsmCampusData data, GameSession session, float scale, List<Mesh> meshes)
        {
            var keepClear = new List<(Vector2 a, Vector2 b, float half)>();
            if (data.outerRoads == null && data.rails == null) return keepClear;
            var root = new GameObject("OuterCity").transform;
            root.SetParent(env, false);

            // --- Streets ---
            var asphalt = AssetDatabase.LoadAssetAtPath<Material>(GreyboxKit.Root + "/Art/Materials/M_Road_Asphalt.mat")
                ?? GreyboxKit.LoadOrCreateMaterial("M_Road_Asphalt", new Color(0.3f, 0.3f, 0.32f));
            var white = GreyboxKit.LoadOrCreateMaterial("M_Outer_LineWhite", new Color(0.9f, 0.9f, 0.88f));
            var yellow = GreyboxKit.LoadOrCreateMaterial("M_Outer_LineYellow", new Color(0.92f, 0.72f, 0.18f));
            var road = new MeshBuilder(); var wl = new MeshBuilder(); var yl = new MeshBuilder();
            int streets = 0;
            foreach (var r in data.outerRoads ?? new OsmRoad[0])
            {
                if (!Widths.TryGetValue(r.type, out float w)) continue;
                var pts = OsmCampusData.Points(r.pts).Select(p => p * scale).ToList();
                int rank = System.Array.IndexOf(new[] { "living_street", "unclassified", "residential", "tertiary", "secondary", "primary", "trunk", "motorway" }, r.type);
                float y = 0.03f + rank * 0.004f;
                bool major = rank >= 3;
                for (int i = 1; i < pts.Count; i++)
                {
                    Vector2 a = pts[i - 1], b = pts[i];
                    Strip(road, a, b, w * 0.5f, y, w * 0.5f);
                    keepClear.Add((a, b, w * 0.5f + 6f));
                    if (!major) continue;
                    Strip(wl, a, b, 0.12f, y + 0.012f, 0f, w * 0.5f - 0.5f);
                    Strip(wl, a, b, 0.12f, y + 0.012f, 0f, -(w * 0.5f - 0.5f));
                    if (rank >= 4) { Strip(yl, a, b, 0.1f, y + 0.012f, 0f, 0.16f); Strip(yl, a, b, 0.1f, y + 0.012f, 0f, -0.16f); }
                    else Dashes(yl, a, b, 0.1f, y + 0.012f);
                    if (rank >= 5) { Dashes(wl, a, b, 0.1f, y + 0.012f, w * 0.25f); Dashes(wl, a, b, 0.1f, y + 0.012f, -w * 0.25f); }
                }
                streets++;
            }
            Add(root, "Streets", road, asphalt, meshes, false);
            Add(root, "Lines_White", wl, white, meshes, false);
            Add(root, "Lines_Yellow", yl, yellow, meshes, false);

            // --- Viaducts ---
            var concrete = GreyboxKit.LoadOrCreateMaterial("M_Viaduct", new Color(0.74f, 0.74f, 0.72f));
            var deck = new MeshBuilder();
            var rails = data.rails ?? new OsmRail[0];
            foreach (var r in rails)
            {
                var pts = OsmCampusData.Points(r.pts).Select(p => p * scale).ToList();
                bool metro = r.kind == "subway";
                float h = metro ? MetroHeight : RailHeight, w = metro ? MetroWidth : RailWidth;
                float carry = 0f;
                for (int i = 1; i < pts.Count; i++)
                {
                    Vector2 a = pts[i - 1], b = pts[i];
                    float len = Vector2.Distance(a, b);
                    if (len < 0.05f) continue;
                    var rot = Quaternion.LookRotation(new Vector3(b.x - a.x, 0f, b.y - a.y));
                    var mid = new Vector3((a.x + b.x) * 0.5f, 0f, (a.y + b.y) * 0.5f);
                    deck.AddOrientedBox(mid + Vector3.up * (h - 0.7f), new Vector3(w, 1.4f, len + 0.6f), rot);           // box girder
                    deck.AddOrientedBox(mid + Vector3.up * (h + 0.45f) + rot * Vector3.right * (w * 0.5f - 0.15f), new Vector3(0.3f, 0.9f, len + 0.6f), rot);
                    deck.AddOrientedBox(mid + Vector3.up * (h + 0.45f) - rot * Vector3.right * (w * 0.5f - 0.15f), new Vector3(0.3f, 0.9f, len + 0.6f), rot);
                    for (float d = PierStep - carry; d < len; d += PierStep)
                    {
                        var p = Vector2.Lerp(a, b, d / len);
                        var at = new Vector3(p.x, 0f, p.y);
                        deck.AddOrientedBox(at + Vector3.up * (h - 1.4f) * 0.5f, new Vector3(1.6f, h - 1.4f, 2.0f), rot);  // pier
                        deck.AddOrientedBox(at + Vector3.up * (h - 1.7f), new Vector3(w * 0.7f, 0.6f, 2.2f), rot);         // pier cap
                        carry = len - d;
                    }
                    carry = (carry + len) % PierStep;
                    keepClear.Add((a, b, w * 0.5f + 8f));
                }
            }
            Add(root, "Viaducts", deck, concrete, meshes, true);

            // --- Metro station by the campus (the nearest one) + the train ---
            var near = (data.stations ?? new OsmStation[0]).Select(st => (st, p: new Vector2(st.x, st.y) * scale))
                .OrderBy(x => x.p.sqrMagnitude).FirstOrDefault();
            if (near.st != null)
            {
                var metroRuns = rails.Where(r => r.kind == "subway").Select(r => OsmCampusData.Points(r.pts).Select(p => p * scale).ToList()).ToList();
                var line = LineThrough(metroRuns, near.p, out float stopAt);
                if (line != null)
                {
                    Sample(line, stopAt, out var stPos, out var stDir);
                    Station(root, new Vector3(stPos.x, 0f, stPos.y), Quaternion.LookRotation(new Vector3(stDir.x, 0f, stDir.y)), keepClear);
                    Train(root, session, line, stopAt);
                    Debug.Log($"[Campus Rx] Metro: line {line.Count} points, train stops {stopAt:0} m along it, station {Vector2.Distance(stPos, near.p):0.0} m from the OSM node.");
                }
            }
            Debug.Log($"[Campus Rx] Outer city: {streets} streets, {rails.Length} viaduct runs, station {(near.st != null ? near.st.name : "none")}.");
            return keepClear;
        }

        /// <summary>Joins the metro runs into chains and returns the one passing nearest the station, cut at it (far end first).</summary>
        static List<Vector2> LineThrough(List<List<Vector2>> runs, Vector2 station, out float stopAt)
        {
            stopAt = 0f;
            var chains = new List<List<Vector2>>();
            var left = runs.Where(r => r.Count > 1).Select(r => new List<Vector2>(r)).ToList();
            while (left.Count > 0)
            {
                var c = left[0]; left.RemoveAt(0);
                bool grew = true;
                while (grew)
                {
                    grew = false;
                    for (int i = 0; i < left.Count; i++)
                    {
                        var q = left[i];
                        const float J = 1.5f;
                        if ((q[0] - c[c.Count - 1]).magnitude < J) c.AddRange(q.Skip(1));
                        else if ((q[q.Count - 1] - c[0]).magnitude < J) c.InsertRange(0, q.Take(q.Count - 1));
                        else if ((q[q.Count - 1] - c[c.Count - 1]).magnitude < J) { q.Reverse(); c.AddRange(q.Skip(1)); }
                        else if ((q[0] - c[0]).magnitude < J) { q.Reverse(); c.InsertRange(0, q.Take(q.Count - 1)); }
                        else continue;
                        left.RemoveAt(i); grew = true; break;
                    }
                }
                chains.Add(c);
            }
            List<Vector2> best = null; float bestD = 40f, bestAt = 0f;
            foreach (var c in chains)
            {
                float acc = 0f;
                for (int i = 1; i < c.Count; i++)
                {
                    float d = PolygonUtil.DistanceToSegment(station, c[i - 1], c[i]);
                    float seg = Vector2.Distance(c[i - 1], c[i]);
                    if (d < bestD)
                    {
                        float t = Mathf.Clamp01(Vector2.Dot(station - c[i - 1], c[i] - c[i - 1]) / Mathf.Max(1e-4f, seg * seg));
                        bestD = d; best = c; bestAt = acc + t * seg;
                    }
                    acc += seg;
                }
            }
            if (best == null) return null;
            float total = 0f;
            for (int i = 1; i < best.Count; i++) total += Vector2.Distance(best[i - 1], best[i]);
            // Run in from the longer side.
            if (bestAt < total - bestAt) { best = new List<Vector2>(best); best.Reverse(); bestAt = total - bestAt; }
            stopAt = bestAt;
            return best;
        }

        static void Sample(List<Vector2> line, float d, out Vector2 pos, out Vector2 dir)
        {
            for (int i = 1; i < line.Count; i++)
            {
                float seg = Vector2.Distance(line[i - 1], line[i]);
                if (d <= seg || i == line.Count - 1)
                {
                    pos = Vector2.Lerp(line[i - 1], line[i], Mathf.Clamp01(d / Mathf.Max(1e-4f, seg)));
                    dir = (line[i] - line[i - 1]).normalized;
                    return;
                }
                d -= seg;
            }
            pos = line[0]; dir = Vector2.up;
        }

        static void Station(Transform root, Vector3 pos, Quaternion rot, List<(Vector2 a, Vector2 b, float half)> keepClear)
        {
            var st = new GameObject("MetroStation").transform;
            st.SetParent(root, false);
            st.SetPositionAndRotation(pos, rot);
            var wall = GreyboxKit.LoadOrCreateMaterial("M_Station_Wall", new Color(0.86f, 0.87f, 0.88f));
            var roof = GreyboxKit.LoadOrCreateMaterial("M_Station_Roof", new Color(0.55f, 0.58f, 0.62f));
            var band = GreyboxKit.LoadOrCreateMaterial("M_Station_Line1", new Color(0.0f, 0.62f, 0.86f));
            var glass = GreyboxKit.LoadOrCreateMaterial("M_Station_Glass", new Color(0.35f, 0.45f, 0.52f));
            const float L = 56f, W = 18f;
            GreyboxKit.LocalBlock(st, "Concourse", new Vector3(0f, 6.2f, 0f), new Vector3(W, 2.4f, L), wall, collider: false);
            GreyboxKit.LocalBlock(st, "Platform", new Vector3(0f, MetroHeight + 0.2f, 0f), new Vector3(W, 0.4f, L), wall, collider: false);
            GreyboxKit.LocalBlock(st, "GlassL", new Vector3(-W * 0.5f + 0.1f, MetroHeight + 2.4f, 0f), new Vector3(0.2f, 4f, L), glass, collider: false);
            GreyboxKit.LocalBlock(st, "GlassR", new Vector3(W * 0.5f - 0.1f, MetroHeight + 2.4f, 0f), new Vector3(0.2f, 4f, L), glass, collider: false);
            GreyboxKit.LocalBlock(st, "Roof", new Vector3(0f, MetroHeight + 4.7f, 0f), new Vector3(W + 3f, 0.6f, L + 4f), roof, collider: false);
            GreyboxKit.LocalBlock(st, "BandL", new Vector3(-W * 0.5f - 0.05f, 6.6f, 0f), new Vector3(0.15f, 0.9f, L), band, collider: false);
            GreyboxKit.LocalBlock(st, "BandR", new Vector3(W * 0.5f + 0.05f, 6.6f, 0f), new Vector3(0.15f, 0.9f, L), band, collider: false);
            for (float z = -L * 0.5f + 4f; z <= L * 0.5f - 4f; z += 12f)
                foreach (float x in new[] { -W * 0.5f + 1.5f, W * 0.5f - 1.5f })
                    GreyboxKit.LocalBlock(st, "Column", new Vector3(x, 2.5f, z), new Vector3(1.3f, 5f, 1.3f), wall, collider: false);
            // Stair / lift pavilions down to the street at both ends.
            foreach (float s in new[] { -1f, 1f })
            {
                GreyboxKit.LocalBlock(st, "Entrance", new Vector3(s * (W * 0.5f + 3.5f), 2.2f, s * (L * 0.5f - 6f)), new Vector3(6f, 4.4f, 8f), glass, collider: false);
                GreyboxKit.LocalBlock(st, "EntranceRoof", new Vector3(s * (W * 0.5f + 3.5f), 4.6f, s * (L * 0.5f - 6f)), new Vector3(6.6f, 0.4f, 8.6f), roof, collider: false);
                GreyboxKit.LocalBlock(st, "Link", new Vector3(s * (W * 0.5f + 1.2f), 6.2f, s * (L * 0.5f - 6f)), new Vector3(2.6f, 2.2f, 3f), wall, collider: false);
            }
            // Station name on both long sides (in-game name, never the real one).
            CanteenExterior.Sign(st, "Name_L", "outer.metro.station", new Vector3(-W * 0.5f - 0.15f, 6.6f, 0f), 90f, 0.65f, Color.white, sans: true);
            CanteenExterior.Sign(st, "Name_R", "outer.metro.station", new Vector3(W * 0.5f + 0.15f, 6.6f, 0f), -90f, 0.65f, Color.white, sans: true);
            var f = rot * Vector3.forward;
            var a = new Vector2(pos.x - f.x * L * 0.5f, pos.z - f.z * L * 0.5f);
            var b = new Vector2(pos.x + f.x * L * 0.5f, pos.z + f.z * L * 0.5f);
            keepClear.Add((a, b, W * 0.5f + 12f));
        }

        static void Train(Transform root, GameSession session, List<Vector2> line, float stopAt)
        {
            var body = GreyboxKit.LoadOrCreateMaterial("M_Metro_Body", new Color(0.92f, 0.93f, 0.94f));
            var stripe = GreyboxKit.LoadOrCreateMaterial("M_Station_Line1", new Color(0.0f, 0.62f, 0.86f));
            var window = GreyboxKit.LoadOrCreateMaterial("M_Metro_Window", new Color(0.12f, 0.16f, 0.2f));
            var go = new GameObject("MetroTrain");
            go.transform.SetParent(root, false);
            const float CarLen = 12f;
            var cars = new Transform[4];
            for (int i = 0; i < cars.Length; i++)
            {
                var car = new GameObject("Car_" + i).transform;
                car.SetParent(go.transform, false);
                GreyboxKit.LocalBlock(car, "Body", new Vector3(0f, 1.9f, 0f), new Vector3(2.9f, 3.2f, CarLen - 0.5f), body, collider: false);
                GreyboxKit.LocalBlock(car, "Windows", new Vector3(0f, 2.5f, 0f), new Vector3(2.94f, 0.9f, CarLen - 2f), window, collider: false);
                GreyboxKit.LocalBlock(car, "Stripe", new Vector3(0f, 1.55f, 0f), new Vector3(2.96f, 0.35f, CarLen - 0.6f), stripe, collider: false);
                cars[i] = car;
            }
            var path = line.Select(p => new Vector3(p.x, MetroHeight, p.y)).ToArray();
            var train = go.AddComponent<MetroTrain>();
            train.Configure(session, path, stopAt, cars, CarLen);
            EditorUtility.SetDirty(train);
        }

        /// <summary>A flat quad strip a→b (half-width <paramref name="half"/>, ends extended by <paramref name="extend"/>), offset sideways.</summary>
        static void Strip(MeshBuilder mb, Vector2 a, Vector2 b, float half, float y, float extend, float offset = 0f)
        {
            var d = (b - a);
            float len = d.magnitude;
            if (len < 0.01f) return;
            d /= len;
            var n = new Vector2(-d.y, d.x);
            a -= d * extend; b += d * extend;
            a += n * offset; b += n * offset;
            Vector3 V(Vector2 p) => new Vector3(p.x, y, p.y);
            mb.AddQuad(V(a - n * half), V(b - n * half), V(b + n * half), V(a + n * half), Vector3.up);
        }

        static void Dashes(MeshBuilder mb, Vector2 a, Vector2 b, float half, float y, float offset = 0f)
        {
            float len = Vector2.Distance(a, b);
            for (float t = 1f; t + 2f < len; t += 5f)
                Strip(mb, Vector2.Lerp(a, b, t / len), Vector2.Lerp(a, b, (t + 2f) / len), half, y, 0f, offset);
        }

        static void Add(Transform root, string name, MeshBuilder mb, Material mat, List<Mesh> meshes, bool shadows)
        {
            var mesh = mb.ToMesh("Outer_" + name);
            if (mesh.vertexCount == 0) return;
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            go.isStatic = true;
            meshes.Add(mesh);
        }
    }
}
