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
            namesUsed.Clear();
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

        readonly System.Collections.Generic.HashSet<int> namesUsed = new System.Collections.Generic.HashSet<int>();

        /// <summary>A name (1-based) that suits the coat (大橘 only for orange cats …), unused in this batch when possible.</summary>
        System.Collections.Generic.List<int> FittingNames(string coatName)
        {
            var fits = new System.Collections.Generic.List<int>();
            for (int n = 1; n <= config.catNameCount; n++)
            {
                string need = config.catNameCoats != null && n - 1 < config.catNameCoats.Length ? config.catNameCoats[n - 1] : "";
                if (string.IsNullOrEmpty(need) || coatName.Contains(need)) fits.Add(n);
            }
            return fits;
        }

        System.Collections.Generic.List<int> FreshNames(string coatName) => FittingNames(coatName).FindAll(n => !namesUsed.Contains(n));

        int PickName(string coatName)
        {
            var fits = FittingNames(coatName);
            if (fits.Count == 0) fits.Add(Random.Range(1, config.catNameCount + 1));
            var fresh = fits.FindAll(n => !namesUsed.Contains(n));
            int pick = (fresh.Count > 0 ? fresh : fits)[Random.Range(0, (fresh.Count > 0 ? fresh : fits).Count)];
            namesUsed.Add(pick);
            return pick;
        }

        void SpawnCat(Vector3 at, int index)
        {
            // Random coat, but prefer one that still has an unused name that suits it (no two cats share a name).
            Material coat = null;
            if (config.catCoats != null && config.catCoats.Length > 0)
            {
                int start = Random.Range(0, config.catCoats.Length);
                coat = config.catCoats[start];
                for (int j = 0; j < config.catCoats.Length; j++)
                {
                    var c = config.catCoats[(start + j) % config.catCoats.Length];
                    if (c != null && FreshNames(c.name).Count > 0) { coat = c; break; }
                }
            }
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
            string nameKey = $"cat.name.{PickName(coat != null ? coat.name : ""):00}";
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
