using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;

namespace CampusRx.Editor.Campus
{
    /// <summary>
    /// Menu: Campus Rx > Stage 1 > Build Campus From OSM.
    /// Generates Scenes/Campus.unity from Data/Campus/CampusOsm.json (real 中国药科大学江宁校区 footprints, roads,
    /// lakes and river from OpenStreetMap, compressed by <see cref="OsmCampusConfig.positionScale"/>).
    /// Gameplay buildings (dorm, teaching, canteen, lab ...) are replaced by enterable greybox buildings at the
    /// same spot and orientation; everything else is an extruded footprint. Then the Stage 2 systems, props,
    /// NPCs and NavMesh are added exactly as for the old ring layout, and walk times are measured on the NavMesh.
    /// Map data (c) OpenStreetMap contributors, ODbL 1.0 — keep the credit in the game's credits.
    /// </summary>
    public static class OsmCampusBuilder
    {
        const string ScenePath = GreyboxKit.Root + "/Scenes/Campus.unity";
        const string ConfigPath = GreyboxKit.Root + "/Data/Campus/OsmCampusConfig.asset";
        const string JsonPath = GreyboxKit.Root + "/Data/Campus/CampusOsm.json";
        const string LayoutPath = GreyboxKit.Root + "/Data/Campus/CampusLayout_Osm.asset";
        const string MeshesPath = GreyboxKit.Root + "/Scenes/Campus_Meshes.asset";

        sealed class Road
        {
            public string type;
            public float width;
            public List<Vector2> pts;
        }

        sealed class Mats
        {
            public CampusGreyboxBuilder.Materials grey;
            public Material apartments, university, other, railing, roof;
            public Dictionary<string, Material> areas;
        }

        static readonly Dictionary<string, (Color color, float height)> AreaStyles = new Dictionary<string, (Color, float)>
        {
            ["grass"] = (new Color(0.45f, 0.62f, 0.36f), 0.012f),
            ["wood"] = (new Color(0.30f, 0.48f, 0.28f), 0.014f),
            ["scrub"] = (new Color(0.40f, 0.55f, 0.32f), 0.013f),
            ["stadium"] = (new Color(0.50f, 0.60f, 0.45f), 0.016f),
            ["track"] = (new Color(0.72f, 0.38f, 0.32f), 0.020f),
            ["pitch"] = (new Color(0.36f, 0.62f, 0.38f), 0.024f),
            ["pool"] = (new Color(0.35f, 0.65f, 0.85f), 0.028f),
            ["parking"] = (new Color(0.55f, 0.55f, 0.55f), 0.018f),
        };

        const float WaterHeight = 0.035f;
        const float RoadHeight = 0.05f;

