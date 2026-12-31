using System;
using UnityEngine;

namespace CampusRx.Editor.Campus
{
    /// <summary>Which OSM building becomes which gameplay place.</summary>
    [Serializable]
    public sealed class OsmPlaceMapping
    {
        public string id;
        [Tooltip("Exact OSM name of the building (see Data/Campus/CampusOsm.json).")]
        public string osmName;
        public BuildingKind kind;
        [Min(1)] public int floors = 4;
        public bool enterable;
        [Tooltip("Smallest footprint (width along the door wall x depth) so the interior props fit, metres.")]
        public Vector2 minSize = new Vector2(12f, 10f);

        public OsmPlaceMapping(string id, string osmName, BuildingKind kind, int floors, bool enterable, Vector2 minSize)
        {
            this.id = id; this.osmName = osmName; this.kind = kind; this.floors = floors; this.enterable = enterable; this.minSize = minSize;
        }
    }

    [Serializable]
    public sealed class PlaceFacing
    {
        public string id;
        [Tooltip("OSM name of a lake, building or gate the front door should face (the box face pointing most towards it), or a compass direction: east / west / north / south.")]
        public string toward;
        [Tooltip("Optional compass direction (east / west / north / south) of a second, side door.")]
        public string sideDoor;
        [Tooltip("A compass 'toward' always squares the building to that direction (parallel neighbours). With this: also turn it so its long side is the front, squarely facing that way (the footprint turns away from the OSM outline if needed). 第二食堂's long colonnade faces east (Reference/2食堂5.jpeg).")]
        public bool longSideFront;
        [Tooltip("With a compass 'toward': the short side is the front (the building runs away from it, like both canteens running west from their east doors).")]
        public bool shortSideFront;
        public PlaceFacing(string id, string toward, string sideDoor = null, bool longSideFront = false, bool shortSideFront = false)
        { this.id = id; this.toward = toward; this.sideDoor = sideDoor; this.longSideFront = longSideFront; this.shortSideFront = shortSideFront; }
    }

    [Serializable]
    public sealed class RoadWidth
    {
        public string highway;
        [Min(0.5f)] public float width;
        public RoadWidth(string highway, float width) { this.highway = highway; this.width = width; }
    }

    /// <summary>
    /// Settings for Campus Rx > Stage 1 > Build Campus From OSM.
    /// The real campus is ~1.3 x 1.7 km; positions are compressed by <see cref="positionScale"/> so
    /// dorm -> teaching stays a 60-90 s walk (DESIGN.md), footprints a little less so buildings keep their bulk.
    /// </summary>
    [CreateAssetMenu(fileName = "OsmCampusConfig", menuName = "Campus Rx/OSM Campus Config")]
    public sealed class OsmCampusConfig : ScriptableObject
    {
        public TextAsset osmJson;

        [Header("Scale")]
        [Tooltip("Real metres -> game metres for positions and roads.")]
        [Range(0.2f, 1f)] public float positionScale = 0.42f;
        [Tooltip("Real metres -> game metres for building footprints (around each building's centre).")]
        [Range(0.2f, 1f)] public float footprintScale = 0.5f;
        [Min(2f)] public float floorHeight = 3.0f;
        [Tooltip("Levels used when OSM has none: apartments, university, other.")]
        public Vector3Int defaultLevels = new Vector3Int(5, 5, 3);
        [Tooltip("Storeys of every 教学楼 (A–E).")]
        [Min(1)] public int teachingLevels = 5;

        [Header("Roads (width in game metres)")]
        public RoadWidth[] roadWidths =
        {
            new RoadWidth("tertiary", 8f), new RoadWidth("secondary", 9f), new RoadWidth("unclassified", 6.5f),
            new RoadWidth("residential", 5.5f), new RoadWidth("living_street", 5f), new RoadWidth("service", 4f),
            new RoadWidth("pedestrian", 5f), new RoadWidth("track", 3f), new RoadWidth("footway", 2.5f),
            new RoadWidth("cycleway", 2.5f), new RoadWidth("path", 2f), new RoadWidth("steps", 2.5f),
        };

