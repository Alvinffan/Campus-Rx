using System;
using UnityEngine;

namespace CampusRx.Editor.Campus
{
    public enum BuildingKind { Dorm, Teaching, Canteen, Lab, Library, Museum }

    [Serializable]
    public sealed class BuildingSpec
    {
        [Tooltip("Stable id used by route checks and spawn, e.g. dorm_a.")]
        public string id;
        [Tooltip("Scene object name only (not shown to players).")]
        public string objectName;
        public BuildingKind kind;
        [Tooltip("Centre on the ground, metres. x = east, y = north.")]
        public Vector2 position;
        [Tooltip("Degrees. The door is on the building's front (local +Z): 0 = door faces north, 180 = south, 90 = east, -90 = west.")]
        public float yaw;
        [Tooltip("Width (along the door wall) x depth, metres.")]
        public Vector2 size;
        [Min(1)] public int floors = 1;
        [Tooltip("Hollow ground floor with a door you can walk through.")]
        public bool enterable;
        [Tooltip("Second door in a side wall: +1 = local +X wall, -1 = local -X wall, 0 = none (canteen_1's east door).")]
        public int sideDoor;

        public BuildingSpec(string id, string objectName, BuildingKind kind, Vector2 position, float yaw, Vector2 size, int floors, bool enterable)
        {
            this.id = id;
            this.objectName = objectName;
            this.kind = kind;
            this.position = position;
            this.yaw = yaw;
            this.size = size;
            this.floors = floors;
            this.enterable = enterable;
        }
    }

    [Serializable]
    public sealed class RouteCheck
    {
        public string fromId;
        public string toId;
        [Tooltip("Acceptable walking time, seconds (x = min, y = max). 0,0 = report only.")]
        public Vector2 targetSeconds;

        public RouteCheck(string fromId, string toId, Vector2 targetSeconds)
        {
            this.fromId = fromId;
            this.toId = toId;
            this.targetSeconds = targetSeconds;
        }
    }

    /// <summary>
    /// Greybox layout of 南方药科大学 for Stage 1 (DESIGN.md: 校园原型与地图轮廓).
    /// 明镜湖 sits at the origin with a ring road; every building door gets a spur road to the ring.
    /// Edit this asset, then run Campus Rx > Stage 1 > Build Greybox Campus again.
    /// </summary>
    [CreateAssetMenu(fileName = "CampusLayout", menuName = "Campus Rx/Campus Layout")]
    public sealed class CampusLayout : ScriptableObject
    {
        [Header("Ground")]
        [Min(50f)] public float groundSize = 400f;
        [Min(1f)] public float boundaryWallHeight = 5f;

        [Header("明镜湖 & ring road")]
        [Tooltip("Lake half-extents, metres (x = east-west, y = north-south).")]
        public Vector2 lakeRadii = new Vector2(40f, 30f);
        [Min(1f)] public float ringRoadRadius = 55f;
        [Min(1f)] public float ringRoadWidth = 6f;
        [Range(8, 128)] public int ringRoadSegments = 48;
        [Min(1f)] public float spurRoadWidth = 4f;

        [Header("South gate & main road")]
        [Tooltip("Gate position; the main road runs north from here to the ring road.")]
        public Vector2 southGate = new Vector2(0f, -150f);
        [Min(1f)] public float mainRoadWidth = 10f;

        [Header("Building construction")]
        [Min(2f)] public float floorHeight = 3.6f;
        [Min(0.05f)] public float wallThickness = 0.3f;
        [Min(1f)] public float doorWidth = 3f;
        [Min(2f)] public float doorHeight = 2.8f;

        [Header("Trees (placeholders)")]
        [Min(2f)] public float treeSpacing = 12f;
        [Tooltip("Trees are skipped within this distance of buildings and roads, metres.")]
        [Min(0f)] public float treeClearance = 4f;

        [Header("Buildings")]
        public BuildingSpec[] buildings =
        {
            new BuildingSpec("dorm_a",    "学生公寓_A",  BuildingKind.Dorm,     new Vector2(80f, -15f),  -90f, new Vector2(44f, 16f), 6, true),
            new BuildingSpec("dorm_b",    "学生公寓_B",  BuildingKind.Dorm,     new Vector2(80f, -65f),  -90f, new Vector2(44f, 16f), 6, false),
            new BuildingSpec("dorm_c",    "学生公寓_C",  BuildingKind.Dorm,     new Vector2(80f, 35f),   -90f, new Vector2(44f, 16f), 6, false),
            new BuildingSpec("teaching",  "博学楼",      BuildingKind.Teaching, new Vector2(-60f, 72f),  180f, new Vector2(50f, 22f), 5, true),
            new BuildingSpec("canteen_1", "一食堂",      BuildingKind.Canteen,  new Vector2(45f, 85f),   180f, new Vector2(36f, 26f), 2, true),
            new BuildingSpec("lab",       "新实验大楼",  BuildingKind.Lab,      new Vector2(95f, 85f),   180f, new Vector2(44f, 30f), 4, true),
            new BuildingSpec("canteen_2", "二食堂",      BuildingKind.Canteen,  new Vector2(60f, -100f),   0f, new Vector2(30f, 24f), 2, false),
            new BuildingSpec("library",   "图书馆",      BuildingKind.Library,  new Vector2(0f, 95f),    180f, new Vector2(40f, 30f), 4, false),
            new BuildingSpec("museum",    "本草馆",      BuildingKind.Museum,   new Vector2(-55f, -80f),  90f, new Vector2(30f, 24f), 2, false),
        };

        [Header("Player start")]
        public string spawnBuildingId = "dorm_a";

        [Header("Walk-time checks (DESIGN.md 阶段 1 检查点)")]
        public RouteCheck[] routeChecks =
        {
            new RouteCheck("dorm_a", "teaching", new Vector2(60f, 90f)),
            new RouteCheck("dorm_a", "canteen_1", Vector2.zero),
            new RouteCheck("dorm_a", "lab", Vector2.zero),
            new RouteCheck("teaching", "canteen_1", Vector2.zero),
            new RouteCheck("gate", "dorm_a", Vector2.zero),
        };
    }
}