        [MenuItem("Campus Rx/Stage 1/Build Campus From OSM")]
        public static void Build()
        {
            if (!GreyboxKit.Unattended && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null &&
                !GreyboxKit.Confirm($"{ScenePath} already exists. Rebuild it from OpenStreetMap data?", "Rebuild"))
                return;

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            if (!GreyboxKit.TryLoadCommon(out var settings, out var inputActions))
                return;
            var config = GreyboxKit.LoadOrCreate<OsmCampusConfig>(ConfigPath);
            if (config.osmJson == null)
            {
                config.osmJson = AssetDatabase.LoadAssetAtPath<TextAsset>(JsonPath);
                EditorUtility.SetDirty(config);
            }
            if (config.osmJson == null)
            {
                Debug.LogError($"[Campus Rx] {JsonPath} missing. Run Tools/osm_to_campus_json.py first.");
                return;
            }
            var data = JsonUtility.FromJson<OsmCampusData>(config.osmJson.text);
            var mats = LoadMats();
            var meshes = new List<Mesh>();

            GreyboxKit.CreateSunAndVolume();
            var env = new GameObject("Campus").transform;

            float ps = config.positionScale;
            var boundary = PolygonUtil.Clean(OsmCampusData.Points(data.boundary).Select(p => p * ps).ToList());
            var roads = LoadRoads(data, config);
            var water = data.water.Select(w => (w.name, pts: PolygonUtil.Clean(OsmCampusData.Points(w.pts).Select(p => p * ps).ToList()))).ToList();

            // --- Gameplay buildings: a box at each mapped OSM building, door towards the nearest road ---
            var layout = GreyboxKit.LoadOrCreate<CampusLayout>(LayoutPath);
            var specs = new List<BuildingSpec>();
            var usedOsm = new HashSet<OsmBuilding>();
            foreach (var map in config.places)
            {
                var osm = data.buildings.FirstOrDefault(b => b.name == map.osmName);
                if (osm == null)
                {
                    Debug.LogWarning($"[Campus Rx] OSM building '{map.osmName}' for place '{map.id}' not found.");
                    continue;
                }
                usedOsm.Add(osm);
                specs.Add(MakeSpec(map, ScaledFootprint(osm, config), roads));
            }
            layout.buildings = specs.ToArray();
            layout.spawnBuildingId = config.spawnBuildingId;
            layout.routeChecks = config.routeChecks;
            layout.groundSize = 10f; // unused by this builder
            EditorUtility.SetDirty(layout);

            // --- Ground, areas, water, roads ---
            BuildGround(env, boundary, mats);
            BuildAreas(env, data, config, mats, meshes);
            var crossing = FindWaterCrossings(roads, water);
            BuildWater(env, water, roads, crossing, config, mats, meshes);
            BuildRoads(env, roads, specs, mats, meshes);
            BuildRailings(env, roads, water, crossing, config, mats);

            // --- Buildings ---
            var buildingsRoot = new GameObject("Buildings").transform;
            buildingsRoot.SetParent(env);
            var gameplay = new CampusGameplayBuilder.Context { campusRoot = env, layout = layout, settings = settings, inputActions = inputActions };
            foreach (var spec in specs)
            {
                var root = CampusGreyboxBuilder.BuildBuilding(buildingsRoot, layout, spec, mats.grey);
                gameplay.buildingRoots[spec.id] = root;
                AddFacadeShell(root, spec, layout, mats, meshes);
            }
            var footprints = new List<List<Vector2>>();
            var otherRoot = new GameObject("Other_Buildings").transform;
            otherRoot.SetParent(buildingsRoot);
            int skipped = 0;
            foreach (var b in data.buildings)
            {
                if (usedOsm.Contains(b))
                    continue;
                var fp = ScaledFootprint(b, config);
                if (specs.Any(s => OverlapsSpec(fp, s, 1.5f)))
                {
                    skipped++;
                    continue;
                }
                footprints.Add(fp);
                BuildExtrusion(otherRoot, b, fp, config, mats, meshes);
            }
            foreach (var s in specs)
                footprints.Add(SpecCorners(s, 0f));

            // --- Gates, boundary, trees ---
            var gateRoot = BuildGates(env, data, boundary, roads, mats, ps);
            gameplay.gateRoot = gateRoot;
            BuildBoundary(env, boundary, config, data.gates.Select(g => new Vector2(g.x, g.y) * ps).ToList());
            var propDoors = specs.Select(sp => new StreetPropsBuilder.Door
            {
                position = sp.position + new Vector2(Mathf.Sin(sp.yaw * Mathf.Deg2Rad), Mathf.Cos(sp.yaw * Mathf.Deg2Rad)) * (sp.size.y * 0.5f),
                yaw = sp.yaw,
                vending = sp.kind == BuildingKind.Dorm || sp.kind == BuildingKind.Canteen,
                bikes = sp.kind == BuildingKind.Dorm,
            }).ToList();
            var propSpots = StreetPropsBuilder.Build(env, config, roads.Select(r => (r.pts, r.width)).ToList(),
                water.Select(w => w.pts).ToList(), footprints, boundary, propDoors, meshes);
            BuildTrees(env, data, config, boundary, roads, water, footprints, specs, propSpots, mats, meshes);

            // --- Player, Stage 2 systems, NavMesh ---
            var spawnSpec = specs.FirstOrDefault(s => s.id == config.spawnBuildingId) ?? specs.First();
            Vector3 front = Quaternion.Euler(0f, spawnSpec.yaw, 0f) * Vector3.forward;
            Vector3 spawnPos = new Vector3(spawnSpec.position.x, 0.05f, spawnSpec.position.y) + front * (spawnSpec.size.y * 0.5f + 4f);
            var player = GreyboxKit.CreatePlayerRig(spawnPos, spawnSpec.yaw, settings, inputActions, mats.grey.player, mats.grey.marker);
            gameplay.player = player;
            var systems = CampusGameplayBuilder.Build(gameplay);
            CampusStage2Content.Build(gameplay, systems);
            PhoneSetup.Build(gameplay, systems);
            DeliverySetup.Build(gameplay, systems);
            WardrobeSetup.Build(gameplay, systems);
            WildlifeBuilder.Build(systems.session, water, roads.Select(r => (r.type, r.width, r.pts)).ToList(), footprints, boundary, WaterHeight, config.swanLake);

            SaveMeshes(meshes);
            CampusGameplayBuilder.BakeNavMesh(env);

            GreyboxKit.EnsureFolder(GreyboxKit.Root + "/Scenes");
            EditorSceneManager.SaveScene(scene, ScenePath);
            GreyboxKit.AddSceneToBuildFirst(ScenePath);
            AssetDatabase.SaveAssets();
            Selection.activeGameObject = player;

            string report = $"{specs.Count} gameplay buildings, {footprints.Count - specs.Count} others ({skipped} hidden under gameplay boxes), " +
                            $"{roads.Count} roads, {water.Count} water bodies.\n" + RouteReport(config, systems, settings.walkSpeed, settings.sprintSpeed);
            Debug.Log($"[Campus Rx] Built {ScenePath} from OpenStreetMap data.\n{report}");
            GreyboxKit.Notify("Campus Rx - OSM campus built", report);
            EditorUtility.UnloadUnusedAssetsImmediate(); // rebuilds leave old meshes behind; keep the 8 GB Mac happy
            System.GC.Collect();
        }

        // ---------------------------------------------------------------- data

        static List<Road> LoadRoads(OsmCampusData data, OsmCampusConfig config)
        {
            var list = new List<Road>();
            foreach (var r in data.roads)
            {
                float w = config.RoadWidthFor(r.type);
                if (w <= 0f) continue;
                var pts = OsmCampusData.Points(r.pts).Select(p => p * config.positionScale).ToList();
                if (pts.Count >= 2) list.Add(new Road { type = r.type, width = w, pts = pts });
            }
            // Wide roads first so narrow paths draw on top of them.
            return list.OrderByDescending(r => r.width).ToList();
        }

        static List<Vector2> ScaledFootprint(OsmBuilding b, OsmCampusConfig config)
        {
            var real = OsmCampusData.Points(b.pts);
            var c = PolygonUtil.Centroid(real);
            return PolygonUtil.Clean(real.Select(p => c * config.positionScale + (p - c) * config.footprintScale).ToList());
        }

        static BuildingSpec MakeSpec(OsmPlaceMapping map, List<Vector2> fp, List<Road> roads)
        {
            PolygonUtil.OrientedBox(fp, out var centre, out var axis, out var size);
            var perp = new Vector2(-axis.y, axis.x);
            // Candidate door faces: +-axis (half = size.x / 2) and +-perp (half = size.y / 2).
            var faces = new[] { (axis, size.x, size.y), (-axis, size.x, size.y), (perp, size.y, size.x), (-perp, size.y, size.x) };
            float best = float.MaxValue;
            Vector2 normal = perp; float depth = size.y, width = size.x;
            foreach (var (n, along, across) in faces)
            {
                Vector2 mid = centre + n * along * 0.5f;
                float d = DistanceToRoads(mid, roads, minWidth: 3f);
                if (d < best) { best = d; normal = n; depth = along; width = across; }
            }
            float yaw = Mathf.Atan2(normal.x, normal.y) * Mathf.Rad2Deg;
            var finalSize = new Vector2(Mathf.Max(width, map.minSize.x), Mathf.Max(depth, map.minSize.y));
            return new BuildingSpec(map.id, map.osmName, map.kind, centre, yaw, finalSize, map.floors, map.enterable);
        }

