using UnityEngine;
using UnityEngine.AI;

namespace CampusRx.NPC
{
    /// <summary>
    /// Who lives on campus: how many students, which routines they follow, how they look and move.
    /// Asset lives in Assets/_Project/Data/NPC/; read by <see cref="NpcSpawner"/> and <see cref="NpcAgent"/>.
    /// </summary>
    [CreateAssetMenu(fileName = "NpcPopulation", menuName = "Campus Rx/NPC Population")]
    public sealed class NpcPopulation : ScriptableObject
    {
        /// <summary>Hard cap on spawned students (performance budget, 8 GB dev machine).</summary>
        public const int MaxNpcs = 40;

        [Header("Count")]
        [Range(0, MaxNpcs)] public int npcCount = 16;
        [Tooltip("Seed for routine / home / speed / colour assignment. 0 = different every run.")]
        public int randomSeed = 20260901;

        [Header("Routines")]
        [Tooltip("Each NPC picks one routine by weight (e.g. typical 3, lazy 1).")]
        public NpcRoutineWeight[] routines = new NpcRoutineWeight[0];
        [Tooltip("Home dorm place ids; each NPC gets one at random. Non-enterable dorms: the NPC vanishes at the door.")]
        public string[] homeDormIds = { "dorm_a", "dorm_b", "dorm_c" };
        [Tooltip("The player's dorm: everyone living there is the player's gender (boys' / girls' building).")]
        public string playerDormId = "dorm_a";
        [Tooltip("Share of students who live in the player's dorm (the rest pick another home dorm at random), so the building feels lived in.")]
        [Range(0f, 1f)] public float playerDormShare = 0.35f;

        [Header("Movement")]
        [Tooltip("Walking speed is picked per NPC in this range, m/s.")]
        public Vector2 walkSpeedRange = new Vector2(1.6f, 2.4f);
        [Tooltip("Degrees per second.")]
        [Min(1f)] public float angularSpeed = 360f;
        [Tooltip("m/s^2.")]
        [Min(0.1f)] public float acceleration = 8f;
        [Tooltip("Metres from a target at which the NPC counts as arrived.")]
        [Min(0.05f)] public float stoppingDistance = 0.4f;

        [Header("Departures & idling")]
        [Tooltip("When a routine step starts, each NPC leaves 0..this many game minutes later so they don't move in lockstep.")]
        [Range(0, 60)] public int maxDepartureDelayMinutes = 10;
        [Tooltip("Real seconds to stand still between wander points inside a building / at the lake.")]
        public Vector2 idleSecondsRange = new Vector2(3f, 10f);
        [Tooltip("Real seconds to stay put between moves while in class.")]
        public Vector2 classIdleSecondsRange = new Vector2(60f, 180f);
        [Tooltip("Radius around an entrance used when the NPC hangs around outside (e.g. the gate), metres.")]
        [Min(0f)] public float loiterRadius = 3f;

        [Header("Lake wandering (明镜湖)")]
        public Vector3 lakeCenter = Vector3.zero;
        [Tooltip("Inner / outer radius of the ring NPCs stroll on, metres. Inner must clear the lake (40 x 30 m half-extents).")]
        public Vector2 lakeWanderRadii = new Vector2(43f, 54f);

        [Header("Body (placeholder primitives)")]
        [Min(0.5f)] public float bodyHeight = 1.75f;
        [Min(0.1f)] public float bodyRadius = 0.3f;
        public Vector3 noseSize = new Vector3(0.15f, 0.08f, 0.15f);
        public Color[] bodyColors =
        {
            new Color(0.85f, 0.35f, 0.30f), new Color(0.30f, 0.55f, 0.85f), new Color(0.35f, 0.70f, 0.40f),
            new Color(0.90f, 0.75f, 0.30f), new Color(0.60f, 0.40f, 0.75f), new Color(0.95f, 0.95f, 0.92f),
            new Color(0.25f, 0.25f, 0.30f), new Color(0.90f, 0.55f, 0.70f),
        };
        public Color noseColor = new Color(0.1f, 0.1f, 0.1f);
        public bool castShadows = true;
        [Tooltip("Adds a CapsuleCollider + kinematic Rigidbody so the player can't walk through NPCs.")]
        public bool bodyCollider = true;

        [Header("NavMeshAgent")]
        [Tooltip("Agent type id of the baked NavMeshSurface (0 = Humanoid).")]
        public int agentTypeId = 0;
        [Min(0.05f)] public float agentRadius = 0.3f;
        [Min(0.1f)] public float agentHeight = 1.75f;
        public ObstacleAvoidanceType avoidanceQuality = ObstacleAvoidanceType.LowQualityObstacleAvoidance;
        [Tooltip("Picked per NPC (0 = most important, 99 = least).")]
        public Vector2Int avoidancePriorityRange = new Vector2Int(40, 60);

        [Header("Performance")]
        [Tooltip("Real seconds between arrival / idle checks per NPC.")]
        [Min(0.02f)] public float checkInterval = 0.25f;
        [Tooltip("Max distance when snapping a target point onto the NavMesh, metres.")]
        [Min(0.1f)] public float navSampleRadius = 4f;
        [Tooltip("If a walk takes longer than this (real seconds), the NPC is teleported to its target (stuck safety net).")]
        [Min(5f)] public float maxTravelSeconds = 240f;

        public int ClampedCount => Mathf.Clamp(npcCount, 0, MaxNpcs);
    }
}