        [Tooltip("Road types surfaced with stone paving (人行道 / 广场铺地); every other type is asphalt.")]
        public string[] pavedRoadTypes = { "footway", "path", "pedestrian", "steps", "cycleway" };

        [Header("Water (below the land) and stone arch bridges")]
        [Tooltip("Water surface height (land is 0).")]
        public float waterLevel = -0.5f;

        [Header("Gymnasium")]
        [Tooltip("Game-space point (x east, y north) the 体育馆 entrance faces: the athletics field to its east.")]
        public Vector2 gymFaceToward = new Vector2(54f, -250f);

        [Header("Ponds missing from OSM (from Reference/完整地图.jpg)")]
        [Tooltip("Extra ellipse ponds in game metres (x = east, y = north, same frame as the scaled OSM data). A pond that would touch a road is skipped (no accidental bridges) and logged.")]
        public ExtraPond[] extraPonds =
        {
            new ExtraPond { name = "北园窄池", centre = new Vector2(-13f, 293f), size = new Vector2(30f, 12f), angle = -15f },
            new ExtraPond { name = "实验楼东北池", centre = new Vector2(-73f, 232f), size = new Vector2(28f, 14f), angle = 0f },
            new ExtraPond { name = "实验楼西北池", centre = new Vector2(-135f, 224f), size = new Vector2(18f, 11f), angle = 8f },
            new ExtraPond { name = "环岛圆池", centre = new Vector2(93f, 173f), size = new Vector2(16f, 16f), angle = 0f },
        };
        [System.Serializable]
        public struct ExtraPond
        {
            public string name; public Vector2 centre; public Vector2 size;
            [Tooltip("Degrees, anticlockwise from east.")] public float angle;
        }

        [Header("Rivers outside the wall (CampusOsm.json rivers: 解溪河 / 前进河)")]
        public bool rivers = true;
        [Tooltip("Width of the river strip in game metres.")]
        [Min(1f)] public float riverWidth = 8f;
        [Tooltip("Minimum gap between the river bank and the campus boundary wall (m).")]
        [Min(0f)] public float riverWallGap = 2.5f;
        [Min(0.2f)] public float waterDepth = 1.2f;
        [Tooltip("Granite coping along the shore (covers the ground mesh steps).")]
        [Min(0.1f)] public float bankCopingWidth = 0.5f;
        public float bankCopingHeight = 0.06f;
        [Tooltip("Smallest ground cell near the shore (smaller = cleaner shoreline, more triangles).")]
        [Min(0.1f)] public float groundMinCell = 0.5f;
        [Min(0f)] public float bridgeRiseFootway = 2.3f;
        [Min(0f)] public float bridgeRiseRoad = 0.8f;
        [Tooltip("Paths at least this wide get a flat beam bridge on piers (平桥, like the teaching-axis bridge); narrower ones a stone arch.")]
        [Min(1f)] public float flatBridgeMinWidth = 4.5f;
        [Min(0.1f)] public float bridgeDeckThickness = 0.45f;
        [Min(0.5f)] public float bridgePostSpacing = 1.5f;
        [Min(0.3f)] public float bridgeRailHeight = 0.85f;

        [Header("Lakeside pergola (廊架 + 亲水平台) on the swan lake, on the shore across the water from this building")]
        public string pergolaFacingBuilding = "library";
        [Min(2f)] public float pergolaLength = 14f;
        [Min(1f)] public float pergolaPlatformDepth = 5f;
        [Min(1f)] public float pergolaWidth = 4f;
        [Min(2f)] public float pergolaHeight = 4.2f;
        [Min(1.2f)] public float pergolaSpacing = 2.4f;

        [Header("Club stage (社团舞台: music club + dubbing mic), on open ground near this building")]
        [Tooltip("Tried in order until one has a free spot.")]
        public string[] clubStageNearBuildings = { "canteen_1", "canteen_2", "library", "teaching", "dorm_a" };
        public Vector2 clubStageSize = new Vector2(10f, 5.5f);
        [Tooltip("Search radius range around the building's door for a free spot.")]
        public Vector2 clubStageDistance = new Vector2(12f, 90f);
        [Tooltip("Clear ground needed around the stage (audience space in front), metres.")]
        [Min(0f)] public float clubStageClearance = 4f;