        static float DistanceToRoads(Vector2 p, List<Road> roads, float minWidth)
        {
            float best = float.MaxValue;
            foreach (var r in roads)
            {
                if (r.width < minWidth) continue;
                for (int i = 1; i < r.pts.Count; i++)
                    best = Mathf.Min(best, PolygonUtil.DistanceToSegment(p, r.pts[i - 1], r.pts[i]) - r.width * 0.5f);
            }
            return best;
        }

        static List<Vector2> SpecCorners(BuildingSpec s, float margin)
        {
            var rot = Quaternion.Euler(0f, s.yaw, 0f);
            float hx = s.size.x * 0.5f + margin, hz = s.size.y * 0.5f + margin;
            return new[] { new Vector3(-hx, 0, -hz), new Vector3(hx, 0, -hz), new Vector3(hx, 0, hz), new Vector3(-hx, 0, hz) }
                .Select(v => { var w = rot * v; return new Vector2(w.x + s.position.x, w.z + s.position.y); }).ToList();
        }

        static bool InsideSpec(Vector2 p, BuildingSpec s, float margin)
        {
            Vector3 local = Quaternion.Euler(0f, -s.yaw, 0f) * new Vector3(p.x - s.position.x, 0f, p.y - s.position.y);
            return Mathf.Abs(local.x) <= s.size.x * 0.5f + margin && Mathf.Abs(local.z) <= s.size.y * 0.5f + margin;
        }

        static bool OverlapsSpec(List<Vector2> fp, BuildingSpec s, float margin)
        {
            if (InsideSpec(PolygonUtil.Centroid(fp), s, margin)) return true;
            if (fp.Any(p => InsideSpec(p, s, margin))) return true;
            var corners = SpecCorners(s, margin);
            return corners.Any(c => PolygonUtil.Contains(fp, c));
        }

        /// <summary>For each road, the indices of segments that pass over water (bridges / boardwalks).</summary>
        static Dictionary<Road, List<int>> FindWaterCrossings(List<Road> roads, List<(string name, List<Vector2> pts)> water)
        {
            var result = new Dictionary<Road, List<int>>();
            foreach (var r in roads)
                for (int i = 1; i < r.pts.Count; i++)
                    for (int k = 1; k < 10; k++)
                    {
                        var p = Vector2.Lerp(r.pts[i - 1], r.pts[i], k / 10f);
                        if (water.Any(w => PolygonUtil.Contains(w.pts, p)))
                        {
                            if (!result.TryGetValue(r, out var list)) result[r] = list = new List<int>();
                            list.Add(i);
                            break;
                        }
                    }
            return result;
        }

        // ---------------------------------------------------------------- geometry

        static void BuildGround(Transform env, List<Vector2> boundary, Mats mats)
        {
            var min = new Vector2(boundary.Min(p => p.x), boundary.Min(p => p.y));
            var max = new Vector2(boundary.Max(p => p.x), boundary.Max(p => p.y));
            var c = (min + max) * 0.5f;
            var size = max - min + Vector2.one * 60f;
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";
            ground.transform.SetParent(env);
            ground.transform.position = new Vector3(c.x, 0f, c.y);
            ground.transform.localScale = new Vector3(size.x / 10f, 1f, size.y / 10f);
            ground.GetComponent<Renderer>().sharedMaterial = mats.grey.ground;
            ground.isStatic = true;
        }

        static void BuildAreas(Transform env, OsmCampusData data, OsmCampusConfig config, Mats mats, List<Mesh> meshes)
        {
            var root = new GameObject("Areas").transform;
            root.SetParent(env);
            foreach (var group in data.areas.GroupBy(a => a.kind))
            {
                if (!AreaStyles.TryGetValue(group.Key, out var style)) continue;
                var builder = new MeshBuilder();
                foreach (var a in group)
                    builder.AddFlatPolygon(PolygonUtil.Clean(OsmCampusData.Points(a.pts).Select(p => p * config.positionScale).ToList()), style.height);
                AddMeshObject(root, $"Area_{group.Key}", builder.ToMesh($"Area_{group.Key}"), mats.areas[group.Key], meshes, collider: false);
            }
        }

        static void BuildWater(Transform env, List<(string name, List<Vector2> pts)> water, List<Road> roads,
            Dictionary<Road, List<int>> crossing, OsmCampusConfig config, Mats mats, List<Mesh> meshes)
        {
            var root = new GameObject("Water").transform;
            root.SetParent(env);
            var surface = new MeshBuilder();
            foreach (var w in water)
                surface.AddFlatPolygon(w.pts, WaterHeight);
            AddMeshObject(root, "Water_Surface", surface.ToMesh("Water_Surface"), mats.grey.water, meshes, collider: false);

            // Invisible bank walls (1 m pieces merged into runs), open where a road crosses onto the water.
            var crossSegs = new List<(Vector2 a, Vector2 b, float half)>();
            foreach (var kv in crossing)
                foreach (int i in kv.Value)
                    crossSegs.Add((kv.Key.pts[i - 1], kv.Key.pts[i], kv.Key.width * 0.5f));
            int index = 0;
            foreach (var w in water)
            {
                var banks = new GameObject($"Banks_{(string.IsNullOrEmpty(w.name) ? index.ToString() : w.name)}").transform;
                banks.SetParent(root);
                index++;
                for (int e = 0; e < w.pts.Count; e++)
                {
                    Vector2 a = w.pts[e], b = w.pts[(e + 1) % w.pts.Count];
                    float len = Vector2.Distance(a, b);
                    int n = Mathf.Max(1, Mathf.CeilToInt(len));
                    int runStart = -1;
                    for (int k = 0; k <= n; k++)
                    {
                        bool keep = k < n && !crossSegs.Any(s =>
                            PolygonUtil.DistanceToSegment(Vector2.Lerp(a, b, (k + 0.5f) / n), s.a, s.b) < s.half + 0.2f);
                        if (keep && runStart < 0) runStart = k;
                        if (!keep && runStart >= 0)
                        {
                            Wall(banks, $"Bank_{e}_{runStart}", Vector2.Lerp(a, b, (float)runStart / n), Vector2.Lerp(a, b, (float)k / n), config.bankWallHeight, 0.4f, null);
                            runStart = -1;
                        }
                    }
                }
            }
        }

