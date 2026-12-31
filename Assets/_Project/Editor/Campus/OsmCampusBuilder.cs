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
        internal const string LayoutPath = GreyboxKit.Root + "/Data/Campus/CampusLayout_Osm.asset";
        const string MeshesPath = GreyboxKit.Root + "/Scenes/Campus_Meshes.asset";

        sealed class Road
        {
            public string type;
            public float width;
            public List<Vector2> pts;
            public bool doorPath; // generated walk to a gameplay door: no street trees along it
        }

        sealed class Mats
        {
            public CampusGreyboxBuilder.Materials grey;
            public Material apartments, university, other, railing, roof, asphalt, roofParts;
            public Material[] universityTones;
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
            if (config.removedBuildings != null && config.removedBuildings.Length > 0 && data.buildings != null)
            {
                int before = data.buildings.Length;
                data.buildings = data.buildings.Where(b => !config.removedBuildings.Contains(b.name)).ToArray();
                Debug.Log($"[Campus Rx] Removed {before - data.buildings.Length} OSM building(s): {string.Join(", ", config.removedBuildings)}.");
            }
            var mats = LoadMats();
            var meshes = new List<Mesh>();

            GreyboxKit.CreateSunAndVolume();
            var env = new GameObject("Campus").transform;

            float ps = config.positionScale;
            var boundary = PolygonUtil.Clean(OsmCampusData.Points(data.boundary).Select(p => p * ps).ToList());
            var roads = LoadRoads(data, config);
            var water = data.water.Select(w => (w.name, pts: PolygonUtil.Clean(OsmCampusData.Points(w.pts).Select(p => p * ps).ToList()))).ToList();
            // OSM sometimes maps the same pond twice: keep the first of two overlapping copies.
            for (int i = water.Count - 1; i > 0; i--)
                for (int j = 0; j < i; j++)
                    if (water[i].pts.Count > 2 && PolygonUtil.Contains(water[j].pts, PolygonUtil.Centroid(water[i].pts))
                        && Mathf.Abs(PolygonUtil.Area(water[i].pts) / Mathf.Max(0.01f, PolygonUtil.Area(water[j].pts)) - 1f) < 0.3f)
                    { water.RemoveAt(i); break; }
            if (config.rivers && data.rivers != null)
                foreach (var r in data.rivers)
                {
                    var strip = RiverStrip(OsmCampusData.Points(r.pts).Select(p => p * ps).ToList(), config.riverWidth * 0.5f, boundary, config.riverWallGap);
                    if (strip != null) water.Add((r.name, strip));
                }
            // Ponds the real campus map shows but OSM lacks (config.extraPonds): ellipses, skipped if they would touch a road.
            if (config.extraPonds != null)
                foreach (var ep in config.extraPonds)
                {
                    if (ep.size.x < 1f || ep.size.y < 1f) continue;
                    var poly = new List<Vector2>();
                    float ca = Mathf.Cos(ep.angle * Mathf.Deg2Rad), sa = Mathf.Sin(ep.angle * Mathf.Deg2Rad);
                    for (int k = 0; k < 24; k++)
                    {
                        float t = k / 24f * Mathf.PI * 2f;
                        float ex = Mathf.Cos(t) * ep.size.x * 0.5f, ey = Mathf.Sin(t) * ep.size.y * 0.5f;
                        poly.Add(ep.centre + new Vector2(ex * ca - ey * sa, ex * sa + ey * ca));
                    }
                    var hitRoad = roads.FirstOrDefault(r => poly.Any(q => NearRoad(q, r, 1.5f)) || NearRoad(ep.centre, r, 1.5f));
                    if (hitRoad != null) { Debug.LogWarning($"[Campus Rx] Extra pond {ep.name} at {ep.centre} touches a {hitRoad.type} road; skipped."); continue; }
                    if (water.Any(w => PolygonUtil.Contains(w.pts, ep.centre))) { Debug.LogWarning($"[Campus Rx] Extra pond {ep.name} is inside existing water; skipped."); continue; }
                    water.Add((ep.name, poly));
                    Debug.Log($"[Campus Rx] Extra pond {ep.name} at {ep.centre}, {ep.size.x:0}×{ep.size.y:0} m.");
                }
            // Campus ground rectangle: the boundary plus a margin, grown to take in the rivers outside the wall.
            var groundMin = new Vector2(boundary.Min(p => p.x), boundary.Min(p => p.y)) - Vector2.one * 30f;
            var groundMax = new Vector2(boundary.Max(p => p.x), boundary.Max(p => p.y)) + Vector2.one * 30f;
            foreach (var w in water)
                foreach (var p in w.pts) { groundMin = Vector2.Min(groundMin, p); groundMax = Vector2.Max(groundMax, p); }
            // The phone map is painted from the same data (MapPainter, consumed by PhoneSetup).
            var mapSketch = new MapPainter.Sketch { boundary = boundary };
            foreach (var w in water) mapSketch.water.Add(w.pts);
            foreach (var r in roads) mapSketch.roads.Add((r.pts, r.width));
            foreach (var a in data.areas)
                mapSketch.areas.Add((a.kind, OsmCampusData.Points(a.pts).Select(p => p * ps).ToList()));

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
                var spec = MakeSpec(map, ScaledFootprint(osm, config), roads, FacingTarget(map.id, data, config));
                var facing = config.placeFacing?.FirstOrDefault(x => x != null && x.id == map.id);
                if (facing != null && Compass(facing.toward) is Vector2 face)
                {
                    // Squarely facing the compass direction (so the canteens stand parallel); optionally long side first.
                    if (facing.longSideFront && spec.size.y > spec.size.x) spec.size = new Vector2(spec.size.y, spec.size.x);
                    if (facing.shortSideFront && spec.size.x > spec.size.y) spec.size = new Vector2(spec.size.y, spec.size.x);
                    spec.yaw = Mathf.Atan2(face.x, face.y) * Mathf.Rad2Deg;
                }
                var side = Compass(facing?.sideDoor);
                if (side.HasValue)
                {
                    // Local +X in the ground plane (x = east, y = north) for a building turned by yaw.
                    float yr = spec.yaw * Mathf.Deg2Rad;
                    var localX = new Vector2(Mathf.Cos(yr), -Mathf.Sin(yr));
                    spec.sideDoor = Vector2.Dot(localX, side.Value) >= 0f ? 1 : -1;
                }
                specs.Add(spec);
            }
            SeparateOverlaps(specs);
            AddDoorPaths(roads, specs, data, water.Select(w => w.pts).ToList(), config);
            layout.buildings = specs.ToArray();
            layout.spawnBuildingId = config.spawnBuildingId;
            layout.routeChecks = config.routeChecks;
            layout.groundSize = 10f; // unused by this builder
            EditorUtility.SetDirty(layout);

            // --- Ground, areas, water, roads ---
            BuildGround(env, groundMin, groundMax, water, config, mats, meshes);
            BuildAreas(env, data, config, water, mats, meshes);
            var crossing = FindWaterCrossings(roads, water);
            var spans = FindBridgeSpans(roads, water, crossing);
            BuildWater(env, water, roads, crossing, config, mats, meshes);
            BuildRoads(env, roads, specs, spans, config, mats, meshes);
            BuildBridges(env, spans, config, meshes);

            // --- Buildings ---
            var buildingsRoot = new GameObject("Buildings").transform;
            buildingsRoot.SetParent(env);
            var gameplay = new CampusGameplayBuilder.Context { campusRoot = env, layout = layout, settings = settings, inputActions = inputActions, meshes = meshes };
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
                mapSketch.buildings.Add(fp);
                if (b.name == "体育馆" && GymnasiumBuilder.Build(otherRoot, b.name, fp, config.gymFaceToward, footprints)) continue; // a real sports hall, not an office block
                BuildExtrusion(otherRoot, b, fp, config, mats, meshes);
            }
            foreach (var s in specs)
                footprints.Add(SpecCorners(s, 0f));
            // Lakeside pergola; its footprint keeps trees and props clear.
            Vector2? pergolaCentre = null;
            var pergolaLake = water.FirstOrDefault(w => w.name == config.swanLake).pts;
            var pergolaTarget = specs.FirstOrDefault(sp => sp.id == config.pergolaFacingBuilding);
            if (pergolaLake != null && pergolaTarget != null)
            {
                var pergolaFootprint = WaterBuilder.BuildLakePergola(env, pergolaLake, pergolaTarget.position, config, WaterBuilder.LoadMaterials(), meshes);
                if (pergolaFootprint != null) { footprints.Add(pergolaFootprint); pergolaCentre = PolygonUtil.Centroid(pergolaFootprint); }
            }
            // 田径场: blue track, turf pitch, grandstand; basketball courts.
            var sportsFootprints = SportsGroundBuilder.Build(env, data, config, meshes);
            Vector2? sportsCentre = sportsFootprints.Count > 0 ? PolygonUtil.Centroid(sportsFootprints[0]) : (Vector2?)null;
            footprints.AddRange(sportsFootprints);
            // Club stage (music + dubbing clubs) on open ground near its building.
            ClubStageBuilder.Placed clubStage = null;
            foreach (var nearId in config.clubStageNearBuildings)
            {
                var stageNear = specs.FirstOrDefault(sp => sp.id == nearId);
                if (stageNear == null) continue;
                clubStage = ClubStageBuilder.Build(env, stageNear, config, footprints, roads.Select(r => (r.pts, r.width)).ToList(),
                    water.Select(w => w.pts).ToList(), boundary);
                if (clubStage != null) { footprints.Add(clubStage.footprint); break; }
            }
            // 校园超市 kiosk near the player's dorm (bike, snacks, outfits).
            ShopBuilder.Placed shopPlaced = null;
            {
                var shopNear = specs.FirstOrDefault(sp => sp.id == "dorm_a");
                if (shopNear != null)
                {
                    shopPlaced = ShopBuilder.Build(env, shopNear, footprints, roads.Select(r => (r.pts, r.width)).ToList(), water.Select(w => w.pts).ToList(), boundary,
                        sportsCentre, config.shopTowardSports);
                    if (shopPlaced != null) footprints.Add(shopPlaced.footprint);
                }
                // 校园驿站: its own booth in G组团 (文思苑) between the OSM buildings in config.parcelBetweenBuildings;
                // fallback config.parcelNearPlace + parcelNorthOffset.
                var parcelNear = specs.FirstOrDefault(sp => sp.id == config.parcelNearPlace);
                var parcelAnchors = (config.parcelBetweenBuildings ?? new string[0])
                    .Select(n => data.buildings.FirstOrDefault(b => b.name == n)).Where(b => b != null)
                    .Select(b => PolygonUtil.Centroid(OsmCampusData.Points(b.pts)) * ps).ToList();
                if (shopPlaced != null)
                {
                    Vector2 target = parcelAnchors.Count > 0 ? parcelAnchors.Aggregate(Vector2.zero, (a, b) => a + b) / parcelAnchors.Count + config.parcelTargetOffset
                        : parcelNear != null ? parcelNear.position + new Vector2(0f, config.parcelNorthOffset) : new Vector2(shopPlaced.window.position.x, shopPlaced.window.position.z);
                    if (parcelAnchors.Count == 0) Debug.LogWarning("[Campus Rx] Parcel station: none of parcelBetweenBuildings found in OSM, using the fallback offset.");
                    var parcelFp = ShopBuilder.BuildParcelStation(env, shopPlaced, target, footprints, roads.Select(r => (r.pts, r.width)).ToList(),
                        water.Select(w => w.pts).ToList(), boundary, config.parcelFacingYaw);
                    if (parcelFp != null) footprints.Add(parcelFp);
                }
            }

            // --- Gates, boundary, trees ---
            var gateRoot = BuildGates(env, data, boundary, roads, mats, ps);
            gameplay.gateRoot = gateRoot;
            BuildBoundary(env, boundary, config, data.gates.Select(g => new Vector2(g.x, g.y) * ps).ToList(), meshes);
            var outerClear = OuterCityBuilder.Build(env, data, null, ps, config.footprintScale, water.Select(w => w.pts).ToList(), meshes, mapSketch, boundary); // streets, metro viaduct + station outside the wall
            SurroundingsBuilder.Build(env, groundMin, groundMax, meshes, outerClear);
            var propDoors = specs.Select(sp => new StreetPropsBuilder.Door
            {
                position = sp.position + new Vector2(Mathf.Sin(sp.yaw * Mathf.Deg2Rad), Mathf.Cos(sp.yaw * Mathf.Deg2Rad)) * (sp.size.y * 0.5f),
                yaw = sp.yaw,
                vending = sp.kind == BuildingKind.Dorm || sp.kind == BuildingKind.Canteen,
                bikes = sp.kind == BuildingKind.Dorm,
                sharedBikes = sp.kind == BuildingKind.Dorm || sp.kind == BuildingKind.Canteen || sp.kind == BuildingKind.Teaching || sp.kind == BuildingKind.Lab,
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
            foreach (var s in specs) mapSketch.places.Add(SpecCorners(s, 0f));
            if (shopPlaced != null) mapSketch.places.Add(shopPlaced.footprint);
            if (clubStage != null) mapSketch.places.Add(clubStage.footprint);
            if (sportsFootprints.Count > 0) mapSketch.track = sportsFootprints[0];
            MapPainter.Pending = mapSketch;
            var systems = CampusGameplayBuilder.Build(gameplay);
            foreach (var train in env.GetComponentsInChildren<CampusRx.Core.MetroTrain>(true)) { GreyboxKit.SetRef(train, "session", systems.session); EditorUtility.SetDirty(train); }
            foreach (var cars in env.GetComponentsInChildren<CampusRx.Core.OuterTraffic>(true)) { GreyboxKit.SetRef(cars, "session", systems.session); EditorUtility.SetDirty(cars); }
            CampusStage2Content.Build(gameplay, systems);
            PhoneSetup.Build(gameplay, systems);
            DeliverySetup.Build(gameplay, systems);
            WardrobeSetup.Build(gameplay, systems);
            CampusRx.Editor.Art.RealisticLook.Apply();
            ExplorationSetup.Build(env, systems, new ExplorationSetup.Anchors
            {
                specs = specs, roads = roads.Select(r => r.pts).ToList(), water = water.Select(w => w.pts).ToList(), footprints = footprints,
                pergola = pergolaCentre, sports = sportsCentre, cherry = config.cherryCentre * config.positionScale, gate = gateRoot,
            }, meshes);
            var clinicEntrance = ClinicSetup.BuildEntrance(env, data, config); // before the grass
            {
                var excluded = data.areas.Where(ar => System.Array.IndexOf(config.grassExcludedAreas, ar.kind) >= 0)
                    .Select(ar => OsmCampusData.Points(ar.pts).Select(p => p * config.positionScale).ToList()).ToList();
                GrassBuilder.Build(env, config, boundary, roads.Select(r => (r.pts, r.width)).ToList(), excluded, meshes);
            }
            QuestSetup.Build(gameplay, systems);
            NavigationSetup.Build(systems);
            ShopBuilder.Wire(shopPlaced, systems, inputActions);
            LibrarySetup.Build(systems);
            WeatherSetup.Build(systems);
            WeeklyTestSetup.Build(systems);
            FinalExamSetup.Build(systems);
            ParcelSetup.Build(shopPlaced, systems);
            DormCurfewSetup.Build(systems);
            AchievementSetup.Build(systems);
            ReputationSetup.Build(systems);
            if (clubStage != null) ClubStageBuilder.Wire(clubStage, systems);
            ArtGalaSetup.Build(systems); // after the stage spots are wired
            GraduationSetup.Build(systems); // after FinalExamSetup, AchievementSetup, ReputationSetup
            DroneSetup.Build(systems, inputActions); // after ExplorationSetup and ShopBuilder.Wire
            DormChoresSetup.WirePhone();
            {
                // Phone-map label for the sports ground (centre of the track).
                var track = env.Find("SportsGround/Track");
                if (track != null && track.GetComponent<Renderer>() != null)
                {
                    var mapPoint = new GameObject("MapPlace_SportsGround").transform;
                    mapPoint.SetParent(track.parent, false);
                    mapPoint.position = track.GetComponent<Renderer>().bounds.center;
                    MapPlaces.Add(systems, "sports_ground", mapPoint);
                }
            }
            WeekendEventsSetup.Build(env, systems);
            MilitaryTrainingSetup.Build(env, systems); // after the sports ground; needs the March scene
            SportsMeetSetup.Build(env, systems, inputActions); // 校运会, after FinalExamSetup and the sports ground
            ClubRecruitSetup.Build(env, systems); // 百团大战: after FinalExamSetup and the canteens
            MidtermWeekSetup.Build(systems); // after LibrarySetup, WeeklyTestSetup, FinalExamSetup and the dorm
            CherrySeasonSetup.Build(env, systems, config.cherryCentre * config.positionScale, config.cherryRadius * config.positionScale); // after ExplorationSetup, FinalExamSetup and the trees
            WeeklyLetterSetup.Build(systems);
            FamilyTransferSetup.Build(systems);
            HomeBreakSetup.Build(systems); // 寒假 / 暑假回家: after FinalExamSetup and the dorm bed
            CareerPathSetup.Build(systems); // 考研 / 找工作: after HomeBreakSetup and GraduationSetup
            ClinicSetup.Build(clinicEntrance, systems, inputActions);
            FeeSetup.Build(systems); // after MidtermWeekSetup (the player desk) and FinalExamSetup
            NpcTopicsSetup.Build(systems); // NPC gossip: after the event, weather and clinic setups
            CetSetup.Build(systems); // 四六级: after CareerPath, GraduationSetup and NpcTopicsSetup
            DormNightTalkSetup.Build(systems); // 卧谈会
            DormConfessionSetup.Build(env, systems); // 楼下表白: after the banners and street props
            SnowDaySetup.Build(env, systems);
            CourseRushSetup.Build(systems); // 抢课
            DormOutageSetup.Build(systems); // 宿舍断网
            CampusKittensSetup.Build(env, systems); // 校园猫生小猫
            FitnessTestSetup.Build(systems); // 体测 // 初雪: after DormConfessionSetup (keeps clear of it), WeatherSetup, HomeBreakSetup
            SunRunSetup.Build(systems); // 阳光长跑
            CampusBannerSetup.Build(env, systems); // 红色横幅
            AlbumSetup.Build(systems); // after FinalExamSetup and the phone
            {
                // Sound: bells, ambience, footsteps, UI (synthesised unless AudioConfig has recorded clips).
                var campusAudio = systems.systems.AddComponent<CampusRx.Audio.CampusAudio>();
                campusAudio.Configure(systems.session,
                    GreyboxKit.LoadOrCreate<CampusRx.Audio.AudioConfig>(GreyboxKit.Root + "/Data/Audio/AudioConfig.asset"),
                    Object.FindAnyObjectByType<CampusRx.Phone.PhoneService>(),
                    systems.session.Player.GetComponent<CampusRx.Player.PlayerController>());
                EditorUtility.SetDirty(campusAudio);
            }
            {
                // 新手引导: hint panel for a new game (move → phone → E → class → free time).
                var guide = systems.systems.AddComponent<CampusRx.Tutorial.TutorialGuide>();
                guide.Configure(systems.session,
                    GreyboxKit.LoadOrCreate<CampusRx.Tutorial.TutorialConfig>(GreyboxKit.Root + "/Data/Core/TutorialConfig.asset"),
                    GreyboxKit.LoadOrCreate<CampusRx.UI.HudStyle>(GreyboxKit.Root + "/Data/UI/HudStyle.asset"),
                    systems.interactor,
                    Object.FindAnyObjectByType<CampusRx.Core.SaveService>());
                EditorUtility.SetDirty(guide);
            }
            CanteenMenuSetup.Build(systems, inputActions);
            {
                // 校园广播站: morning / noon / evening programme with a jingle and subtitles.
                var bc = GreyboxKit.LoadOrCreate<CampusRx.UI.BroadcastConfig>(GreyboxKit.Root + "/Data/Core/BroadcastConfig.asset");
                if (bc.newsKeys == null || bc.newsKeys.Length == 0)
                {
                    bc.newsKeys = System.Linq.Enumerable.Range(0, 7).Select(i => "broadcast.news." + i).ToArray();
                    EditorUtility.SetDirty(bc);
                }
                var broadcast = systems.systems.AddComponent<CampusRx.UI.CampusBroadcast>();
                broadcast.Configure(systems.session, bc,
                    GreyboxKit.LoadOrCreate<CampusRx.UI.HudStyle>(GreyboxKit.Root + "/Data/UI/HudStyle.asset"),
                    Object.FindAnyObjectByType<CampusRx.Quests.QuestService>(),
                    AssetDatabase.LoadAssetAtPath<CampusRx.Interactions.CanteenMenu>(GreyboxKit.Root + "/Data/Interactions/CanteenMenu.asset"));
                EditorUtility.SetDirty(broadcast);
                var weatherService = systems.systems.GetComponent<CampusRx.Weather.WeatherService>();
                if (weatherService != null) GreyboxKit.SetRef(broadcast, "weather", weatherService);
            }
            {
                // 设置 / pause menu (Esc).
                var settingsView = systems.systems.AddComponent<CampusRx.UI.SettingsView>();
                var mainCam = Camera.main != null ? Camera.main : Object.FindAnyObjectByType<Camera>();
                settingsView.Configure(systems.session,
                    GreyboxKit.LoadOrCreate<CampusRx.Core.SettingsConfig>(GreyboxKit.Root + "/Data/Core/SettingsConfig.asset"),
                    GreyboxKit.LoadOrCreate<CampusRx.UI.HudStyle>(GreyboxKit.Root + "/Data/UI/HudStyle.asset"),
                    inputActions,
                    systems.systems.GetComponent<CampusRx.MiniGames.MiniGameRunner>(),
                    mainCam);
                EditorUtility.SetDirty(settingsView);
                // 按键设置 page + keyboard / gamepad hint switching and rebound keys.
                var keysView = systems.systems.AddComponent<CampusRx.UI.KeyBindingsView>();
                keysView.Configure(GreyboxKit.LoadOrCreate<CampusRx.Core.SettingsConfig>(GreyboxKit.Root + "/Data/Core/SettingsConfig.asset"),
                    GreyboxKit.LoadOrCreate<CampusRx.UI.HudStyle>(GreyboxKit.Root + "/Data/UI/HudStyle.asset"), inputActions);
                EditorUtility.SetDirty(keysView);
                GreyboxKit.SetRef(settingsView, "keys", keysView);
                var watcher = systems.systems.AddComponent<CampusRx.Core.InputDeviceWatcher>();
                watcher.Configure(inputActions);
                EditorUtility.SetDirty(watcher);
            }
            CampusRx.Editor.Story.StorySetup.Build(systems, inputActions); // title screen + prologue: after the settings menu and WardrobeSetup
            // Banks are invisible walls; a toast explains them when the player walks up to the water.
            var shore = env.Find("Water").gameObject.AddComponent<CampusRx.Core.ShoreWarning>();
            GreyboxKit.SetRef(shore, "session", systems.session);
            {
                var so = new SerializedObject(shore);
                var pts = so.FindProperty("points");
                var starts = so.FindProperty("starts");
                pts.arraySize = water.Sum(w => w.pts.Count);
                starts.arraySize = water.Count;
                int k = 0;
                for (int i = 0; i < water.Count; i++)
                {
                    starts.GetArrayElementAtIndex(i).intValue = k;
                    foreach (var q in water[i].pts) pts.GetArrayElementAtIndex(k++).vector2Value = q;
                }
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            WildlifeBuilder.Build(systems.session, water, roads.Select(r => (r.type, r.width, r.pts)).ToList(), footprints, boundary, config.waterLevel, config.swanLake, meshes);
            ShopBuilder.WireSwans(systems.systems.GetComponent<CampusRx.Shop.ShopService>());

            {
                // Draw calls: merge each building's decorative static cubes into one mesh per material.
                var refs = MeshMerger.SceneReferences();
                int mergedCount = 0;
                foreach (Transform b in buildingsRoot)
                        mergedCount += MeshMerger.Merge(b, meshes, refs);
                // Sports ground pieces (natatorium, tennis courts, fences, stand) are hundreds of static blocks too.
                if (env.Find("SportsGround") is Transform sportsRoot)
                    foreach (Transform b in sportsRoot)
                        mergedCount += MeshMerger.Merge(b, meshes, refs);
                Debug.Log($"[Campus Rx] Merged {mergedCount} static decorative renderers in buildings.");
            }
            NightWindowsBuilder.Build(buildingsRoot, meshes);
            FacadeClutterBuilder.Build(buildingsRoot, meshes);
            CampusRx.Editor.Art.ReflectionSetup.Wire(env);
            {
                // Wall grain (detail maps) needs metre UVs on the plain-colour wall meshes.
                var detailMats = CampusRx.Editor.Art.SurfaceDetail.ApplyMaterials(CampusRx.Editor.Art.RealisticLook.Settings);
                var cubeCache = new Dictionary<(Mesh, Vector3Int), Mesh>();
                var done = new HashSet<Mesh>();
                int uvCount = 0;
                foreach (var go in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
                    uvCount += CampusRx.Editor.Art.SurfaceDetail.ApplyUVs(go.transform, detailMats, meshes, cubeCache, done);
                Debug.Log($"[Campus Rx] Wall detail: {detailMats.Count} materials, {uvCount} meshes with metre UVs ({cubeCache.Count} cube sizes).");
            }
            // Interiors and other builders may make meshes without registering them; anything not yet an
            // asset would otherwise be written inline into Campus.unity (tens of MB), so sweep them up here.
            var known = new HashSet<Mesh>(meshes);
            foreach (var go in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
            {
                foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true))
                    if (mf.sharedMesh != null && !AssetDatabase.Contains(mf.sharedMesh) && known.Add(mf.sharedMesh)) meshes.Add(mf.sharedMesh);
                foreach (var mc in go.GetComponentsInChildren<MeshCollider>(true))
                    if (mc.sharedMesh != null && !AssetDatabase.Contains(mc.sharedMesh) && known.Add(mc.sharedMesh)) meshes.Add(mc.sharedMesh);
            }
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

        /// <summary>
        /// Paved walk (a "footway" road, so grass, trees and props keep off it) from each gameplay building's door:
        /// straight out for doorPathStraight, then to the nearest point of an existing road. Skipped when that runs
        /// through water, another building or is too long / already on a road.
        /// </summary>
        static void AddDoorPaths(List<Road> roads, List<BuildingSpec> specs, OsmCampusData data, List<List<Vector2>> water, OsmCampusConfig config)
        {
            if (config.doorPathWidth <= 0f) return;
            var others = data.buildings.Select(b => ScaledFootprint(b, config)).Where(fp => !specs.Any(o => OverlapsSpec(fp, o, 1.5f))).ToList();
            AddRoadsBetween(roads, specs, others, water, config); // first, so door aprons (canteen_1's north door) end on it
            var existing = roads.ToList();
            int added = 0;
            var doors = new List<(BuildingSpec sp, Vector2 door, Vector2 fwd)>();
            foreach (var sp in specs)
            {
                Vector2 f = new Vector2(Mathf.Sin(sp.yaw * Mathf.Deg2Rad), Mathf.Cos(sp.yaw * Mathf.Deg2Rad));
                doors.Add((sp, sp.position + f * (sp.size.y * 0.5f), f));
                if (sp.sideDoor != 0) // e.g. 第一食堂's north door: its own apron out to the nearest road
                {
                    Vector2 right = new Vector2(f.y, -f.x) * sp.sideDoor;
                    doors.Add((sp, SpecPoint(sp, sp.sideDoor * sp.size.x * 0.5f, CampusGreyboxBuilder.SideDoorZ(sp.size.y)), right));
                }
            }
            foreach (var (sp, door, fwd) in doors)
            {
                bool quiet = true;
                bool Blocked(Vector2 a, Vector2 b)
                {
                    int n = Mathf.Max(2, Mathf.CeilToInt(Vector2.Distance(a, b)));
                    for (int k = 0; k <= n; k++)
                    {
                        var p = Vector2.Lerp(a, b, k / (float)n);
                        string why = water.Any(w => PolygonUtil.Contains(w, p)) ? "water"
                            : specs.FirstOrDefault(o => o != sp && InsideSpec(p, o, 0.5f))?.id
                            ?? (others.Any(o => PolygonUtil.Contains(o, p)) ? "building" : null);
                        if (why != null) { if (!quiet) Debug.Log($"[Campus Rx] Door path {sp.id} blocked by {why} at {p}"); return true; }
                    }
                    return false;
                }
                float straight = config.doorPathStraight;
                while (straight > 2.5f && Blocked(door + fwd * 0.5f, door + fwd * straight)) straight -= 1f;
                // Stop at the first road ahead (a door close to a street must not pave across it).
                for (float k = 1f; k < straight; k += 0.5f)
                    if (existing.Any(r => NearRoad(door + fwd * k, r, 0f))) { straight = Mathf.Max(1f, k); break; }
                Vector2 step = door + fwd * straight;
                float best = float.MaxValue; Vector2 target = step;
                foreach (var r in existing)
                    for (int i = 1; i < r.pts.Count; i++)
                    {
                        Vector2 a = r.pts[i - 1], b = r.pts[i], ab = b - a;
                        if (specs.Any(o => InsideSpec(a, o, 0.5f) || InsideSpec(b, o, 0.5f) || InsideSpec((a + b) * 0.5f, o, 0.5f))) continue; // hidden under a floor
                        float t = ab.sqrMagnitude > 1e-6f ? Mathf.Clamp01(Vector2.Dot(step - a, ab) / ab.sqrMagnitude) : 0f;
                        Vector2 q = a + ab * t;
                        if (Vector2.Dot(q - door, fwd) < straight * 0.6f) continue; // must lie ahead of the door, not back along the wall
                        float d = Vector2.Distance(step, q) - r.width * 0.5f;
                        if (d < best) { best = d; target = q; }
                    }
                if (best > config.doorPathMax) continue;
                var pts = new List<Vector2> { door - fwd * 0.3f, step };
                if (best > config.doorPathMin) pts.Add(target);
                quiet = false;
                if (Blocked(door + fwd * 0.5f, step)) continue;
                if (pts.Count > 2 && Blocked(step, target)) pts.RemoveAt(2); // at least the apron in front of the door
                roads.Add(new Road { type = "footway", width = config.doorPathWidth, pts = pts, doorPath = true });
                added++;
            }
            Debug.Log($"[Campus Rx] Door paths: {added} of {doors.Count} doors ({specs.Count} gameplay buildings).");
            AddLinkPaths(roads, specs, others, water, config);
        }

        /// <summary>
        /// A straight road in the gap between two parallel buildings (OsmCampusConfig.roadBetween: 第一食堂 and 第二食堂),
        /// running along their fronts' direction from behind both to past both doors, trimmed where it would hit
        /// another building or water.
        /// </summary>
        static void AddRoadsBetween(List<Road> roads, List<BuildingSpec> specs, List<List<Vector2>> others, List<List<Vector2>> water, OsmCampusConfig config)
        {
            var ids = config.roadBetween ?? new string[0];
            for (int i = 0; i + 1 < ids.Length; i += 2)
            {
                var a = specs.FirstOrDefault(x => x.id == ids[i]);
                var b = specs.FirstOrDefault(x => x.id == ids[i + 1]);
                if (a == null || b == null) continue;
                float yr = a.yaw * Mathf.Deg2Rad;
                var fwd = new Vector2(Mathf.Sin(yr), Mathf.Cos(yr));
                var side = new Vector2(Mathf.Cos(yr), -Mathf.Sin(yr));
                var n = Vector2.Dot(b.position - a.position, side) >= 0f ? side : -side;   // from a towards b, across the fronts
                // Half-extents across: a's width along its door wall, b's the same if parallel.
                Vector2 edgeA = a.position + n * (a.size.x * 0.5f), edgeB = b.position - n * (b.size.x * 0.5f);
                float gap = Vector2.Dot(edgeB - edgeA, n);
                if (gap < 3f) { Debug.LogWarning($"[Campus Rx] Road between {a.id} and {b.id}: gap only {gap:0.0} m."); continue; }
                float width = Mathf.Min(config.roadBetweenWidth, gap - 1f);
                var mid = (edgeA + edgeB) * 0.5f;
                // Along fwd: from behind the further-back building to past the further-forward door.
                float back = Mathf.Min(Vector2.Dot(a.position - mid, fwd) - a.size.y * 0.5f, Vector2.Dot(b.position - mid, fwd) - b.size.y * 0.5f) - 4f;
                float front = Mathf.Max(Vector2.Dot(a.position - mid, fwd) + a.size.y * 0.5f, Vector2.Dot(b.position - mid, fwd) + b.size.y * 0.5f) + 8f;
                bool Clear(float t)
                {
                    var q = mid + fwd * t;
                    return !water.Any(w => PolygonUtil.Contains(w, q)) && !others.Any(o => PolygonUtil.Contains(o, q))
                           && !specs.Any(o => InsideSpec(q, o, 0.3f));
                }
                float t0 = 0f, t1 = 0f;
                while (t0 > back && Clear(t0 - 1f)) t0 -= 1f;
                while (t1 < front && Clear(t1 + 1f)) t1 += 1f;
                if (t1 - t0 < 6f) { Debug.LogWarning($"[Campus Rx] Road between {a.id} and {b.id}: no clear run."); continue; }
                roads.Add(new Road { type = "service", width = width, pts = new List<Vector2> { mid + fwd * t0, mid + fwd * t1 } });
                Debug.Log($"[Campus Rx] Road between {a.id} and {b.id}: {t1 - t0:0} m long, {width:0.0} m wide (gap {gap:0.0} m).");
            }
        }

        /// <summary>Building-local point (x along the width, z towards the front) → ground plane (x = east, y = north).</summary>
        static Vector2 SpecPoint(BuildingSpec sp, float x, float z)
        {
            float yr = sp.yaw * Mathf.Deg2Rad;
            var fwd = new Vector2(Mathf.Sin(yr), Mathf.Cos(yr));
            var right = new Vector2(Mathf.Cos(yr), -Mathf.Sin(yr));
            return sp.position + right * x + fwd * z;
        }

        /// <summary>
        /// Paved walks joining pairs of gameplay doors (OsmCampusConfig.linkedDoors: 第一食堂's east door → 第二食堂):
        /// straight out of each door, then a direct line or an L-shaped route, whichever first stays clear of
        /// buildings and water.
        /// </summary>
        static void AddLinkPaths(List<Road> roads, List<BuildingSpec> specs, List<List<Vector2>> others, List<List<Vector2>> water, OsmCampusConfig config)
        {
            var ids = config.linkedDoors ?? new string[0];
            for (int i = 0; i + 1 < ids.Length; i += 2)
            {
                var a = specs.FirstOrDefault(x => x.id == ids[i]);
                var b = specs.FirstOrDefault(x => x.id == ids[i + 1]);
                if (a == null || b == null) { Debug.LogWarning($"[Campus Rx] linkedDoors: {ids[i]} / {ids[i + 1]} not found."); continue; }
                float yr = a.yaw * Mathf.Deg2Rad;
                // Start doors to try: the side door first (if any), then the front door.
                var starts = new List<(Vector2 door, Vector2 dir)>();
                if (a.sideDoor != 0)
                    starts.Add((SpecPoint(a, a.sideDoor * a.size.x * 0.5f, CampusGreyboxBuilder.SideDoorZ(a.size.y)),
                                new Vector2(Mathf.Cos(yr), -Mathf.Sin(yr)) * a.sideDoor));
                starts.Add((SpecPoint(a, 0f, a.size.y * 0.5f), new Vector2(Mathf.Sin(yr), Mathf.Cos(yr))));
                bool linked = false;
                foreach (var (aDoor, aDir) in starts)
                {
                if (linked) break;
                float yb = b.yaw * Mathf.Deg2Rad;
                var bDir = new Vector2(Mathf.Sin(yb), Mathf.Cos(yb));
                var bDoor = SpecPoint(b, 0f, b.size.y * 0.5f);
                float out_ = Mathf.Max(3f, config.doorPathStraight);
                Vector2 p0 = aDoor + aDir * out_, p1 = bDoor + bDir * out_;
                string why = null;
                bool Blocked(Vector2 u, Vector2 v)
                {
                    int n = Mathf.Max(2, Mathf.CeilToInt(Vector2.Distance(u, v)));
                    for (int k = 0; k <= n; k++)
                    {
                        var q = Vector2.Lerp(u, v, k / (float)n);
                        string w = water.Any(x => PolygonUtil.Contains(x, q)) ? "water"
                            : specs.FirstOrDefault(o => InsideSpec(q, o, 0.6f))?.id
                            ?? (others.Any(o => PolygonUtil.Contains(o, q)) ? "building" : null);
                        if (w != null) { why = $"{w} at {q}"; return true; }
                    }
                    return false;
                }
                // Out of each door only as far as the open ground allows (第一食堂's east door faces a neighbour).
                float outA = out_, outB = out_;
                while (outA > 2f && Blocked(aDoor + aDir * 0.6f, aDoor + aDir * outA)) outA -= 0.5f;
                while (outB > 2f && Blocked(bDoor + bDir * 0.6f, bDoor + bDir * outB)) outB -= 0.5f;
                p0 = aDoor + aDir * outA; p1 = bDoor + bDir * outB;
                var aSide = new Vector2(-aDir.y, aDir.x);   // along a's door wall
                // Direct, then L-shapes (world-axis corners and corners along a's walls), also from further out.
                var routes = new List<List<Vector2>>();
                foreach (float ea in new[] { 0f, 3f, 6f })
                    foreach (float eb in new[] { 0f, 6f, 12f })
                    {
                        Vector2 s0 = p0 + aDir * ea, s1 = p1 + bDir * eb;
                        var head = new List<Vector2> { p0 }; if (ea > 0f) head.Add(s0);
                        var tail = new List<Vector2>(); if (eb > 0f) tail.Add(s1); tail.Add(p1);
                        var along = s0 + aSide * Vector2.Dot(s1 - s0, aSide);
                        var across = s0 + aDir * Vector2.Dot(s1 - s0, aDir);
                        foreach (var mid in new[] { new Vector2[0], new[] { along }, new[] { across }, new[] { new Vector2(s1.x, s0.y) }, new[] { new Vector2(s0.x, s1.y) } })
                        {
                            var r = new List<Vector2>(head); r.AddRange(mid); r.AddRange(tail);
                            routes.Add(r);
                        }
                    }
                List<Vector2> chosen = null;
                foreach (var r in routes)
                {
                    bool ok = true;
                    for (int k = 1; k < r.Count && ok; k++) ok = !Blocked(r[k - 1], r[k]);
                    if (ok) { chosen = r; break; }
                }
                if (chosen == null) { Debug.LogWarning($"[Campus Rx] Link path {a.id} → {b.id}: every route from this door is blocked (last: {why})."); continue; }
                var pts = new List<Vector2> { aDoor - aDir * 0.3f };
                pts.AddRange(chosen);
                pts.Add(bDoor - bDir * 0.3f);
                roads.Add(new Road { type = "footway", width = config.doorPathWidth + 0.6f, pts = pts, doorPath = true });
                Debug.Log($"[Campus Rx] Link path {a.id} → {b.id}: {pts.Count} points, {chosen.Count - 1} legs.");
                linked = true;
                }
            }
        }

        internal static List<Vector2> ScaledFootprint(OsmBuilding b, OsmCampusConfig config)
        {
            var real = OsmCampusData.Points(b.pts);
            var c = PolygonUtil.Centroid(real);
            var fp = real.Select(p => c * config.positionScale + (p - c) * config.footprintScale).ToList();
            foreach (var trim in config.westTrims ?? new OsmCampusConfig.WestTrim[0])
            {
                if (trim.osmName != b.name || trim.metres <= 0f) continue;
                float x0 = fp.Min(p => p.x), x1 = fp.Max(p => p.x), len = x1 - x0;
                if (len <= trim.metres + 4f) continue;
                float k = (len - trim.metres) / len; // squeeze towards the east end
                fp = fp.Select(p => new Vector2(x1 - (x1 - p.x) * k, p.y)).ToList();
            }
            foreach (var shift in config.buildingShifts ?? new OsmCampusConfig.BuildingShift[0])
            {
                if (shift.osmName != b.name) continue;
                if (shift.scale > 0f && !Mathf.Approximately(shift.scale, 1f))
                {
                    var pivot = PolygonUtil.Centroid(fp);
                    fp = fp.Select(p => pivot + (p - pivot) * shift.scale).ToList();
                }
                if (shift.metres != Vector2.zero) fp = fp.Select(p => p + shift.metres).ToList();
            }
            return PolygonUtil.Clean(fp);
        }

        /// <summary>Scaled position of the landmark a place's front should face (OsmCampusConfig.placeFacing), or null.</summary>
        /// <summary>east / west / north / south (or 东西南北) → unit vector (x = east, y = north); otherwise null.</summary>
        internal static Vector2? Compass(string s)
        {
            switch ((s ?? "").Trim().ToLowerInvariant())
            {
                case "east": case "东": return Vector2.right;
                case "west": case "西": return Vector2.left;
                case "north": case "北": return Vector2.up;
                case "south": case "南": return Vector2.down;
                default: return null;
            }
        }

        static Vector2? FacingTarget(string id, OsmCampusData data, OsmCampusConfig config)
        {
            var f = config.placeFacing?.FirstOrDefault(x => x != null && x.id == id);
            if (f == null || string.IsNullOrEmpty(f.toward)) return null;
            if (Compass(f.toward) is Vector2 dir) return dir * 1e6f;   // far away in that direction
            float[] pts = data.water?.FirstOrDefault(w => w.name == f.toward)?.pts
                          ?? data.buildings?.FirstOrDefault(b => b.name == f.toward)?.pts;
            if (pts != null) return PolygonUtil.Centroid(OsmCampusData.Points(pts)) * config.positionScale;
            var gate = data.gates?.FirstOrDefault(g => g.name == f.toward);
            if (gate != null) return new Vector2(gate.x, gate.y) * config.positionScale;
            Debug.LogWarning($"[Campus Rx] placeFacing: '{f.toward}' for '{id}' not found in the OSM data.");
            return null;
        }

        static BuildingSpec MakeSpec(OsmPlaceMapping map, List<Vector2> fp, List<Road> roads, Vector2? faceToward = null)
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
                // Facing a landmark: the face pointing most towards it wins (lower = better, like a road distance).
                float d = faceToward.HasValue ? -Vector2.Dot(n, (faceToward.Value - centre).normalized)
                                              : DistanceToRoads(mid, roads, minWidth: 3f);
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

        /// <summary>
        /// Footprints scaled up to their minimum size can run into each other (the museum into the library's side):
        /// push the smaller of each overlapping pair straight away from the other until there is a gap.
        /// </summary>
        static void SeparateOverlaps(List<BuildingSpec> specs)
        {
            const float gap = 1.5f;
            for (int i = 0; i < specs.Count; i++)
                for (int j = i + 1; j < specs.Count; j++)
                {
                    var a = specs[i]; var b = specs[j];
                    if (!RectsOverlap(SpecCorners(a, -0.5f), SpecCorners(b, -0.5f))) continue; // only real overlaps
                    var small = a.size.x * a.size.y < b.size.x * b.size.y ? a : b;
                    var big = small == a ? b : a;
                    var dir = (small.position - big.position).normalized;
                    if (dir.sqrMagnitude < 0.5f) dir = Vector2.right;
                    float moved = 0f;
                    while (moved < 40f && RectsOverlap(SpecCorners(small, gap * 0.5f), SpecCorners(big, gap * 0.5f)))
                    {
                        small.position += dir * 0.5f;
                        moved += 0.5f;
                    }
                    Debug.Log($"[Campus Rx] '{small.id}' overlapped '{big.id}': moved {moved:0.0} m away.");
                }
        }

        static bool RectsOverlap(List<Vector2> p, List<Vector2> q)
        {
            foreach (var poly in new[] { p, q })
                for (int k = 0; k < poly.Count; k++)
                {
                    var e = poly[(k + 1) % poly.Count] - poly[k];
                    var axis = new Vector2(-e.y, e.x);
                    float pMin = float.MaxValue, pMax = float.MinValue, qMin = float.MaxValue, qMax = float.MinValue;
                    foreach (var v in p) { float d = Vector2.Dot(v, axis); pMin = Mathf.Min(pMin, d); pMax = Mathf.Max(pMax, d); }
                    foreach (var v in q) { float d = Vector2.Dot(v, axis); qMin = Mathf.Min(qMin, d); qMax = Mathf.Max(qMax, d); }
                    if (pMax < qMin || qMax < pMin) return false;
                }
            return true;
        }

        internal static bool InsideSpec(Vector2 p, BuildingSpec s, float margin)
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

        /// <summary>
        /// A river centre line → a water strip polygon of half-width <paramref name="half"/>: the line is resampled every 4 m,
        /// pushed out so the bank stays <paramref name="gap"/> m outside the campus boundary, smoothed, then offset both ways.
        /// </summary>
        static List<Vector2> RiverStrip(List<Vector2> line, float half, List<Vector2> boundary, float gap)
        {
            if (line.Count < 2) return null;
            var pts = new List<Vector2> { line[0] };
            for (int i = 1; i < line.Count; i++)
            {
                float len = Vector2.Distance(line[i - 1], line[i]);
                int n = Mathf.Max(1, Mathf.CeilToInt(len / 4f));
                for (int k = 1; k <= n; k++) pts.Add(Vector2.Lerp(line[i - 1], line[i], k / (float)n));
            }
            float need = half + gap;
            for (int iter = 0; iter < 3; iter++)
            {
                for (int i = 0; i < pts.Count; i++)
                {
                    var p = pts[i];
                    // nearest point on the boundary
                    Vector2 best = p; float bd = float.MaxValue;
                    for (int e = 0; e < boundary.Count; e++)
                    {
                        Vector2 a = boundary[e], b = boundary[(e + 1) % boundary.Count], ab = b - a;
                        float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude));
                        var q = a + ab * t;
                        float d = (p - q).sqrMagnitude;
                        if (d < bd) { bd = d; best = q; }
                    }
                    bool inside = PolygonUtil.Contains(boundary, p);
                    float dist = Mathf.Sqrt(bd);
                    if (!inside && dist >= need) continue;
                    var outward = (p - best).sqrMagnitude > 1e-6f ? (p - best).normalized : Vector2.zero;
                    if (inside) outward = -outward;
                    if (outward == Vector2.zero) continue;
                    pts[i] = best + outward * need;
                }
                // smooth (keep the ends)
                for (int i = 1; i < pts.Count - 1; i++) pts[i] = Vector2.Lerp(pts[i], (pts[i - 1] + pts[i + 1]) * 0.5f, 0.5f);
            }
            var left = new List<Vector2>(); var right = new List<Vector2>();
            for (int i = 0; i < pts.Count; i++)
            {
                var dir = (pts[Mathf.Min(i + 1, pts.Count - 1)] - pts[Mathf.Max(i - 1, 0)]).normalized;
                var n = new Vector2(-dir.y, dir.x);
                left.Add(pts[i] + n * half);
                right.Add(pts[i] - n * half);
            }
            right.Reverse();
            left.AddRange(right);
            return PolygonUtil.Clean(left);
        }

        static void BuildGround(Transform env, Vector2 min, Vector2 max, List<(string name, List<Vector2> pts)> water,
            OsmCampusConfig config, Mats mats, List<Mesh> meshes)
        {
            // Mesh with UVs in metres and holes where the water is (the water sits below the land).
            var mesh = WaterBuilder.GroundWithHoles(min, max, water.Select(w => w.pts).ToList(), config.groundMinCell);
            AddMeshObject(env, "Ground", mesh, mats.grey.ground, meshes, collider: true);
            var ground = env.Find("Ground");
            if (ground != null) ground.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        static void BuildAreas(Transform env, OsmCampusData data, OsmCampusConfig config, List<(string name, List<Vector2> pts)> water, Mats mats, List<Mesh> meshes)
        {
            var root = new GameObject("Areas").transform;
            root.SetParent(env);
            foreach (var group in data.areas.GroupBy(a => a.kind))
            {
                if (!AreaStyles.TryGetValue(group.Key, out var style)) continue;
                var builder = new MeshBuilder();
                foreach (var a in group)
                {
                    var poly = PolygonUtil.Clean(OsmCampusData.Points(a.pts).Select(p => p * config.positionScale).ToList());
                    // Areas overlapping a lake would cover the lowered water: skip those.
                    if (water.Any(w => PolygonUtil.Contains(w.pts, PolygonUtil.Centroid(poly)) || poly.Count(p => PolygonUtil.Contains(w.pts, p)) > poly.Count / 3)) continue;
                    // Ponds lying inside the area (botanic garden, woods): cut them out, or the area covers the water.
                    var holes = water.Where(w => w.pts.All(p => PolygonUtil.Contains(poly, p))).Select(w => w.pts).ToList();
                    if (holes.Count > 0) poly = PolygonUtil.WithHoles(poly, holes);
                    builder.AddFlatPolygon(poly, style.height);
                }
                AddMeshObject(root, $"Area_{group.Key}", builder.ToMesh($"Area_{group.Key}"), mats.areas[group.Key], meshes, collider: false);
            }
        }

        static void BuildWater(Transform env, List<(string name, List<Vector2> pts)> water, List<Road> roads,
            Dictionary<Road, List<int>> crossing, OsmCampusConfig config, Mats mats, List<Mesh> meshes)
        {
            var root = new GameObject("Water").transform;
            root.SetParent(env);
            WaterBuilder.BuildWater(root, water, config, WaterBuilder.LoadMaterials(), meshes);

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

        sealed class Span
        {
            public Road road;
            public int seg;
            public float t0, t1, w0, w1; // deck ends / water part along the segment (0..1)
        }

        /// <summary>Bridge extent for each road segment that crosses water: the water part plus a little onto each bank.</summary>
        static List<Span> FindBridgeSpans(List<Road> roads, List<(string name, List<Vector2> pts)> water, Dictionary<Road, List<int>> crossing)
        {
            var list = new List<Span>();
            foreach (var kv in crossing)
            {
                var r = kv.Key;
                foreach (int i in kv.Value)
                {
                    Vector2 a = r.pts[i - 1], b = r.pts[i];
                    float len = Vector2.Distance(a, b);
                    if (len < 0.1f) continue;
                    float w0 = 1f, w1 = 0f;
                    for (int k = 0; k <= 60; k++)
                    {
                        float t = k / 60f;
                        if (water.Any(w => PolygonUtil.Contains(w.pts, Vector2.Lerp(a, b, t)))) { w0 = Mathf.Min(w0, t); w1 = Mathf.Max(w1, t); }
                    }
                    if (w1 < w0) continue;
                    float t0 = Mathf.Max(0f, w0 - 2.5f / len), t1 = Mathf.Min(1f, w1 + 2.5f / len);
                    list.Add(new Span { road = r, seg = i, t0 = t0, t1 = t1, w0 = (w0 - t0) / (t1 - t0), w1 = (w1 - t0) / (t1 - t0) });
                }
            }
            return list;
        }

        static void BuildBridges(Transform env, List<Span> spans, OsmCampusConfig config, List<Mesh> meshes)
        {
            var root = new GameObject("Bridges").transform;
            root.SetParent(env);
            var mats = WaterBuilder.LoadMaterials();
            int count = 0;
            foreach (var sp in spans)
            {
                Vector2 a = sp.road.pts[sp.seg - 1], b = sp.road.pts[sp.seg];
                WaterBuilder.BuildBridge(root, count++, new WaterBuilder.BridgeSpan
                {
                    p0 = Vector2.Lerp(a, b, sp.t0),
                    p1 = Vector2.Lerp(a, b, sp.t1),
                    waterT0 = sp.w0,
                    waterT1 = sp.w1,
                    width = sp.road.width,
                    vehicle = !config.IsPavedRoad(sp.road.type),
                }, config, mats, RoadHeight, meshes);
            }
            Debug.Log($"[Campus Rx] Bridges: {count} (wide ones flat, narrow ones stone arches).");
        }

        static void BuildRoads(Transform env, List<Road> roads, List<BuildingSpec> specs, List<Span> spans, OsmCampusConfig config, Mats mats, List<Mesh> meshes)
        {
            var root = new GameObject("Roads").transform;
            root.SetParent(env);
            var builder = new MeshBuilder();
            float lift = 0f;
            foreach (var r in roads)
            {
                lift = Mathf.Min(lift + 0.00002f, 0.01f); // later (narrower) roads a hair higher
                builder.Submesh = config.IsPavedRoad(r.type) ? 1 : 0; // 0 asphalt, 1 stone paving
                for (int i = 1; i < r.pts.Count; i++)
                {
                    Vector2 a = r.pts[i - 1], b = r.pts[i];
                    if (specs.Any(s => InsideSpec((a + b) * 0.5f, s, -0.5f))) continue; // no road through enterable floors
                    var span = spans.FirstOrDefault(sp => sp.road == r && sp.seg == i);
                    if (span != null) // the bridge deck replaces the part over the water
                    {
                        if (span.t0 > 0.01f) builder.AddSegment(a, Vector2.Lerp(a, b, span.t0), r.width, RoadHeight + lift);
                        if (span.t1 < 0.99f) builder.AddSegment(Vector2.Lerp(a, b, span.t1), b, r.width, RoadHeight + lift);
                        continue;
                    }
                    builder.AddSegment(a, b, r.width, RoadHeight + lift);
                }
            }
            AddMeshObject(root, "Road_Surface", builder.ToMesh("Road_Surface"), new[] { mats.asphalt, mats.grey.road }, meshes, collider: false);
        }

        /// <summary>Exterior of a gameplay building: its own builder (Editor/Campus/Buildings) or the default facade shell.</summary>
        static void AddFacadeShell(Transform root, BuildingSpec spec, CampusLayout layout, Mats mats, List<Mesh> meshes)
        {
            var ctx = ExteriorContextFor(root, spec, layout, mats, meshes);
            if (!BuildingStyles.Exterior(ctx))
                BuildingStyles.DefaultFacadeShell(ctx);
        }

        static ExteriorContext ExteriorContextFor(Transform root, BuildingSpec spec, CampusLayout layout, Mats mats, List<Mesh> meshes)
        {
            var kindColor = mats.grey.buildings[spec.kind].GetColor("_BaseColor");
            return new ExteriorContext
            {
                root = root, spec = spec, storeyHeight = layout.floorHeight, wallThickness = layout.wallThickness, meshes = meshes,
                kindMaterial = mats.grey.buildings[spec.kind], roof = mats.roof, interiorFloor = mats.grey.interiorFloor,
                facade = spec.kind == BuildingKind.Dorm ? mats.apartments
                    : FacadeTextures.Material($"M_Facade_{spec.kind}", Color.Lerp(kindColor, Color.white, 0.45f)),
            };
        }

        /// <summary>For previews: one gameplay building with its exterior, outside the campus build.</summary>
        internal static Transform BuildSingleBuilding(Transform parent, CampusLayout layout, BuildingSpec spec, List<Mesh> meshes)
        {
            var mats = LoadMats();
            var root = CampusGreyboxBuilder.BuildBuilding(parent, layout, spec, mats.grey);
            AddFacadeShell(root, spec, layout, mats, meshes);
            return root;
        }

        static void BuildExtrusion(Transform parent, OsmBuilding b, List<Vector2> fp, OsmCampusConfig config, Mats mats, List<Mesh> meshes)
        {
            int levels = b.levels > 0 ? b.levels
                : b.type == "apartments" ? config.defaultLevels.x
                : b.type == "university" ? config.defaultLevels.y : config.defaultLevels.z;
            if (b.name.Contains("号楼") && b.levels <= 0) levels = config.defaultLevels.x; // 文X苑 dorms tagged university
            if (b.name.Contains("温室") || b.name.Contains("管理用房") || b.name.Contains("库房")) levels = 1;
            if (b.name.Contains("教学楼")) levels = config.teachingLevels;
            float h = levels * config.floorHeight;
            var builder = new MeshBuilder();
            builder.AddExtrusion(fp, h);
            string label = string.IsNullOrEmpty(b.name) ? $"Building_{b.osmId}" : b.name;
            bool dorm = b.name.Contains("号楼") || b.type == "apartments";
            // University blocks in a few greys (light stone / mid / dark), picked per building so the rows read varied.
            int idHash = 0;
            foreach (char ch in b.osmId ?? "") idHash = idHash * 31 + ch;
            idHash &= 0x7fffffff;
            int tone = idHash % 7 % mats.universityTones.Length;
            var mat = dorm ? mats.apartments : b.type == "university" ? mats.universityTones[tone] : mats.other;
            // 教学楼 B–E: the A block's brick-and-window skin plus its letter panel and balcony strip (TeachingBlocks).
            bool teaching = b.name.Contains("教学楼");
            if (teaching)
                mat = TeachingTextures.Textured("M_Teach_FacadeWindow", "T_Teach_FacadeWindow", TeachingTextures.Window, new Vector2(1f / TeachingTextures.BayWidth, 1f / TeachingTextures.Storey));
            AddMeshObject(parent, label, builder.ToMesh(label), new[] { mat, mats.roof }, meshes, collider: true);
            if (levels >= 2) AddRoofDetails(parent, label, fp, h, mats, meshes, idHash);
            if (teaching) TeachingBlocks.Dress(parent, label, fp, levels, config.floorHeight, TeachingBlocks.LetterOf(b.name), meshes);
            else if (levels >= 2) AddFacadeTrim(parent, label, fp, levels, config.floorHeight, dorm, meshes, idHash);
        }

        /// <summary>
        /// Breaks up the plain extrusions: a dark stone plinth (勒脚) round the ground floor, a projecting cornice
        /// under the parapet and, on about half the blocks (all dorms), a light band at every floor slab.
        /// </summary>
        static void AddFacadeTrim(Transform parent, string label, List<Vector2> fp, int levels, float floorHeight, bool dorm, List<Mesh> meshes, int seed)
        {
            var plinth = new MeshBuilder();
            var bands = new MeshBuilder();
            float sign = PolygonUtil.SignedArea(fp) >= 0f ? 1f : -1f;
            bool banded = dorm || seed % 2 == 0;
            float h = levels * floorHeight;
            for (int i = 0; i < fp.Count; i++)
            {
                Vector2 a = fp[i], b = fp[(i + 1) % fp.Count];
                float len = Vector2.Distance(a, b);
                if (len < 0.6f) continue;
                Vector2 m = (a + b) * 0.5f, d = (b - a) / len, n = new Vector2(d.y, -d.x) * sign; // outward
                var rot = Quaternion.LookRotation(new Vector3(d.x, 0f, d.y));
                Vector3 At(float outward, float y) => new Vector3(m.x + n.x * outward, y, m.y + n.y * outward);
                plinth.AddOrientedBox(At(0.06f, 0.45f), new Vector3(0.16f, 0.9f, len + 0.16f), rot);
                bands.AddOrientedBox(At(0.10f, h - 0.25f), new Vector3(0.24f, 0.3f, len + 0.24f), rot); // cornice
                if (banded)
                    for (int k = 1; k < levels; k++)
                        bands.AddOrientedBox(At(0.06f, k * floorHeight), new Vector3(0.14f, 0.16f, len + 0.14f), rot);
            }
            var plinthMat = GreyboxKit.LoadOrCreateMaterial("M_Facade_Plinth", new Color(0.36f, 0.36f, 0.35f));
            var bandMat = GreyboxKit.LoadOrCreateMaterial("M_Facade_Band", new Color(0.86f, 0.85f, 0.82f));
            AddMeshObject(parent, label + "_Plinth", plinth.ToMesh(label + "_Plinth"), plinthMat, meshes, collider: false);
            AddMeshObject(parent, label + "_Bands", bands.ToMesh(label + "_Bands"), bandMat, meshes, collider: false);
        }

        /// <summary>Parapet along every roof edge and one or two stair / machine houses (屋顶楼梯间) on big roofs.</summary>
        static void AddRoofDetails(Transform parent, string label, List<Vector2> fp, float h, Mats mats, List<Mesh> meshes, int seed)
        {
            var mb = new MeshBuilder();
            for (int i = 0; i < fp.Count; i++)
            {
                Vector2 a = fp[i], b = fp[(i + 1) % fp.Count];
                float len = Vector2.Distance(a, b);
                if (len < 0.2f) continue;
                Vector2 m = (a + b) * 0.5f, d = (b - a) / len;
                mb.AddOrientedBox(new Vector3(m.x, h + 0.45f, m.y), new Vector3(0.3f, 0.9f, len + 0.3f), Quaternion.LookRotation(new Vector3(d.x, 0f, d.y)));
            }
            float area = Mathf.Abs(PolygonUtil.SignedArea(fp));
            if (area > 250f)
            {
                var c = PolygonUtil.Centroid(fp);
                var rng = new System.Random(seed);
                int houses = area > 900f ? 2 : 1;
                for (int k = 0; k < houses; k++)
                {
                    var p = c + new Vector2((float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f) * Mathf.Sqrt(area) * 0.35f;
                    if (!PolygonUtil.Contains(fp, p) || PolygonUtil.DistanceToOutline(fp, p) < 3f) p = c;
                    if (!PolygonUtil.Contains(fp, p)) continue;
                    var size = new Vector3(3.5f + (float)rng.NextDouble() * 3f, 3.2f, 3f + (float)rng.NextDouble() * 2f);
                    mb.AddBox(new Vector3(p.x, h + size.y * 0.5f, p.y), size);
                }
            }
            AddMeshObject(parent, label + "_Roof", mb.ToMesh(label + "_Roof"), mats.roofParts, meshes, collider: false);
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
                bool isMain = g.kind == "main";
                MainGate.Build(root, width, isMain, mats.grey.gate);
                if (isMain || main == null) main = root;
            }
            return main;
        }

        static Vector2 ClosestOnSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float t = ab.sqrMagnitude < 1e-6f ? 0f : Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            return a + ab * t;
        }

        static void BuildBoundary(Transform env, List<Vector2> boundary, OsmCampusConfig config, List<Vector2> gates, List<Mesh> meshes)
        {
            var root = new GameObject("Boundary").transform;
            root.SetParent(env);
            float gap = MainGate.OpeningHalfWidth; // see-through opening at a gate (still blocks the player)
            float h = config.boundaryWallHeight;
            var visible = new List<(Vector2 a, Vector2 b)>();
            // Invisible collider walls all round (gates included); the look is the stone-and-iron fence below.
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
                Wall(root, $"Wall_{i}", a, b, h, 0.3f, null);
                if (cut0 < 0f) { visible.Add((a, b)); continue; }
                if (cut0 > 0.3f) visible.Add((a, a + dir * cut0));
                if (len - cut1 > 0.3f) visible.Add((a + dir * cut1, b));
            }
            BoundaryFence.Build(root, visible, h * 0.92f, meshes);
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
            foreach (var r in roads.Where(r => !r.doorPath && treeRoads.Contains(r.type)))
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

            // Around buildings: lawn trees a few metres out from each wall (after roads and woods, so those keep priority).
            if (config.buildingTreeChance > 0f)
                foreach (var f in footprints)
                {
                    if (f.Count < 3) continue;
                    float sign = PolygonUtil.SignedArea(f) > 0f ? 1f : -1f; // outward normal side
                    for (int i = 0; i < f.Count; i++)
                    {
                        Vector2 a = f[i], b = f[(i + 1) % f.Count];
                        float len = Vector2.Distance(a, b);
                        if (len < config.buildingTreeSpacing * 0.6f) continue;
                        Vector2 dir = (b - a) / len, outward = new Vector2(dir.y, -dir.x) * sign;
                        for (float s2 = config.buildingTreeSpacing * 0.5f; s2 < len; s2 += config.buildingTreeSpacing)
                            if (rng.NextDouble() < config.buildingTreeChance)
                                candidates.Add(a + dir * s2 + outward * (config.buildingTreeOffset + (float)rng.NextDouble() * 2.5f));
                    }
                }

            // Open lawns: a sparse jittered grid, off sports / parking areas and clear of gameplay doors (event props go there).
            if (config.lawnTreeChance > 0f && boundary.Count > 2)
            {
                var noTrees = data.areas.Where(a => a.kind == "pitch" || a.kind == "stadium" || a.kind == "parking" || a.kind == "pool")
                    .Select(a => OsmCampusData.Points(a.pts).Select(q => q * config.positionScale).ToList()).ToList();
                float bx0 = boundary.Min(q => q.x), bx1 = boundary.Max(q => q.x), by0 = boundary.Min(q => q.y), by1 = boundary.Max(q => q.y);
                float clear2 = config.lawnTreeDoorClear * config.lawnTreeDoorClear;
                for (float gx = bx0; gx <= bx1; gx += config.lawnTreeGrid)
                    for (float gy = by0; gy <= by1; gy += config.lawnTreeGrid)
                    {
                        if (rng.NextDouble() >= config.lawnTreeChance) continue;
                        var p = new Vector2(gx + ((float)rng.NextDouble() - 0.5f) * config.lawnTreeGrid * 0.8f, gy + ((float)rng.NextDouble() - 0.5f) * config.lawnTreeGrid * 0.8f);
                        if (doors.Any(d => (d - p).sqrMagnitude < clear2)) continue;
                        if (noTrees.Any(a => PolygonUtil.Contains(a, p) || PolygonUtil.DistanceToOutline(a, p) < 3f)) continue;
                        if ((p - cherryC).sqrMagnitude <= (cherryR + 4f) * (cherryR + 4f)) continue;
                        candidates.Add(p);
                    }
            }

            // Spatial hash of accepted trees for spacing.
            var cells = new Dictionary<Vector2Int, List<Vector2>>();
            Vector2Int Cell(Vector2 p) => new Vector2Int(Mathf.FloorToInt(p.x / 4f), Mathf.FloorToInt(p.y / 4f));
            // Canteen porticos / galleries stick out past the spec box in front (第二食堂's is 7.6 m deep): no trees under them.
            var porticos = specs.Where(sp => sp.kind == BuildingKind.Canteen).Select(sp =>
            {
                float hx = sp.size.x * 0.5f + 0.5f, z0 = sp.size.y * 0.5f, z1 = z0 + 8.5f;
                return new List<Vector2> { SpecPoint(sp, -hx, z0), SpecPoint(sp, hx, z0), SpecPoint(sp, hx, z1), SpecPoint(sp, -hx, z1) };
            }).ToList();
            var accepted = new List<Vector2>();
            foreach (var p in candidates)
            {
                if (accepted.Count >= config.maxTrees) break;
                if (porticos.Any(f => PolygonUtil.Contains(f, p) || PolygonUtil.DistanceToOutline(f, p) < 1.5f)) continue;
                if (!PolygonUtil.Contains(boundary, p) || PolygonUtil.DistanceToOutline(boundary, p) < 2f) continue;
                if (water.Any(w => PolygonUtil.Contains(w.pts, p) || PolygonUtil.DistanceToOutline(w.pts, p) < 1.5f)) continue;
                if (footprints.Any(f => PolygonUtil.Contains(f, p) || PolygonUtil.DistanceToOutline(f, p) < config.treeClearance)) continue;
                if (roads.Any(r => NearRoad(p, r, 1.0f))) continue;
                if (doors.Any(d => (d - p).sqrMagnitude < 36f)) continue; // keep doorways clear
                if (propSpots.Any(q => (q - p).sqrMagnitude < 6.25f)) continue;
                if (gateSpots.Any(g => (g - p).sqrMagnitude < MainGate.TreeClearRadius * MainGate.TreeClearRadius)) continue; // open forecourt at each gate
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
            var tm = TreeKit.LoadMaterials();
            int cards = Mathf.Max(8, config.leafCardsPerCrown);
            float cardSize = config.leafCardSize;
            foreach (var chunk in accepted.GroupBy(p => new Vector2Int(Mathf.FloorToInt(p.x / 80f), Mathf.FloorToInt(p.y / 80f))))
            {
                var trunks = new MeshBuilder();
                var canopies = new MeshBuilder();   // 梧桐 / 香樟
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
                    Vector3 at = new Vector3(p.x, 0f, p.y);
                    if (cherry) // wide, low crown on a short leaning trunk
                    {
                        var crown = at + Vector3.up * 3.0f * scale;
                        AddTrunk(trunks, rng, at, crown, 0.17f * scale, 4, 2.0f * scale);
                        AddCrown(config.cherryBloom ? cherries : canopies, rng, crown, new Vector3(2.9f, 1.35f, 2.9f) * scale, cards, cardSize * scale);
                    }
                    else if (willow) // round head with long curtains of hanging twigs
                    {
                        var crown = at + Vector3.up * 4.2f * scale;
                        AddTrunk(trunks, rng, at, crown, 0.2f * scale, 4, 1.6f * scale);
                        AddCrown(willows, rng, crown, new Vector3(2.2f, 1.3f, 2.2f) * scale, cards / 2, cardSize * scale);
                        AddHangingCards(willows, rng, crown, 2.1f * scale, 3.4f * scale, cards / 2, cardSize * scale);
                    }
                    else if (roll < config.cedarShare) // tall cone of drooping needle sprays
                    {
                        float h = 8.0f * scale;
                        AddTrunk(trunks, rng, at, at + Vector3.up * h * 0.9f, 0.2f * scale, 0, 0f);
                        AddConeCrown(cedars, rng, at + Vector3.up * 0.8f * scale, h, 2.6f * scale, cards * 2, cardSize * 1.05f * scale);
                    }
                    else if (roll < config.cedarShare + config.osmanthusShare) // dense rounded shrub-tree
                    {
                        var crown = at + Vector3.up * 2.8f * scale;
                        AddTrunk(trunks, rng, at, crown, 0.13f * scale, 3, 1.0f * scale);
                        AddCrown(osmanthus, rng, crown, new Vector3(1.9f, 1.7f, 1.9f) * scale, cards, cardSize * 0.85f * scale);
                    }
                    else // tall shade tree with a few lobes
                    {
                        var crown = at + Vector3.up * 4.6f * scale;
                        AddTrunk(trunks, rng, at, crown, 0.22f * scale, 4, 1.9f * scale);
                        AddCrown(canopies, rng, crown, new Vector3(2.5f, 2.0f, 2.5f) * scale, cards, cardSize * scale);
                    }
                    var col = new GameObject("Trunk").AddComponent<BoxCollider>();
                    col.transform.SetParent(colliders);
                    col.transform.position = new Vector3(p.x, 1.4f, p.y);
                    col.size = new Vector3(0.5f, 2.8f, 0.5f);
                    col.gameObject.isStatic = true;
                }
                string key = $"{chunk.Key.x}_{chunk.Key.y}";
                AddMeshObject(root, $"Trunks_{key}", trunks.ToMesh($"Trunks_{key}"), tm.bark, meshes, collider: false);
                AddFoliage(root, $"Canopies_{key}", canopies, tm.broad, meshes);
                AddFoliage(root, $"Cherry_Canopies_{key}", cherries, tm.blossom, meshes);
                AddFoliage(root, $"Cedar_Canopies_{key}", cedars, tm.cedar, meshes);
                AddFoliage(root, $"Osmanthus_Canopies_{key}", osmanthus, tm.osmanthus, meshes);
                AddFoliage(root, $"Willow_Canopies_{key}", willows, tm.willow, meshes);
            }
            Debug.Log($"[Campus Rx] Trees: {accepted.Count} placed from {candidates.Count} candidates.");
        }

        /// <summary>A rounded crown made of one big top blob and smaller side blobs (梧桐/樱花 in the sheet).</summary>
        static float Rnd(System.Random rng, float a, float b) => a + (b - a) * (float)rng.NextDouble();

        static Vector3 InUnitSphere(System.Random rng)
        {
            while (true)
            {
                var v = new Vector3(Rnd(rng, -1f, 1f), Rnd(rng, -1f, 1f), Rnd(rng, -1f, 1f));
                if (v.sqrMagnitude <= 1f) return v;
            }
        }

        /// <summary>Foliage: alpha-cut cards cast shadows (cut-out) but are not walkable.</summary>
        static void AddFoliage(Transform root, string name, MeshBuilder mb, Material mat, List<Mesh> meshes)
        {
            AddMeshObject(root, name, mb.ToMesh(name), mat, meshes, collider: false);
            var go = root.Find(name);
            if (go != null) go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.On;
        }

        /// <summary>Slightly leaning tapered trunk up to the crown, plus a few branches fanning into it.</summary>
        internal static void AddTrunk(MeshBuilder mb, System.Random rng, Vector3 foot, Vector3 crown, float radius, int branches, float branchLen)
        {
            var lean = new Vector3(Rnd(rng, -0.25f, 0.25f), 0f, Rnd(rng, -0.25f, 0.25f));
            var top = crown + lean - Vector3.up * 0.3f;
            mb.AddTaperedCylinder(foot + Vector3.down * 0.05f, top, radius * 1.25f, radius * 0.6f);
            for (int i = 0; i < branches; i++)
            {
                float a = (i * 360f / branches + Rnd(rng, -25f, 25f)) * Mathf.Deg2Rad;
                var start = Vector3.Lerp(foot, top, Rnd(rng, 0.7f, 0.95f));
                var end = start + new Vector3(Mathf.Cos(a), Rnd(rng, 0.7f, 1.2f), Mathf.Sin(a)).normalized * branchLen;
                mb.AddTaperedCylinder(start, end, radius * 0.45f, radius * 0.15f, 5);
            }
        }

        /// <summary>Cards scattered through an ellipsoid crown; normals point out of the crown (soft volume shading).</summary>
        internal static void AddCrown(MeshBuilder mb, System.Random rng, Vector3 centre, Vector3 radii, int cards, float cardSize)
        {
            for (int i = 0; i < cards; i++)
            {
                var u = InUnitSphere(rng);
                u = u.normalized * Mathf.Pow(u.magnitude, 0.5f); // bias towards the surface so the outline reads full
                var pos = centre + Vector3.Scale(u, radii);
                var outward = (Vector3.Scale(u, new Vector3(1f / radii.x, 1f / radii.y, 1f / radii.z)).normalized + Vector3.up * 0.35f).normalized;
                AddRandomCard(mb, rng, pos, outward, cardSize);
            }
        }

        /// <summary>Cards stacked in a cone (cedar): wide at the bottom, narrowing to the tip, facing outwards.</summary>
        static void AddConeCrown(MeshBuilder mb, System.Random rng, Vector3 baseCentre, float height, float radius, int cards, float cardSize)
        {
            for (int i = 0; i < cards; i++)
            {
                float t = Mathf.Pow(Rnd(rng, 0f, 1f), 0.8f);
                float r = radius * (1f - t) * Rnd(rng, 0.55f, 1f);
                float a = Rnd(rng, 0f, Mathf.PI * 2f);
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                var pos = baseCentre + Vector3.up * t * height + dir * r;
                var outward = (dir + Vector3.up * 0.4f).normalized;
                AddRandomCard(mb, rng, pos, outward, cardSize * Mathf.Lerp(1.1f, 0.55f, t));
            }
        }

        /// <summary>Vertical cards hanging from the crown rim (willow curtains). The texture's stems start at its top edge.</summary>
        static void AddHangingCards(MeshBuilder mb, System.Random rng, Vector3 crown, float radius, float length, int cards, float width)
        {
            for (int i = 0; i < cards; i++)
            {
                float a = Rnd(rng, 0f, Mathf.PI * 2f);
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                float r = radius * Rnd(rng, 0.6f, 1.05f);
                float len = length * Rnd(rng, 0.7f, 1.1f);
                var top = crown + dir * r + Vector3.up * Rnd(rng, -0.2f, 0.4f);
                var tangent = Vector3.Cross(Vector3.up, dir);
                var right = Vector3.Slerp(tangent, dir, Rnd(rng, 0f, 0.5f)).normalized;
                mb.AddCard(top + Vector3.down * len * 0.5f, right * width * 0.5f, Vector3.up * len * 0.5f, (dir + Vector3.up * 0.2f).normalized, rng.Next(2) == 0);
            }
        }

        static void AddRandomCard(MeshBuilder mb, System.Random rng, Vector3 pos, Vector3 outward, float size)
        {
            // Card faces somewhere between "out of the crown" and a random direction; random spin about its normal.
            var n = Vector3.Slerp(outward, InUnitSphere(rng).normalized, 0.5f).normalized;
            if (n.sqrMagnitude < 0.5f) n = outward;
            var t = Vector3.Cross(n, Mathf.Abs(n.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
            var b = Vector3.Cross(n, t);
            float spin = Rnd(rng, 0f, Mathf.PI * 2f);
            var right = (t * Mathf.Cos(spin) + b * Mathf.Sin(spin)) * size * 0.5f;
            var up = (-t * Mathf.Sin(spin) + b * Mathf.Cos(spin)) * size * 0.5f;
            float k = Rnd(rng, 0.8f, 1.2f);
            mb.AddCard(pos, right * k, up * k, outward, rng.Next(2) == 0);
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
        internal static void Wall(Transform parent, string name, Vector2 a, Vector2 b, float height, float thickness, Material mat)
        {
            Vector2 d = b - a;
            if (d.magnitude < 0.05f) return;
            Vector2 mid = (a + b) * 0.5f;
            var go = GreyboxKit.Block(parent, name, new Vector3(mid.x, height * 0.5f, mid.y), new Vector3(thickness, height, d.magnitude + thickness), mat);
            go.transform.rotation = Quaternion.Euler(0f, Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg, 0f);
            if (mat == null)
                Object.DestroyImmediate(go.GetComponent<Renderer>());
        }

        internal static void AddMeshObject(Transform parent, string name, Mesh mesh, Material mat, List<Mesh> meshes, bool collider) =>
            AddMeshObject(parent, name, mesh, new[] { mat }, meshes, collider);

        internal static void AddMeshObject(Transform parent, string name, Mesh mesh, Material[] mats, List<Mesh> meshes, bool collider)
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
                asphalt = GreyboxKit.LoadOrCreateMaterial("M_Road_Asphalt", new Color(0.45f, 0.45f, 0.45f)),
                roofParts = GreyboxKit.LoadOrCreateMaterial("M_Roof_Parts", new Color(0.70f, 0.70f, 0.68f)),
                areas = new Dictionary<string, Material>(),
            };
            m.universityTones = new[]
            {
                m.university,
                FacadeTextures.Material("M_Facade_University_Light", new Color(0.78f, 0.78f, 0.76f)),
                FacadeTextures.Material("M_Facade_University_Dark", new Color(0.52f, 0.53f, 0.54f)),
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