        [Header("Water, walls, trees")]
        [Min(0.5f)] public float bankWallHeight = 2.6f;
        [Min(1f)] public float boundaryWallHeight = 2.4f;
        [Min(3f)] public float treeSpacing = 9f;
        [Tooltip("Leaf cards per tree crown (more = fuller crowns, more triangles).")]
        [Range(8, 120)] public int leafCardsPerCrown = 64;
        [Tooltip("Size of one leaf card in metres (before the per-tree scale).")]
        [Min(0.3f)] public float leafCardSize = 1.5f;
        [Min(0f)] public float treeClearance = 2.5f;
        [Tooltip("One tree per this many square metres inside wood / scrub areas.")]
        [Min(10f)] public float woodAreaPerTree = 90f;
        [Min(0)] public int maxTrees = 1100;
        [Tooltip("Trees closer than this to a lake/river edge become weeping willows (垂柳).")]
        [Min(0)] public float willowWaterDistance = 7f;
        [Tooltip("Share of ordinary trees drawn as cedars (雪松) and osmanthus (桂花); the rest are plane/camphor clusters.")]
        [Range(0, 1)] public float cedarShare = 0.12f;
        [Range(0, 1)] public float osmanthusShare = 0.18f;
        [Tooltip("Trees planted around buildings (the real campus is very green between blocks): spacing along each wall, distance out from it, chance per spot.")]
        [Min(4f)] public float buildingTreeSpacing = 10f;
        [Min(2f)] public float buildingTreeOffset = 5f;
        [Range(0, 1)] public float buildingTreeChance = 0.6f;
        [Tooltip("Open-lawn scatter: grid spacing and chance per cell (kept off pitches / parking, and lawnTreeDoorClear from gameplay doors where event props go).")]
        [Min(6f)] public float lawnTreeGrid = 13f;
        [Range(0, 1)] public float lawnTreeChance = 0.45f;
        [Min(0f)] public float lawnTreeDoorClear = 22f;

        [Header("Door paths (paved walk from each gameplay door to the nearest road)")]
        [Min(0f)] public float doorPathWidth = 2.6f;
        [Tooltip("Straight out of the door first, then to the nearest road point.")]
        [Min(0f)] public float doorPathStraight = 6f;
        [Tooltip("No path when the nearest road is further than this (m) or closer than doorPathMin.")]
        [Min(0f)] public float doorPathMax = 45f;
        [Min(0f)] public float doorPathMin = 1.2f;

        [Header("Street props (lamps, benches, bins, vending machines)")]
        [Min(4f)] public float lampSpacing = 26f;
        [Tooltip("Only roads at least this wide (game metres) get lamps.")]
        [Min(0f)] public float lampMinRoadWidth = 3f;
        [Min(0)] public int maxLamps = 320;
        [Tooltip("Spacing of benches along lake and river shores, game metres.")]
        [Min(4f)] public float benchSpacing = 28f;
        [Min(0)] public int maxBenches = 90;
        [Tooltip("Parked bikes beside each dorm door.")]
        [Min(0)] public int bikesPerDorm = 6;
        [Tooltip("Dockless share bikes (yellow / blue) beside dorm, canteen, teaching and lab doors.")]
        [Min(0)] public int shareBikesPerDoor = 5;

        [Header("樱花大道 cherry grove (by 精业路, Reference/樱花大道.jpeg)")]
        [Tooltip("Centre of the grove, REAL metres (same frame as CampusOsm.json).")]
        public Vector2 cherryCentre = new Vector2(140f, 320f);
        [Tooltip("Radius of the grove, real metres.")]
        [Min(0f)] public float cherryRadius = 70f;
        [Tooltip("Grid spacing of the grove's trees, game metres.")]
        [Min(2f)] public float cherrySpacing = 4.5f;
        [Tooltip("Pink blossom (spring) or green leaves.")]
        public bool cherryBloom = true;