        static void BuildRailings(Transform env, List<Road> roads, List<(string name, List<Vector2> pts)> water,
            Dictionary<Road, List<int>> crossing, OsmCampusConfig config, Mats mats)
        {
            var root = new GameObject("Bridges").transform;
            root.SetParent(env);
            int count = 0;
            foreach (var kv in crossing)
            {
                var r = kv.Key;
                foreach (int i in kv.Value)
                {
                    Vector2 a = r.pts[i - 1], b = r.pts[i];
                    float len = Vector2.Distance(a, b);
                    if (len < 0.1f) continue;
                    // Part of the segment over water, extended 1.5 m onto each bank.
                    float t0 = 1f, t1 = 0f;
                    for (int k = 0; k <= 40; k++)
                    {
                        float t = k / 40f;
                        if (water.Any(w => PolygonUtil.Contains(w.pts, Vector2.Lerp(a, b, t)))) { t0 = Mathf.Min(t0, t); t1 = Mathf.Max(t1, t); }
                    }
                    if (t1 < t0) continue;
                    t0 = Mathf.Max(0f, t0 - 1.5f / len);
                    t1 = Mathf.Min(1f, t1 + 1.5f / len);
                    Vector2 dir = (b - a) / len, side = new Vector2(-dir.y, dir.x) * (r.width * 0.5f + 0.1f);
                    Vector2 p0 = Vector2.Lerp(a, b, t0), p1 = Vector2.Lerp(a, b, t1);
                    Wall(root, $"Rail_{count}_L", p0 + side, p1 + side, 1.0f, 0.15f, mats.railing);
                    Wall(root, $"Rail_{count}_R", p0 - side, p1 - side, 1.0f, 0.15f, mats.railing);
                    count++;
                }
            }
        }

        static void BuildRoads(Transform env, List<Road> roads, List<BuildingSpec> specs, Mats mats, List<Mesh> meshes)
        {
            var root = new GameObject("Roads").transform;
            root.SetParent(env);
            var builder = new MeshBuilder();
            float lift = 0f;
            foreach (var r in roads)
            {
                lift = Mathf.Min(lift + 0.00002f, 0.01f); // later (narrower) roads a hair higher
                for (int i = 1; i < r.pts.Count; i++)
                {
                    Vector2 a = r.pts[i - 1], b = r.pts[i];
                    if (specs.Any(s => InsideSpec((a + b) * 0.5f, s, -0.5f))) continue; // no road through enterable floors
                    builder.AddSegment(a, b, r.width, RoadHeight + lift);
                }
            }
            AddMeshObject(root, "Road_Surface", builder.ToMesh("Road_Surface"), mats.grey.road, meshes, collider: false);
        }

        /// <summary>Windowed facade over a gameplay building's upper floors (the cube stays as the collider).</summary>
        static void AddFacadeShell(Transform root, BuildingSpec spec, CampusLayout layout, Mats mats, List<Mesh> meshes)
        {
            var upper = root.Find("Upper_Floors");
            float bottom = layout.floorHeight;
            if (upper == null) { upper = root.Find("Mass"); bottom = 0f; }
            if (upper == null || !upper.TryGetComponent<MeshRenderer>(out var cubeRenderer)) return;
            cubeRenderer.enabled = false;
            float hx = spec.size.x * 0.5f + 0.02f, hz = spec.size.y * 0.5f + 0.02f;
            var rect = new List<Vector2> { new Vector2(-hx, -hz), new Vector2(hx, -hz), new Vector2(hx, hz), new Vector2(-hx, hz) };
            var builder = new MeshBuilder();
            builder.AddExtrusion(rect, bottom, Mathf.Max(1, spec.floors) * layout.floorHeight);
            var kindColor = mats.grey.buildings[spec.kind].GetColor("_BaseColor");
            var facade = spec.kind == BuildingKind.Dorm ? mats.apartments
                : spec.kind == BuildingKind.Library ? FacadeTextures.CurtainWall("M_Facade_Library_Glass", Color.white)
                : FacadeTextures.Material($"M_Facade_{spec.kind}", Color.Lerp(kindColor, Color.white, 0.45f));
            var go = new GameObject("Facade");
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = builder.ToMesh($"Facade_{spec.id}");
            go.AddComponent<MeshRenderer>().sharedMaterials = new[] { facade, mats.roof };
            go.isStatic = true;
            meshes.Add(go.GetComponent<MeshFilter>().sharedMesh);
        }

        static void BuildExtrusion(Transform parent, OsmBuilding b, List<Vector2> fp, OsmCampusConfig config, Mats mats, List<Mesh> meshes)
        {
            int levels = b.levels > 0 ? b.levels
                : b.type == "apartments" ? config.defaultLevels.x
                : b.type == "university" ? config.defaultLevels.y : config.defaultLevels.z;
            if (b.name.Contains("号楼") && b.levels <= 0) levels = config.defaultLevels.x; // 文X苑 dorms tagged university
            if (b.name.Contains("温室") || b.name.Contains("管理用房") || b.name.Contains("库房")) levels = 1;
            float h = levels * config.floorHeight;
            var builder = new MeshBuilder();
            builder.AddExtrusion(fp, h);
            string label = string.IsNullOrEmpty(b.name) ? $"Building_{b.osmId}" : b.name;
            var mat = b.name.Contains("号楼") || b.type == "apartments" ? mats.apartments
                    : b.type == "university" ? mats.university : mats.other;
            AddMeshObject(parent, label, builder.ToMesh(label), new[] { mat, mats.roof }, meshes, collider: true);
        }

