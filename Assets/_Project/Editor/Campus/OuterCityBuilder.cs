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

        public static List<(Vector2 a, Vector2 b, float half)> Build(Transform env, OsmCampusData data, GameSession session, float scale,
            float footprintScale, List<List<Vector2>> water, List<Mesh> meshes, MapPainter.Sketch map = null, List<Vector2> boundary = null)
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
            var road = new MeshBuilder(); var wl = new MeshBuilder(); var yl = new MeshBuilder(); var bridge = new MeshBuilder();
            int streets = 0, bridges = 0;
            var lanes = new List<List<Vector2>>();
            foreach (var r in data.outerRoads ?? new OsmRoad[0])
            {
                if (!Widths.TryGetValue(r.type, out float w)) continue;
                if (r.oneway) w *= 0.55f; // one carriageway of a dual road (the other is its own way)
                var pts = OsmCampusData.Points(r.pts).Select(p => p * scale).ToList();
                if (boundary != null) pts = KeepOutside(pts, boundary, w * 0.5f + 1.5f);
                int rank = System.Array.IndexOf(new[] { "living_street", "unclassified", "residential", "tertiary", "secondary", "primary", "trunk", "motorway" }, r.type);
                float y = 0.03f + rank * 0.004f;
                bool major = rank >= 3;
                for (int i = 1; i < pts.Count; i++)
                {
                    Vector2 a = pts[i - 1], b = pts[i];
                    Strip(road, a, b, w * 0.5f, y, w * 0.5f);
                    keepClear.Add((a, b, w * 0.5f + 6f));
                    bridges += Bridge(bridge, a, b, w, water);
                    if (!major) continue;
                    Strip(wl, a, b, 0.12f, y + 0.012f, 0f, w * 0.5f - 0.5f);
                    Strip(wl, a, b, 0.12f, y + 0.012f, 0f, -(w * 0.5f - 0.5f));
                    if (r.oneway) { Dashes(wl, a, b, 0.1f, y + 0.012f); continue; }
                    if (rank >= 4) { Strip(yl, a, b, 0.1f, y + 0.012f, 0f, 0.16f); Strip(yl, a, b, 0.1f, y + 0.012f, 0f, -0.16f); }
                    else Dashes(yl, a, b, 0.1f, y + 0.012f);
                    if (rank >= 5) { Dashes(wl, a, b, 0.1f, y + 0.012f, w * 0.25f); Dashes(wl, a, b, 0.1f, y + 0.012f, -w * 0.25f); }
                }
                map?.outerRoads.Add((pts, w, rank >= 4));
                if (major)
                {
                    float total = 0f;
                    for (int i = 1; i < pts.Count; i++) total += Vector2.Distance(pts[i - 1], pts[i]);
                    if (total > 90f && r.oneway) lanes.Add(Offset(pts, -w * 0.2f)); // drawn in its direction of travel
                    else if (total > 90f) { lanes.Add(Offset(pts, -w * 0.25f)); var back = new List<Vector2>(pts); back.Reverse(); lanes.Add(Offset(back, -w * 0.25f)); }
                }
                streets++;
            }
            Add(root, "Streets", road, asphalt, meshes, false);
            Add(root, "StreetBridges", bridge, GreyboxKit.LoadOrCreateMaterial("M_Viaduct", new Color(0.74f, 0.74f, 0.72f)), meshes, true);
            Traffic(root, lanes, meshes);
            int blocks = Buildings(root, data, scale, footprintScale, keepClear, meshes, map);
            Add(root, "Lines_White", wl, white, meshes, false);
            Add(root, "Lines_Yellow", yl, yellow, meshes, false);

            // --- Viaducts ---
            var concrete = GreyboxKit.LoadOrCreateMaterial("M_Viaduct", new Color(0.74f, 0.74f, 0.72f));
            var deck = new MeshBuilder();
            var ballast = new MeshBuilder(); var steel = new MeshBuilder();
            var rails = data.rails ?? new OsmRail[0];
            // Named metro runs (line 1, the turn-back line) are the viaduct; unnamed metro runs away from them are the
            // depot yard tracks next to the station, laid on the ground.
            var named = rails.Where(r => r.kind == "subway" && !string.IsNullOrEmpty(r.name)).Select(r => OsmCampusData.Points(r.pts).Select(p => p * scale).ToList()).ToList();
            bool NearNamed(List<Vector2> pts) => pts.All(p => named.Any(n => Enumerable.Range(1, n.Count - 1).Any(i => PolygonUtil.DistanceToSegment(p, n[i - 1], n[i]) < 6f)));
            int yardRuns = 0;
            foreach (var r in rails)
            {
                var pts = OsmCampusData.Points(r.pts).Select(p => p * scale).ToList();
                bool metro = r.kind == "subway";
                if (metro && string.IsNullOrEmpty(r.name) && !NearNamed(pts))
                {
                    for (int i = 1; i < pts.Count; i++)
                    {
                        Strip(ballast, pts[i - 1], pts[i], 1.6f, 0.05f, 0.8f);
                        Strip(steel, pts[i - 1], pts[i], 0.05f, 0.12f, 0.8f, 0.72f);
                        Strip(steel, pts[i - 1], pts[i], 0.05f, 0.12f, 0.8f, -0.72f);
                        keepClear.Add((pts[i - 1], pts[i], 4f));
                    }
                    map?.rails.Add((pts, false));
                    yardRuns++;
                    continue;
                }
                map?.rails.Add((pts, metro));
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
            Add(root, "YardBallast", ballast, GreyboxKit.LoadOrCreateMaterial("M_Rail_Ballast", new Color(0.46f, 0.43f, 0.40f)), meshes, false);
            Add(root, "YardRails", steel, GreyboxKit.LoadOrCreateMaterial("M_Rail_Steel", new Color(0.55f, 0.55f, 0.57f)), meshes, false);

            // --- Metro station by the campus (the nearest one) + the train ---
            var near = (data.stations ?? new OsmStation[0]).Select(st => (st, p: new Vector2(st.x, st.y) * scale))
                .OrderBy(x => x.p.sqrMagnitude).FirstOrDefault();
            if (near.st != null)
            {
                var line = LineThrough(named, near.p, out float stopAt);
                if (line != null)
                {
                    Sample(line, stopAt, out var stPos, out var stDir);
                    Station(root, new Vector3(stPos.x, 0f, stPos.y), Quaternion.LookRotation(new Vector3(stDir.x, 0f, stDir.y)), keepClear);
                    if (map != null)
                    {
                        Vector2 f = stDir * 28f, sd = new Vector2(-stDir.y, stDir.x) * 9f;
                        map.station = new List<Vector2> { stPos - f - sd, stPos + f - sd, stPos + f + sd, stPos - f + sd };
                    }
                    Train(root, session, line, stopAt);
                    Debug.Log($"[Campus Rx] Metro: line {line.Count} points, train stops {stopAt:0} m along it, station {Vector2.Distance(stPos, near.p):0.0} m from the OSM node.");
                }
            }
            Debug.Log($"[Campus Rx] Outer city: {streets} streets ({bridges} bridge pieces), {blocks} buildings, {rails.Length - yardRuns} viaduct runs, {yardRuns} yard tracks, station {(near.st != null ? near.st.name : "none")}.");
            return keepClear;
        }

        /// <summary>Resampled every 6 m and pushed out so no point is inside the campus or closer than <paramref name="need"/> to its edge.</summary>
        static List<Vector2> KeepOutside(List<Vector2> line, List<Vector2> boundary, float need)
        {
            var pts = new List<Vector2> { line[0] };
            for (int i = 1; i < line.Count; i++)
            {
                int n = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(line[i - 1], line[i]) / 6f));
                for (int k = 1; k <= n; k++) pts.Add(Vector2.Lerp(line[i - 1], line[i], k / (float)n));
            }
            bool moved = false;
            for (int i = 0; i < pts.Count; i++)
            {
                var p = pts[i];
                Vector2 best = p; float bd = float.MaxValue;
                for (int e = 0; e < boundary.Count; e++)
                {
                    Vector2 a = boundary[e], b = boundary[(e + 1) % boundary.Count], ab = b - a;
                    var q = a + ab * Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude));
                    float d = (p - q).sqrMagnitude;
                    if (d < bd) { bd = d; best = q; }
                }
                bool inside = PolygonUtil.Contains(boundary, p);
                if (!inside && bd >= need * need) continue;
                var outward = (p - best).sqrMagnitude > 1e-6f ? (p - best).normalized : Vector2.zero;
                if (inside) outward = -outward;
                if (outward == Vector2.zero) continue;
                pts[i] = best + outward * need;
                moved = true;
            }
            return moved ? pts : line;
        }

        /// <summary>The polyline shifted sideways (negative = to the right, i.e. driving on the right).</summary>
        static List<Vector2> Offset(List<Vector2> pts, float by)
        {
            var o = new List<Vector2>(pts.Count);
            for (int i = 0; i < pts.Count; i++)
            {
                var d = (pts[Mathf.Min(i + 1, pts.Count - 1)] - pts[Mathf.Max(i - 1, 0)]).normalized;
                o.Add(pts[i] + new Vector2(-d.y, d.x) * by);
            }
            return o;
        }

        /// <summary>Cars on the major streets: one per ~110 m of lane, at most 48, random colours.</summary>
        static void Traffic(Transform root, List<List<Vector2>> lanes, List<Mesh> meshes)
        {
            if (lanes.Count == 0) return;
            carMeshes = new Dictionary<bool, Mesh>(); // fresh per build (domain reload is off)
            var go = new GameObject("Traffic");
            go.transform.SetParent(root, false);
            var colours = new[] { new Color(0.92f, 0.92f, 0.93f), new Color(0.15f, 0.15f, 0.17f), new Color(0.6f, 0.62f, 0.65f), new Color(0.7f, 0.12f, 0.12f), new Color(0.18f, 0.3f, 0.55f), new Color(0.85f, 0.8f, 0.7f) };
            var bodyMats = colours.Select((c, i) => GreyboxKit.LoadOrCreateMaterial("M_Car_" + i, c)).ToArray();
            var glass = GreyboxKit.LoadOrCreateMaterial("M_Metro_Window", new Color(0.12f, 0.16f, 0.2f));
            var tyre = GreyboxKit.LoadOrCreateMaterial("M_Car_Tyre", new Color(0.08f, 0.08f, 0.08f));
            var head = GreyboxKit.LoadOrCreateMaterial("M_Car_Headlight", new Color(0.95f, 0.95f, 0.88f));
            var tail = GreyboxKit.LoadOrCreateMaterial("M_Car_Taillight", new Color(0.75f, 0.08f, 0.08f));
            var laneData = new List<OuterTraffic.Lane>();
            var cars = new List<Transform>(); var carLane = new List<int>();
            var rng = new System.Random(77);
            for (int li = 0; li < lanes.Count; li++)
            {
                var l = lanes[li];
                float len = 0f;
                for (int i = 1; i < l.Count; i++) len += Vector2.Distance(l[i - 1], l[i]);
                laneData.Add(new OuterTraffic.Lane { points = l.Select(p => new Vector3(p.x, 0.04f, p.y)).ToArray() });
                int n = Mathf.Max(1, Mathf.RoundToInt(len / 110f));
                for (int k = 0; k < n && cars.Count < 48; k++)
                {
                    var car = new GameObject("Car_" + cars.Count).transform;
                    car.SetParent(go.transform, false);
                    var mat = bodyMats[rng.Next(bodyMats.Length)];
                    bool van = rng.NextDouble() < 0.15;
                    CarModel(car, van, mat, glass, tyre, head, tail);
                    MergeCar(car, van, new[] { mat, glass, tyre, head, tail }, carMeshes, meshes);
                    cars.Add(car); carLane.Add(li);
                }
            }
            var traffic = go.AddComponent<OuterTraffic>();
            traffic.Configure(null, laneData.ToArray(), cars.ToArray(), carLane.ToArray());
            traffic.DebugPlace(); // parked along the lanes in the saved scene, not piled at the origin
            EditorUtility.SetDirty(traffic);
            Debug.Log($"[Campus Rx] Outer traffic: {cars.Count} cars on {lanes.Count} lanes.");
        }

        static Dictionary<bool, Mesh> carMeshes;

        /// <summary>
        /// Draw calls: a car's ~11 blocks become one renderer with one sub-mesh per material slot
        /// (body, glass, tyre, head, tail). The mesh is shared by every saloon / every van; only the body material differs.
        /// </summary>
        static void MergeCar(Transform car, bool van, Material[] slots, Dictionary<bool, Mesh> cache, List<Mesh> meshes)
        {
            var parts = car.GetComponentsInChildren<MeshRenderer>();
            if (!cache.TryGetValue(van, out var mesh))
            {
                var perSlot = new List<CombineInstance>[slots.Length];
                for (int i = 0; i < slots.Length; i++) perSlot[i] = new List<CombineInstance>();
                var toLocal = car.worldToLocalMatrix;
                foreach (var mr in parts)
                {
                    int slot = System.Array.IndexOf(slots, mr.sharedMaterial);
                    if (slot < 0) slot = 0;
                    perSlot[slot].Add(new CombineInstance { mesh = mr.GetComponent<MeshFilter>().sharedMesh, transform = toLocal * mr.localToWorldMatrix });
                }
                var subs = new CombineInstance[slots.Length];
                for (int i = 0; i < slots.Length; i++)
                {
                    var m = new Mesh();
                    m.CombineMeshes(perSlot[i].ToArray(), true, true, false);
                    subs[i] = new CombineInstance { mesh = m, transform = Matrix4x4.identity };
                }
                mesh = new Mesh { name = van ? "OuterCar_Van" : "OuterCar_Saloon" };
                mesh.CombineMeshes(subs, false, false, false);
                mesh.RecalculateBounds();
                foreach (var c in subs) Object.DestroyImmediate(c.mesh);
                Debug.Log($"[Campus Rx] Car mesh {mesh.name}: {mesh.vertexCount} verts, {mesh.subMeshCount} sub-meshes, bounds {mesh.bounds.size} from {parts.Length} parts");
                cache[van] = mesh;
                meshes.Add(mesh);
            }
            foreach (var mr in parts) Object.DestroyImmediate(mr.gameObject);
            car.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = car.gameObject.AddComponent<MeshRenderer>();
            r.sharedMaterials = slots;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        /// <summary>A small saloon or a van, +Z forward: body, glasshouse, roof, four round wheels, lights.</summary>
        static void CarModel(Transform car, bool van, Material body, Material glass, Material tyre, Material head, Material tail)
        {
            float len = van ? 4.8f : 4.3f;
            if (van)
            {
                GreyboxKit.LocalBlock(car, "Body", new Vector3(0f, 1.05f, 0f), new Vector3(1.9f, 1.5f, len), body, collider: false);
                GreyboxKit.LocalBlock(car, "Windows", new Vector3(0f, 1.45f, 0.1f), new Vector3(1.92f, 0.45f, len - 0.6f), glass, collider: false);
                GreyboxKit.LocalBlock(car, "Windscreen", new Vector3(0f, 1.4f, len * 0.5f), new Vector3(1.7f, 0.6f, 0.04f), glass, collider: false);
            }
            else
            {
                GreyboxKit.LocalBlock(car, "Body", new Vector3(0f, 0.6f, 0f), new Vector3(1.8f, 0.62f, len), body, collider: false);
                GreyboxKit.LocalBlock(car, "Glass", new Vector3(0f, 1.13f, -0.2f), new Vector3(1.62f, 0.46f, 2.1f), glass, collider: false);
                GreyboxKit.LocalBlock(car, "Roof", new Vector3(0f, 1.38f, -0.25f), new Vector3(1.56f, 0.07f, 1.8f), body, collider: false);
            }
            foreach (float x in new[] { -0.82f, 0.82f })
                foreach (float z in new[] { len * 0.5f - 0.85f, -len * 0.5f + 0.85f })
                {
                    var w = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    Object.DestroyImmediate(w.GetComponent<Collider>());
                    w.name = "Wheel";
                    w.transform.SetParent(car, false);
                    w.transform.localPosition = new Vector3(x, 0.33f, z);
                    w.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                    w.transform.localScale = new Vector3(0.66f, 0.11f, 0.66f);
                    w.GetComponent<MeshRenderer>().sharedMaterial = tyre;
                }
            float lightY = van ? 0.75f : 0.68f;
            foreach (float x in new[] { -0.62f, 0.62f })
            {
                GreyboxKit.LocalBlock(car, "Head", new Vector3(x, lightY, len * 0.5f + 0.01f), new Vector3(0.36f, 0.14f, 0.04f), head, collider: false);
                GreyboxKit.LocalBlock(car, "Tail", new Vector3(x, lightY + 0.05f, -len * 0.5f - 0.01f), new Vector3(0.34f, 0.12f, 0.04f), tail, collider: false);
            }
        }

        /// <summary>Where a street crosses water (the river outside the wall): a flat concrete deck with parapets, in 1.5 m pieces.</summary>
        static int Bridge(MeshBuilder mb, Vector2 a, Vector2 b, float w, List<List<Vector2>> water)
        {
            if (water == null) return 0;
            float len = Vector2.Distance(a, b);
            if (len < 0.1f) return 0;
            var rot = Quaternion.LookRotation(new Vector3(b.x - a.x, 0f, b.y - a.y));
            int n = Mathf.CeilToInt(len / 1.5f), count = 0;
            for (int i = 0; i < n; i++)
            {
                var p = Vector2.Lerp(a, b, (i + 0.5f) / n);
                var side3 = rot * Vector3.right;
                var side = new Vector2(side3.x, side3.z) * (w * 0.5f);
                bool wet = false;
                foreach (var wpoly in water)
                    if (PolygonUtil.Contains(wpoly, p) || PolygonUtil.Contains(wpoly, p + side) || PolygonUtil.Contains(wpoly, p - side)) { wet = true; break; }
                if (!wet) continue;
                float piece = len / n + 0.6f;
                var c = new Vector3(p.x, 0f, p.y);
                mb.AddOrientedBox(c + Vector3.up * -0.23f, new Vector3(w + 1f, 0.5f, piece), rot); // top just under the asphalt
                mb.AddOrientedBox(c + Vector3.up * 0.6f + rot * Vector3.right * (w * 0.5f + 0.35f), new Vector3(0.3f, 0.9f, piece), rot);
                mb.AddOrientedBox(c + Vector3.up * 0.6f - rot * Vector3.right * (w * 0.5f + 0.35f), new Vector3(0.3f, 0.9f, piece), rot);
                count++;
            }
            return count;
        }

        /// <summary>
        /// The neighbours from OSM (apartments west and south, the college to the north-west…): footprints placed like the
        /// campus (centre × positionScale, shape × footprintScale), walls with the window texture, flat roofs.
        /// Levels from OSM, else apartments 11, schools 5, others 4.
        /// </summary>
        static int Buildings(Transform root, OsmCampusData data, float scale, float footprintScale, List<(Vector2 a, Vector2 b, float half)> keepClear, List<Mesh> meshes, MapPainter.Sketch map)
        {
            if (data.outerBuildings == null) return 0;
            var window = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Project/Art/Textures/T_Facade_Window3.png");
            var tints = new[] { new Color(0.86f, 0.82f, 0.74f), new Color(0.80f, 0.80f, 0.80f), new Color(0.88f, 0.80f, 0.76f) };
            var walls = new MeshBuilder[tints.Length];
            for (int i = 0; i < tints.Length; i++) walls[i] = new MeshBuilder();
            var roofs = new MeshBuilder();
            var lit = new MeshBuilder();
            var rng = new System.Random(311);
            int count = 0;
            foreach (var bd in data.outerBuildings)
            {
                var raw = OsmCampusData.Points(bd.pts);
                if (raw.Count < 3) continue;
                var c = PolygonUtil.Centroid(raw);
                var poly = PolygonUtil.Clean(raw.Select(p => c * scale + (p - c) * footprintScale).ToList());
                if (poly.Count < 3 || PolygonUtil.Area(poly) < 20f) continue;
                int floors = bd.levels > 0 ? bd.levels : bd.type == "apartments" ? 11 : bd.type == "school" || bd.type == "university" ? 5 : bd.type == "roof" || bd.type == "pavilion" || bd.type == "container" ? 1 : 4;
                float h = floors * 3f;
                int tint = bd.type == "apartments" ? (Mathf.Abs(Mathf.RoundToInt(c.x * 7f + c.y * 3f)) % 2 == 0 ? 0 : 2) : 1;
                for (int e = 0; e < poly.Count; e++)
                {
                    Vector2 a = poly[e], b = poly[(e + 1) % poly.Count];
                    float len = Vector2.Distance(a, b);
                    if (len < 0.05f) continue;
                    var d = (b - a) / len;
                    var outward = new Vector3(d.y, 0f, -d.x); // CCW polygon: right-hand side is outside
                    walls[tint].AddQuadUV(new Vector3(a.x, 0f, a.y), new Vector3(b.x, 0f, b.y), new Vector3(b.x, h, b.y), new Vector3(a.x, h, a.y), outward,
                        new Vector2(0f, 0f), new Vector2(len / 3.4f, 0f), new Vector2(len / 3.4f, floors), new Vector2(0f, floors));
                    // Lit windows at night (glass area of a T_Facade_Window3 tile, as SurroundingsBuilder).
                    float bayLen = 3.4f;
                    int bays = Mathf.FloorToInt(len / bayLen);
                    var along = new Vector3(d.x, 0f, d.y);
                    var o = outward * 0.06f;
                    var a3 = new Vector3(a.x, 0f, a.y);
                    for (int f = 1; f < floors; f++)
                        for (int k = 0; k < bays; k++)
                        {
                            if (rng.NextDouble() > 0.3) continue;
                            float u0 = (k + 15f / 64f) * bayLen, u1 = (k + 50f / 64f) * bayLen, v0 = (f + 20f / 64f) * 3f, v1 = (f + 53f / 64f) * 3f;
                            lit.AddQuad(a3 + along * u0 + Vector3.up * v0 + o, a3 + along * u1 + Vector3.up * v0 + o, a3 + along * u1 + Vector3.up * v1 + o, a3 + along * u0 + Vector3.up * v1 + o, outward);
                        }
                }
                roofs.AddFlatPolygon(poly, h);
                map?.outerBuildings.Add(poly);
                for (int e = 0; e < poly.Count; e++) keepClear.Add((poly[e], poly[(e + 1) % poly.Count], 4f));
                count++;
            }
            for (int i = 0; i < tints.Length; i++)
            {
                var mat = GreyboxKit.LoadOrCreateMaterial("M_Far_Tower_" + (char)('A' + i), tints[i]);
                if (window != null && mat.GetTexture("_BaseMap") != window) { mat.SetTexture("_BaseMap", window); mat.mainTextureScale = Vector2.one; EditorUtility.SetDirty(mat); }
                Add(root, "Neighbours_" + (char)('A' + i), walls[i], mat, meshes, true);
            }
            var litMesh = lit.ToMesh("Outer_NightWindows");
            if (litMesh.vertexCount > 0)
            {
                var go = new GameObject("NightWindows");
                go.transform.SetParent(root, false);
                go.AddComponent<MeshFilter>().sharedMesh = litMesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = GreyboxKit.LoadOrCreateMaterial("M_NightWindow", new Color(1f, 0.8f, 0.52f));
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                r.lightProbeUsage = LightProbeUsage.Off;
                r.reflectionProbeUsage = ReflectionProbeUsage.Off;
                r.enabled = false; // NightWindows turns it on at night
                go.isStatic = true;
                meshes.Add(litMesh);
            }
            Add(root, "NeighbourRoofs", roofs, GreyboxKit.LoadOrCreateMaterial("M_Far_TowerRoof", new Color(0.55f, 0.55f, 0.55f)), meshes, true);
            return count;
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