        [Header("Lawn grass tufts (GrassBuilder)")]
        public bool grassTufts = true;
        [Tooltip("Grid step for candidate tufts, game metres (smaller = denser).")]
        [Min(0.5f)] public float grassSpacing = 1.0f;
        [Tooltip("Perlin-noise patchiness: only cells where the noise is above this get grass (0 = everywhere).")]
        [Range(0f, 1f)] public float grassPatchThreshold = 0.38f;
        [Tooltip("Noise scale of the patches, 1/metres.")]
        [Min(0.001f)] public float grassPatchScale = 0.11f;
        public Vector2 grassHeight = new Vector2(0.25f, 0.5f);
        [Min(0.05f)] public float grassWidth = 0.55f;
        [Range(0f, 1f)] public float grassFlowerChance = 0.1f;
        [Tooltip("Keep this far off road edges, metres.")]
        [Min(0f)] public float grassRoadMargin = 0.6f;
        [Tooltip("Chunk size of the merged tuft meshes, metres.")]
        [Min(4f)] public float grassChunk = 24f;
        [Tooltip("Chunks disappear beyond this camera distance, metres (LODGroup).")]
        [Min(5f)] public float grassCullDistance = 55f;
        [Tooltip("OSM area kinds that are not lawn (no tufts there).")]
        public string[] grassExcludedAreas = { "parking", "pitch", "pool", "stadium", "main", "side" };