        static Transform BuildGates(Transform env, OsmCampusData data, List<Vector2> boundary, List<Road> roads, Mats mats, float ps)
        {
            Transform main = null;
            foreach (var g in data.gates)
            {
                var p = new Vector2(g.x, g.y) * ps;
                // Face along the widest nearby road, pointing into the campus.
                Vector2 inward = (PolygonUtil.Centroid(boundary) - p).normalized;
                Road road = null; int seg = 0; float best = float.MaxValue;
                foreach (var r in roads)
                    for (int i = 1; i < r.pts.Count; i++)
                    {
                        float d = PolygonUtil.DistanceToSegment(p, r.pts[i - 1], r.pts[i]);
                        if (d < best - 0.5f || (d < best + 0.5f && road != null && r.width > road.width)) { best = d; road = r; seg = i; }
                    }
                float width = road != null ? road.width : 6f;
                if (road != null)
                {
                    Vector2 dir = (road.pts[seg] - road.pts[seg - 1]).normalized;
                    inward = Vector2.Dot(dir, inward) >= 0f ? dir : -dir;
                    p = ClosestOnSegment(p, road.pts[seg - 1], road.pts[seg]);
                }
                p += inward * 3f;
                var root = new GameObject(g.name).transform;
                root.SetParent(env);
                root.position = new Vector3(p.x, 0f, p.y);
                root.rotation = Quaternion.LookRotation(new Vector3(inward.x, 0f, inward.y));
                float half = width * 0.5f + 1.5f;
                bool isMain = g.kind == "main";
                float h = isMain ? 6f : 4f;
                var cap = GreyboxKit.LoadOrCreateMaterial("M_Gate_Cap", new Color(0.84f, 0.83f, 0.80f));
                var trim = GreyboxKit.LoadOrCreateMaterial("M_Gate_Trim", new Color(0.56f, 0.55f, 0.52f));
                foreach (float sx in new[] { -1f, 1f })
                {
                    string n = sx < 0f ? "L" : "R";
                    GreyboxKit.LocalBlock(root, $"Pillar_{n}", new Vector3(sx * half, h * 0.5f, 0f), new Vector3(2f, h, 2f), mats.grey.gate);
                    GreyboxKit.LocalBlock(root, $"Pillar_{n}_Plinth", new Vector3(sx * half, 0.3f, 0f), new Vector3(2.4f, 0.6f, 2.4f), trim, collider: false);
                }
                if (isMain)
                {
                    float beamW = half * 2f + 3f;
                    GreyboxKit.LocalBlock(root, "Beam", new Vector3(0f, h + 0.8f, 0f), new Vector3(beamW, 1.6f, 1.5f), mats.grey.gate);
                    GreyboxKit.LocalBlock(root, "Beam_Cap", new Vector3(0f, h + 1.68f, 0f), new Vector3(beamW + 0.3f, 0.18f, 1.7f), cap, collider: false);
                    GreyboxKit.LocalBlock(root, "Beam_Under", new Vector3(0f, h + 0.06f, 0f), new Vector3(beamW, 0.14f, 1.55f), trim, collider: false);
                    // School name (fictional, localized) on both faces of the lintel.
                    foreach (float sz in new[] { -1f, 1f })
                    {
                        var sign = new GameObject(sz < 0f ? "SchoolName_Out" : "SchoolName_In");
                        sign.transform.SetParent(root, false);
                        sign.transform.localPosition = new Vector3(0f, h + 0.85f, sz * 0.77f);
                        sign.transform.localRotation = Quaternion.Euler(0f, sz < 0f ? 0f : 180f, 0f);
                        sign.AddComponent<TextMesh>();
                        var ws = sign.AddComponent<CampusRx.UI.WorldSign>();
                        GreyboxKit.SetRef(ws, "shader", Shader.Find("CampusRx/WorldText"));
                    }
                    BuildGatehouse(root, new Vector3(-(half + 5f), 0f, 3f)); // the delivery rack stands on the other side
                }
                if (isMain || main == null) main = root;
            }
            return main;
        }

        /// <summary>门卫室 beside the main gate (also where delivery riders wait in the sheet).</summary>
        static void BuildGatehouse(Transform gate, Vector3 local)
        {
            var wall = GreyboxKit.LoadOrCreateMaterial("M_Gatehouse_Wall", new Color(0.91f, 0.90f, 0.87f));
            var glass = GreyboxKit.LoadOrCreateMaterial("M_Gatehouse_Window", new Color(0.62f, 0.71f, 0.76f));
            var roof = GreyboxKit.LoadOrCreateMaterial("M_Gate_Trim", new Color(0.56f, 0.55f, 0.52f));
            var root = new GameObject("Gatehouse").transform;
            root.SetParent(gate, false);
            root.localPosition = local;
            GreyboxKit.LocalBlock(root, "Walls", new Vector3(0f, 1.5f, 0f), new Vector3(4.2f, 3f, 3.4f), wall);
            GreyboxKit.LocalBlock(root, "Roof", new Vector3(0f, 3.1f, 0f), new Vector3(4.8f, 0.2f, 4.0f), roof, collider: false);
            GreyboxKit.LocalBlock(root, "Window_Road", new Vector3(2.11f, 1.7f, 0f), new Vector3(0.04f, 1.0f, 2.2f), glass, collider: false);
            GreyboxKit.LocalBlock(root, "Window_Out", new Vector3(0f, 1.7f, -1.71f), new Vector3(2.6f, 1.0f, 0.04f), glass, collider: false);
        }

        static Vector2 ClosestOnSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float t = ab.sqrMagnitude < 1e-6f ? 0f : Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            return a + ab * t;
        }

