using CampusRx.Core;
using UnityEngine;
using UnityEngine.AI;

namespace CampusRx.Wildlife
{
    /// <summary>Puts <see cref="WildlifeConfig.catCount"/> cats at random spots (baked by the campus builder) on game start.</summary>
    public sealed class CatSpawner : MonoBehaviour
    {
        [SerializeField] GameSession session;
        [SerializeField] WildlifeConfig config;
        [Tooltip("Candidate spots near paths and buildings (world space).")]
        [SerializeField] Vector3[] spots;
        [Tooltip("Fixed seed for repeatable cats; 0 = different every run.")]
        [SerializeField] int seed;

        void Start()
        {
            if (config == null || spots == null || spots.Length == 0) return;
            var oldState = Random.state;
            if (seed != 0) Random.InitState(seed);
            int count = Mathf.Min(config.catCount, spots.Length);
            var used = new bool[spots.Length];
            for (int i = 0, tries = 0; i < count && tries < spots.Length * 3; tries++)
            {
                int k = Random.Range(0, spots.Length);
                if (used[k]) continue;
                used[k] = true;
                if (!NavMesh.SamplePosition(spots[k], out var hit, 4f, NavMesh.AllAreas)) continue;
                SpawnCat(hit.position, i);
                i++;
            }
            if (seed != 0) Random.state = oldState;
        }

        void SpawnCat(Vector3 at, int index)
        {
            var coat = config.catCoats != null && config.catCoats.Length > 0 ? config.catCoats[Random.Range(0, config.catCoats.Length)] : null;
            var body = AnimalBodies.Cat(transform, coat, config.catDetail != null ? config.catDetail : coat);
            body.name = $"Cat_{index:00}";
            body.SetPositionAndRotation(at, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
            float size = Random.Range(0.85f, 1.15f);
            body.localScale = Vector3.one * size;
            var agent = body.gameObject.AddComponent<NavMeshAgent>();
            agent.radius = 0.2f;
            agent.height = 0.4f;
            agent.angularSpeed = 360f;
            agent.acceleration = 12f;
            agent.stoppingDistance = 0.2f;
            agent.obstacleAvoidanceType = ObstacleAvoidanceType.LowQualityObstacleAvoidance;
            agent.avoidancePriority = 90;
            agent.Warp(at);
            var cat = body.gameObject.AddComponent<CampusCat>();
            string nameKey = $"cat.name.{Random.Range(1, config.catNameCount + 1):00}";
            cat.Init(config, session, body.Find("Pose"), nameKey, Random.value < config.shyCatFraction);
        }

#if UNITY_EDITOR
        public void Configure(GameSession owner, WildlifeConfig settings, Vector3[] candidateSpots)
        {
            session = owner; config = settings; spots = candidateSpots;
        }
#endif
    }
}