        [Header("Gameplay places")]
        public OsmPlaceMapping[] places =
        {
            new OsmPlaceMapping("dorm_a", "文轩苑7号楼", BuildingKind.Dorm, 6, true, new Vector2(16f, 11f)),
            new OsmPlaceMapping("dorm_b", "文萃苑1号楼", BuildingKind.Dorm, 6, true, new Vector2(12f, 8f)),
            new OsmPlaceMapping("dorm_c", "文枢苑2号楼", BuildingKind.Dorm, 6, true, new Vector2(12f, 8f)),
            new OsmPlaceMapping("teaching", "求知楼 / 教学楼A", BuildingKind.Teaching, 5, true, new Vector2(26f, 18f)),
            new OsmPlaceMapping("canteen_1", "学生第一食堂", BuildingKind.Canteen, 3, true, new Vector2(28f, 20f)),
            new OsmPlaceMapping("canteen_2", "学生第二食堂", BuildingKind.Canteen, 3, false, new Vector2(20f, 16f)),
            new OsmPlaceMapping("lab", "药学院实验楼", BuildingKind.Lab, 6, true, new Vector2(24f, 18f)),
            new OsmPlaceMapping("library", "图书馆", BuildingKind.Library, 7, true, new Vector2(20f, 16f)),
            new OsmPlaceMapping("museum", "药学博物馆", BuildingKind.Museum, 3, true, new Vector2(14f, 12f)),
        };
        [Tooltip("Places whose front door faces a landmark instead of the nearest road. 图书馆 / 药学博物馆 face 镜湖 and the 1936 plaza (Reference/图书馆和镜湖.png, 部分地图.jpeg).")]
        public PlaceFacing[] placeFacing =
        {
            new PlaceFacing("library", "镜湖"),
            new PlaceFacing("museum", "镜湖"),
            // Real campus (user, 12-30): 第二食堂 north, 第一食堂 south, both long east-west with their doors at the
            // east ends, parallel, a road between them; 第一食堂 also has a north door onto that road (through its
            // stair tower, the north end as in 2食堂2).
            new PlaceFacing("canteen_1", "east", "north", shortSideFront: true),
            new PlaceFacing("canteen_2", "east", shortSideFront: true),
            // The player's dorm keeps its door to the south when it is moved away from 第一食堂.
            new PlaceFacing("dorm_a", "south"),
            new PlaceFacing("dorm_b", "north"), // south door was 2 m from 文萃苑6号楼
            new PlaceFacing("dorm_c", "south"), // north door was 5.5 m from 文枢苑4号楼 after the 10 m shift
        };
        [Tooltip("Pairs of place ids with a straight road laid in the gap between them, parallel to both (the road between the canteens).")]
        public string[] roadBetween = { "canteen_1", "canteen_2" };
        [Min(2f)] public float roadBetweenWidth = 6f;
        [Tooltip("Pairs of place ids joined by a paved path (from the first's side door if it has one, else its front door, to the second's front door).")]
        public string[] linkedDoors = { };
        public string spawnBuildingId = "dorm_a";
        [Tooltip("校园超市: how far along from the dorm door towards the sports ground it is placed (0 = by the dorm, 1 = at the track).")]
        [Range(0f, 1f)] public float shopTowardSports = 0.45f;
        [Tooltip("校园驿站: the booth goes in the open ground between these OSM buildings (real campus: G组团 = 文思苑, between buildings 9 and 5; Reference/完整地图.jpg 'Package Delivery'). Empty or not found → parcelNearPlace + parcelNorthOffset.")]
        public string[] parcelBetweenBuildings = { "文思苑9号楼", "文思苑5号楼" };
        [Tooltip("Buildings whose west end is pulled in by this many scaled metres (east end stays). The compressed map leaves no room between G组团's edge road and its west row; the real 驿站 stands there, so 文思苑5号楼 gives way.")]
        public WestTrim[] westTrims = { new WestTrim { osmName = "文思苑5号楼", metres = 13f } };
        [System.Serializable]
        public struct WestTrim { public string osmName; public float metres; }
        [Tooltip("OSM buildings left out of the compressed map (by name). 文轩苑1号楼 gave way so the player's dorm could move south, away from 第一食堂 (user, 12-30).")]
        public string[] removedBuildings = { "文轩苑1号楼" };
        [Tooltip("Move whole buildings (scaled metres, x = east, y = north) where the compressed map squeezes them together: 文枢苑2号楼 (dorm_c) stood against 第二食堂's stair tower.")]
        public BuildingShift[] buildingShifts =
        {
            new BuildingShift { osmName = "文枢苑2号楼", metres = new Vector2(0f, 10f) },
            // The canteens at 0.8 leave room for the road between them (and 第二食堂 a little further north).
            new BuildingShift { osmName = "学生第一食堂", metres = new Vector2(0f, 4f), scale = 0.8f },
            // The player's dorm (明德苑 7 栋) stood right against 第一食堂's south wall.
            new BuildingShift { osmName = "文轩苑7号楼", metres = new Vector2(0f, -14f) },
            new BuildingShift { osmName = "学生第二食堂", metres = new Vector2(0f, 3f), scale = 0.8f },
        };
        [System.Serializable]
        public struct BuildingShift
        {
            public string osmName; public Vector2 metres;
            [Tooltip("Scale the footprint about its centre first (0 or 1 = unchanged).")] public float scale;
        }
        [Tooltip("Offset (scaled metres, x = east, y = north) from the middle of parcelBetweenBuildings: the real building stands outside G组团, between its edge road and the river (west of 文思苑5号楼).")]
        public Vector2 parcelTargetOffset = new Vector2(-13f, -10f);
        [Tooltip("Compass direction the booth's front faces (0 = north, 90 = east, 270 = west); negative = face the nearest road. Real: west.")]
        public float parcelFacingYaw = 270f;
        [Tooltip("Fallback: a booth this many metres (scaled) north of this place's door.")]
        public string parcelNearPlace = "canteen_2";
        public float parcelNorthOffset = 130f;
        [Tooltip("OSM name of the lake with the black swans.")]
        public string swanLake = "镜湖";

        [Header("Walk-time checks (measured on the NavMesh)")]
        public RouteCheck[] routeChecks =
        {
            new RouteCheck("dorm_a", "teaching", new Vector2(60f, 90f)),
            new RouteCheck("dorm_a", "canteen_1", Vector2.zero),
            new RouteCheck("dorm_a", "lab", Vector2.zero),
            new RouteCheck("teaching", "canteen_1", Vector2.zero),
            new RouteCheck("teaching", "library", Vector2.zero),
            new RouteCheck("gate", "dorm_a", Vector2.zero),
        };

        public bool IsPavedRoad(string highway) => System.Array.IndexOf(pavedRoadTypes, highway) >= 0;

        public float RoadWidthFor(string highway)
        {
            foreach (var r in roadWidths)
                if (r.highway == highway)
                    return r.width;
            return 0f; // unknown types (construction, proposed, ...) are skipped
        }
    }
}