        static void BuildBoundary(Transform env, List<Vector2> boundary, OsmCampusConfig config, List<Vector2> gates)
        {
            var root = new GameObject("Boundary").transform;
            root.SetParent(env);
            var fence = GreyboxKit.LoadOrCreateMaterial("M_Grey_Fence", new Color(0.36f, 0.38f, 0.40f));
            const float gap = 9f; // half-width of the see-through opening at a gate (still blocks the player)
            for (int i = 0; i < boundary.Count; i++)
            {
                Vector2 a = boundary[i], b = boundary[(i + 1) % boundary.Count];
                float len = Vector2.Distance(a, b);
                if (len < 0.05f) continue;
                Vector2 dir = (b - a) / len;
                float cut0 = -1f, cut1 = -1f;
                foreach (var g in gates)
                {
                    float t = Vector2.Dot(g - a, dir);
                    if (t < -gap || t > len + gap || PolygonUtil.DistanceToSegment(g, a, b) > 6f) continue;
                    cut0 = Mathf.Clamp(t - gap, 0f, len);
                    cut1 = Mathf.Clamp(t + gap, 0f, len);
                    break;
                }
                if (cut0 < 0f)
                {
                    Wall(root, $"Wall_{i}", a, b, config.boundaryWallHeight, 0.3f, fence);
                    continue;
                }
                Wall(root, $"Wall_{i}_a", a, a + dir * cut0, config.boundaryWallHeight, 0.3f, fence);
                Wall(root, $"Wall_{i}_gate", a + dir * cut0, a + dir * cut1, config.boundaryWallHeight, 0.3f, null);
                Wall(root, $"Wall_{i}_b", a + dir * cut1, b, config.boundaryWallHeight, 0.3f, fence);
            }
        }

        static void BuildTrees(Transform env, OsmCampusData data, OsmCampusConfig config, List<Vector2> boundary, List<Road> roads,
            List<(string name, List<Vector2> pts)> water, List<List<Vector2>> footprints, List<BuildingSpec> specs, List<Vector2> propSpots, Mats mats, List<Mesh> meshes)
        {
            var doors = specs.Select(sp => sp.position + new Vector2(Mathf.Sin(sp.yaw * Mathf.Deg2Rad), Mathf.Cos(sp.yaw * Mathf.Deg2Rad)) * (sp.size.y * 0.5f)).ToList();
            var gateSpots = data.gates.Select(g => new Vector2(g.x, g.y) * config.positionScale).ToList();
            var candidates = new List<Vector2>();
            // Cherry grove first (dense grid with jitter), so the tree cap never starves it.
            Vector2 cherryC = config.cherryCentre * config.positionScale;
            float cherryR = config.cherryRadius * config.positionScale;
            var jitter = new System.Random(4);
            for (float gx = -cherryR; gx <= cherryR; gx += config.cherrySpacing)
                for (float gy = -cherryR; gy <= cherryR; gy += config.cherrySpacing)
                {
                    var p = cherryC + new Vector2(gx, gy) + new Vector2((float)jitter.NextDouble() - 0.5f, (float)jitter.NextDouble() - 0.5f) * config.cherrySpacing * 0.5f;
                    if ((p - cherryC).sqrMagnitude <= cherryR * cherryR) candidates.Add(p);
                }
            var treeRoads = new HashSet<string> { "footway", "path", "pedestrian", "residential", "unclassified", "tertiary", "living_street" };
            foreach (var r in roads.Where(r => treeRoads.Contains(r.type)))
            {
                for (int i = 1; i < r.pts.Count; i++)
                {
                    Vector2 a = r.pts[i - 1], b = r.pts[i];
                    float len = Vector2.Distance(a, b);
                    if (len < 0.1f) continue;
                    Vector2 dir = (b - a) / len, n = new Vector2(-dir.y, dir.x);
                    for (float s = config.treeSpacing * 0.5f; s < len; s += config.treeSpacing)
                        foreach (float sign in new[] { -1f, 1f })
                            candidates.Add(a + dir * s + n * sign * (r.width * 0.5f + 1.8f));
                }
            }
            var rng = new System.Random(20261217);
            foreach (var area in data.areas.Where(a => a.kind == "wood" || a.kind == "scrub"))
            {
                var poly = OsmCampusData.Points(area.pts).Select(p => p * config.positionScale).ToList();
                float areaM2 = Mathf.Abs(PolygonUtil.SignedArea(poly));
                int count = Mathf.FloorToInt(areaM2 / config.woodAreaPerTree);
                float minX = poly.Min(p => p.x), maxX = poly.Max(p => p.x), minY = poly.Min(p => p.y), maxY = poly.Max(p => p.y);
                for (int tries = 0, placed = 0; placed < count && tries < count * 6; tries++)
                {
                    var p = new Vector2(Mathf.Lerp(minX, maxX, (float)rng.NextDouble()), Mathf.Lerp(minY, maxY, (float)rng.NextDouble()));
                    if (PolygonUtil.Contains(poly, p)) { candidates.Add(p); placed++; }
                }
            }

            // Spatial hash of accepted trees for spacing.
            var cells = new Dictionary<Vector2Int, List<Vector2>>();
            Vector2Int Cell(Vector2 p) => new Vector2Int(Mathf.FloorToInt(p.x / 4f), Mathf.FloorToInt(p.y / 4f));
            var accepted = new List<Vector2>();
            foreach (var p in candidates)
            {
                if (accepted.Count >= config.maxTrees) break;
                if (!PolygonUtil.Contains(boundary, p) || PolygonUtil.DistanceToOutline(boundary, p) < 2f) continue;
                if (water.Any(w => PolygonUtil.Contains(w.pts, p) || PolygonUtil.DistanceToOutline(w.pts, p) < 1.5f)) continue;
                if (footprints.Any(f => PolygonUtil.Contains(f, p) || PolygonUtil.DistanceToOutline(f, p) < config.treeClearance)) continue;
                if (roads.Any(r => NearRoad(p, r, 1.0f))) continue;
                if (doors.Any(d => (d - p).sqrMagnitude < 36f)) continue; // keep doorways clear
                if (propSpots.Any(q => (q - p).sqrMagnitude < 6.25f)) continue;
                if (gateSpots.Any(g => (g - p).sqrMagnitude < 196f)) continue; // open forecourt at each gate
                var c = Cell(p);
                bool crowded = false;
                for (int dx = -1; dx <= 1 && !crowded; dx++)
                    for (int dy = -1; dy <= 1 && !crowded; dy++)
                        if (cells.TryGetValue(new Vector2Int(c.x + dx, c.y + dy), out var list))
                            crowded = list.Any(q => (q - p).sqrMagnitude < 9f);
                if (crowded) continue;
                if (!cells.TryGetValue(c, out var own)) cells[c] = own = new List<Vector2>();
                own.Add(p);
                accepted.Add(p);
            }

            // Render as combined meshes in 80 m chunks; colliders are bare trunk boxes.
            var root = new GameObject("Trees").transform;
            root.SetParent(env);
            var colliders = new GameObject("Trunk_Colliders").transform;
            colliders.SetParent(root);
            foreach (var chunk in accepted.GroupBy(p => new Vector2Int(Mathf.FloorToInt(p.x / 80f), Mathf.FloorToInt(p.y / 80f))))
            {
                var trunks = new MeshBuilder();
                var canopies = new MeshBuilder();   // 梧桐 / 香樟 clusters
                var cherries = new MeshBuilder();
                var cedars = new MeshBuilder();
                var osmanthus = new MeshBuilder();
                var willows = new MeshBuilder();
                foreach (var p in chunk)
                {
                    float scale = 0.85f + 0.3f * (float)rng.NextDouble();
                    float yaw = (float)rng.NextDouble() * 360f, roll = (float)rng.NextDouble();
                    bool cherry = (p - cherryC).sqrMagnitude <= cherryR * cherryR;
                    bool willow = !cherry && water.Any(w => PolygonUtil.DistanceToOutline(w.pts, p) < config.willowWaterDistance);
                    float trunkH = 2.8f * scale;
                    Vector3 at = new Vector3(p.x, 0f, p.y);
                    if (cherry) // wide, low pink crowns, darker trunk
                    {
                        trunkH = 2.3f * scale;
                        AddCluster(cherries, at + Vector3.up * 3.2f * scale, 2.6f * scale, 1.25f * scale, yaw, 3);
                    }
                    else if (willow) // flat dome with hanging strands
                    {
                        trunkH = 3.0f * scale;
                        Vector3 c = at + Vector3.up * 3.6f * scale;
                        willows.AddBlob(c, new Vector3(2.0f, 1.3f, 2.0f) * scale, yaw, 8, 5);
                        for (int k = 0; k < 10; k++) // curtains of hanging twigs reaching most of the way down
                        {
                            float a = (yaw + k * 36f) * Mathf.Deg2Rad;
                            float r = (k % 2 == 0 ? 1.75f : 1.35f) * scale;
                            Vector3 off = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r;
                            float len = (k % 2 == 0 ? 1.7f : 1.4f) * scale;
                            willows.AddBlob(c + off + Vector3.down * len * 0.85f, new Vector3(0.42f, len, 0.42f) * scale, yaw, 5, 4);
                        }
                    }
                    else if (roll < config.cedarShare) // stacked tiers, dark blue-green
                    {
                        trunkH = 1.2f * scale;
                        for (int k = 0; k < 3; k++)
                            cedars.AddCone(at + Vector3.up * (1.0f + k * 1.6f) * scale, (2.1f - k * 0.55f) * scale, 2.4f * scale, yaw + k * 20f);
                    }
                    else if (roll < config.cedarShare + config.osmanthusShare) // one dense round crown
                    {
                        trunkH = 1.6f * scale;
                        osmanthus.AddBlob(at + Vector3.up * 3.0f * scale, new Vector3(1.8f, 1.7f, 1.8f) * scale, yaw, 9, 6);
                    }
                    else
                        AddCluster(canopies, at + Vector3.up * 3.9f * scale, 2.1f * scale, 1.6f * scale, yaw, 4);
                    trunks.AddBox(at + Vector3.up * trunkH * 0.5f, new Vector3(0.36f * scale, trunkH, 0.36f * scale));
                    var col = new GameObject("Trunk").AddComponent<BoxCollider>();
                    col.transform.SetParent(colliders);
                    col.transform.position = new Vector3(p.x, 1.4f, p.y);
                    col.size = new Vector3(0.5f, 2.8f, 0.5f);
                    col.gameObject.isStatic = true;
                }
                string key = $"{chunk.Key.x}_{chunk.Key.y}";
                AddMeshObject(root, $"Trunks_{key}", trunks.ToMesh($"Trunks_{key}"), mats.grey.trunk, meshes, collider: false);
                AddMeshObject(root, $"Canopies_{key}", canopies.ToMesh($"Canopies_{key}"), mats.grey.canopy, meshes, collider: false);
                var cherryMat = config.cherryBloom ? GreyboxKit.LoadOrCreateMaterial("M_Grey_Canopy_Cherry", new Color(0.98f, 0.82f, 0.88f)) : mats.grey.canopy;
                AddMeshObject(root, $"Cherry_Canopies_{key}", cherries.ToMesh($"Cherry_{key}"), cherryMat, meshes, collider: false);
                AddMeshObject(root, $"Cedar_Canopies_{key}", cedars.ToMesh($"Cedar_{key}"), GreyboxKit.LoadOrCreateMaterial("M_Grey_Canopy_Cedar", new Color(0.24f, 0.37f, 0.28f)), meshes, collider: false);
                AddMeshObject(root, $"Osmanthus_Canopies_{key}", osmanthus.ToMesh($"Osmanthus_{key}"), GreyboxKit.LoadOrCreateMaterial("M_Grey_Canopy_Osmanthus", new Color(0.25f, 0.38f, 0.22f)), meshes, collider: false);
                AddMeshObject(root, $"Willow_Canopies_{key}", willows.ToMesh($"Willow_{key}"), GreyboxKit.LoadOrCreateMaterial("M_Grey_Canopy_Willow", new Color(0.53f, 0.66f, 0.39f)), meshes, collider: false);
            }
            Debug.Log($"[Campus Rx] Trees: {accepted.Count} placed from {candidates.Count} candidates.");
        }

        /// <summary>A rounded crown made of one big top blob and smaller side blobs (梧桐/樱花 in the sheet).</summary>
        static void AddCluster(MeshBuilder mb, Vector3 centre, float radius, float halfHeight, float yawDeg, int lobes)
        {
            mb.AddBlob(centre + Vector3.up * halfHeight * 0.35f, new Vector3(radius * 0.8f, halfHeight * 0.95f, radius * 0.8f), yawDeg);
            for (int k = 0; k < lobes - 1; k++)
            {
                float a = (yawDeg + k * 360f / (lobes - 1)) * Mathf.Deg2Rad;
                var off = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * radius * 0.55f;
                mb.AddBlob(centre + off + Vector3.down * halfHeight * 0.2f, new Vector3(radius * 0.6f, halfHeight * 0.75f, radius * 0.6f), yawDeg + 30f, 7, 5);
            }
        }

        static bool NearRoad(Vector2 p, Road r, float extra)
        {
            float lim = r.width * 0.5f + extra;
            for (int i = 1; i < r.pts.Count; i++)
                if (PolygonUtil.DistanceToSegment(p, r.pts[i - 1], r.pts[i]) < lim)
                    return true;
            return false;
        }

        // ---------------------------------------------------------------- helpers

        /// <summary>Thin invisible (mat null) or visible wall along a ground line.</summary>
        static void Wall(Transform parent, string name, Vector2 a, Vector2 b, float height, float thickness, Material mat)
        {
            Vector2 d = b - a;
            if (d.magnitude < 0.05f) return;
            Vector2 mid = (a + b) * 0.5f;
            var go = GreyboxKit.Block(parent, name, new Vector3(mid.x, height * 0.5f, mid.y), new Vector3(thickness, height, d.magnitude + thickness), mat);
            go.transform.rotation = Quaternion.Euler(0f, Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg, 0f);
            if (mat == null)
                Object.DestroyImmediate(go.GetComponent<Renderer>());
        }

        static void AddMeshObject(Transform parent, string name, Mesh mesh, Material mat, List<Mesh> meshes, bool collider) =>
            AddMeshObject(parent, name, mesh, new[] { mat }, meshes, collider);

        static void AddMeshObject(Transform parent, string name, Mesh mesh, Material[] mats, List<Mesh> meshes, bool collider)
        {
            if (mesh.vertexCount == 0) return;
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterials = mats;
            if (!collider)
                mr.shadowCastingMode = ShadowCastingMode.Off;
            if (collider)
                go.AddComponent<MeshCollider>().sharedMesh = mesh;
            go.isStatic = true;
            meshes.Add(mesh);
        }

        /// <summary>Store generated meshes in one asset so the scene file stays small.</summary>
        static void SaveMeshes(List<Mesh> meshes)
        {
            AssetDatabase.DeleteAsset(MeshesPath);
            if (meshes.Count == 0) return;
            AssetDatabase.CreateAsset(meshes[0], MeshesPath);
            for (int i = 1; i < meshes.Count; i++)
                AssetDatabase.AddObjectToAsset(meshes[i], MeshesPath);
            AssetDatabase.SaveAssets();
        }

        static Mats LoadMats()
        {
            var grey = CampusGreyboxBuilder.LoadMaterials();
            var m = new Mats
            {
                grey = grey,
                apartments = FacadeTextures.Material("M_Facade_Dorm", new Color(0.93f, 0.86f, 0.74f)),
                university = FacadeTextures.Material("M_Facade_University", new Color(0.84f, 0.87f, 0.92f)),
                other = FacadeTextures.Material("M_Facade_Other", new Color(0.86f, 0.85f, 0.82f)),
                railing = GreyboxKit.LoadOrCreateMaterial("M_Grey_Railing", new Color(0.85f, 0.85f, 0.82f)),
                roof = GreyboxKit.LoadOrCreateMaterial("M_Grey_Roof", new Color(0.62f, 0.62f, 0.62f)),
                areas = new Dictionary<string, Material>(),
            };
            foreach (var kv in AreaStyles)
                m.areas[kv.Key] = GreyboxKit.LoadOrCreateMaterial($"M_Grey_Area_{kv.Key}", kv.Value.color);
            return m;
        }

        static string RouteReport(OsmCampusConfig config, CampusGameplayBuilder.Result systems, float walkSpeed, float sprintSpeed)
        {
            var sb = new StringBuilder();
            sb.AppendLine($"Walk times measured on the NavMesh (walk {walkSpeed:0.0} m/s, sprint {sprintSpeed:0.0} m/s, positionScale {config.positionScale:0.00}):");
            var path = new NavMeshPath();
            foreach (var check in config.routeChecks)
            {
                if (!systems.places.TryGetValue(check.fromId, out var a) || !systems.places.TryGetValue(check.toId, out var b))
                {
                    sb.AppendLine($"  {check.fromId} -> {check.toId}: unknown id");
                    continue;
                }
                if (!NavMesh.SamplePosition(a.Entrance, out var ha, 5f, NavMesh.AllAreas) || !NavMesh.SamplePosition(b.Entrance, out var hb, 5f, NavMesh.AllAreas)
                    || !NavMesh.CalculatePath(ha.position, hb.position, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete)
                {
                    sb.AppendLine($"  {check.fromId} -> {check.toId}: NO PATH");
                    continue;
                }
                float metres = 0f;
                for (int i = 1; i < path.corners.Length; i++) metres += Vector3.Distance(path.corners[i - 1], path.corners[i]);
                float walk = metres / Mathf.Max(0.1f, walkSpeed), sprint = metres / Mathf.Max(0.1f, sprintSpeed);
                string verdict = "";
                if (check.targetSeconds.y > 0f)
                    verdict = walk < check.targetSeconds.x ? $"  TOO SHORT (target {check.targetSeconds.x:0}-{check.targetSeconds.y:0} s)"
                            : walk > check.targetSeconds.y ? $"  TOO LONG (target {check.targetSeconds.x:0}-{check.targetSeconds.y:0} s)"
                            : $"  OK (target {check.targetSeconds.x:0}-{check.targetSeconds.y:0} s)";
                sb.AppendLine($"  {check.fromId} -> {check.toId}: {metres:0} m, walk {walk:0} s, sprint {sprint:0} s{verdict}");
            }
            return sb.ToString();
        }
    }
}
