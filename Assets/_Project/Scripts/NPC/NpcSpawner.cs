using System.Collections.Generic;
using CampusRx.Core;
using UnityEngine;
using UnityEngine.AI;

namespace CampusRx.NPC
{
    /// <summary>
    /// Spawns the campus students at Start as placeholder primitives (capsule body + facing "nose"),
    /// each with a NavMeshAgent and an <see cref="NpcAgent"/>, placed where their routine says they should be now.
    /// Needs a baked NavMesh in the scene.
    /// </summary>
    public sealed class NpcSpawner : MonoBehaviour
    {
        [SerializeField] GameSession session;
        [SerializeField] NpcPopulation population;
        [Tooltip("Optional base material (URP Lit). Tinted per body colour. Empty = Unity's default material.")]
        [SerializeField] Material bodyMaterial;
        [Tooltip("Optional: dress NPCs as low-poly students (random outfits) instead of capsules.")]
        [SerializeField] CampusRx.Characters.OutfitCatalog outfits;
        [SerializeField] Material characterMaterial;
        [Tooltip("Chatting with students (names, lines, bubble). Empty = NPCs can't be talked to.")]
        [SerializeField] NpcTalkConfig talkConfig;
        [Tooltip("Optional: 校园人缘 — each student belongs to a circle.")]
        [SerializeField] CampusRx.Social.ReputationService reputation;
        [Tooltip("Inactive umbrella model copied onto NPCs who carry one (built with the campus). Optional.")]
        [SerializeField] GameObject umbrellaTemplate;
        [SerializeField] CampusRx.Weather.WeatherConfig weatherConfig;

        readonly List<NpcAgent> spawned = new List<NpcAgent>();
        readonly List<Material> createdMaterials = new List<Material>();
        NpcLinePicker linePicker;
        NpcTalkBubble talkBubble;
        int[] nameOrder;

        public IReadOnlyList<NpcAgent> Spawned => spawned;
        readonly Dictionary<NpcAgent, int> spawnIndex = new Dictionary<NpcAgent, int>();

        void OnEnable() { if (session != null) session.GenderChanged += RedressPlayerDorm; }
        void OnDisable() { if (session != null) session.GenderChanged -= RedressPlayerDorm; }

        /// <summary>The player picked a gender: re-dress everyone living in the player's dorm to match.</summary>
        void RedressPlayerDorm()
        {
            if (outfits == null || population == null) return;
            foreach (var npc in spawned)
            {
                if (npc == null || npc.HomeDormId != population.playerDormId) continue;
                var rig = npc.GetComponent<CampusRx.Characters.CharacterRig>();
                if (rig == null) continue;
                int index = spawnIndex.TryGetValue(npc, out var i) ? i : 0;
                rig.Apply(outfits.Random(new System.Random(index * 7919 + 17), session.Gender));
                npc.SetRenderers(new List<Renderer>(rig.Renderers).ToArray());
            }
        }

        /// <summary>Playtest: how many residents of the player's dorm read as <paramref name="gender"/> (hair / clothes).</summary>
        public int CountPlayerDormResidents(PlayerGender gender, out int total)
        {
            total = 0;
            int match = 0;
            if (outfits == null || population == null) return 0;
            foreach (var npc in spawned)
            {
                if (npc == null || npc.HomeDormId != population.playerDormId) continue;
                var rig = npc.GetComponent<CampusRx.Characters.CharacterRig>();
                if (rig == null || rig.Appearance == null) continue;
                total++;
                if (CampusRx.Characters.OutfitCatalog.Fits(outfits.Find(rig.Appearance.hair), gender)) match++;
            }
            return match;
        }

        void Start()
        {
            if (session == null || population == null || session.Clock == null)
            {
                Debug.LogError($"[Campus Rx] {nameof(NpcSpawner)} on '{name}' needs a GameSession (with a clock) and an NpcPopulation.", this);
                enabled = false;
                return;
            }
            Spawn();
        }

        void OnDestroy()
        {
            foreach (var m in createdMaterials)
                if (m != null)
                    Destroy(m);
            createdMaterials.Clear();
        }

        void Spawn()
        {
            int count = population.ClampedCount;
            if (count == 0)
                return;
            if (population.routines == null || population.routines.Length == 0)
            {
                Debug.LogError($"[Campus Rx] {nameof(NpcPopulation)} '{population.name}' has no routines.", this);
                return;
            }

            // Meshes / default material from throwaway primitives, so the visuals carry no colliders at all.
            var tmpCapsule = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            var tmpCube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            tmpCapsule.SetActive(false);
            tmpCube.SetActive(false);
            var capsuleMesh = tmpCapsule.GetComponent<MeshFilter>().sharedMesh;
            var cubeMesh = tmpCube.GetComponent<MeshFilter>().sharedMesh;
            var baseMaterial = bodyMaterial != null ? bodyMaterial : tmpCapsule.GetComponent<MeshRenderer>().sharedMaterial;
            Destroy(tmpCapsule);
            Destroy(tmpCube);

            // One material per colour (shared between NPCs) keeps the SRP Batcher happy.
            var colors = population.bodyColors;
            int colorCount = colors != null && colors.Length > 0 ? colors.Length : 1;
            var bodyMats = new Material[colorCount];
            for (int i = 0; i < colorCount; i++)
                bodyMats[i] = CreateTinted(baseMaterial, colors != null && colors.Length > 0 ? colors[i] : Color.white, "NPC_Body_" + i);
            var noseMat = CreateTinted(baseMaterial, population.noseColor, "NPC_Nose");

            var rng = population.randomSeed != 0 ? new System.Random(population.randomSeed) : new System.Random();
            SetUpTalk();
            var filter = new NavMeshQueryFilter { agentTypeID = population.agentTypeId, areaMask = NavMesh.AllAreas };
            var campus = session.Campus;
            int failed = 0;

            for (int i = 0; i < count; i++)
            {
                var routine = PickRoutine(rng);
                string home = PickHome(rng);
                Vector3 start = transform.position;
                if (campus != null && campus.TryGet(home, out var homePlace))
                    start = homePlace.Entrance;
                if (!NavMesh.SamplePosition(start, out var hit, Mathf.Max(population.navSampleRadius, 10f), filter))
                {
                    failed++;
                    continue;
                }

                var color = bodyMats[colorCount > 1 ? rng.Next(colorCount) : 0];
                SpawnOne(i, hit.position, routine, home, rng, capsuleMesh, cubeMesh, color, noseMat);
            }

            if (failed > 0)
                Debug.LogError($"[Campus Rx] {nameof(NpcSpawner)}: {failed} NPC(s) not spawned - no NavMesh near their home dorm. Bake the NavMeshSurface.", this);
        }

        void SpawnOne(int index, Vector3 position, NpcRoutine routine, string home, System.Random rng,
            Mesh capsuleMesh, Mesh cubeMesh, Material bodyMat, Material noseMat)
        {
            var p = population;
            var go = new GameObject("NPC_" + index.ToString("00"));
            go.transform.SetParent(transform, false);
            go.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f));

            var shadows = p.castShadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            Renderer[] visuals;
            if (outfits != null && characterMaterial != null)
            {
                var rig = go.AddComponent<CampusRx.Characters.CharacterRig>();
                // Same-gender dorms: residents of the player's building match the player, the rest are mixed.
                var look = outfits.Random(rng);
                if (home == p.playerDormId) look = outfits.Random(new System.Random(index * 7919 + 17), session.Gender);
                rig.Setup(outfits, characterMaterial, look, p.castShadows);
                rig.Build();
                go.AddComponent<CampusRx.Characters.CharacterAnimator>();
                visuals = new List<Renderer>(rig.Renderers).ToArray();
            }
            else
            {
                var body = CreateVisual("Body", go.transform, capsuleMesh, bodyMat, shadows,
                    new Vector3(0f, p.bodyHeight * 0.5f, 0f),
                    new Vector3(p.bodyRadius * 2f, p.bodyHeight * 0.5f, p.bodyRadius * 2f));
                var nose = CreateVisual("Facing_Marker", go.transform, cubeMesh, noseMat, UnityEngine.Rendering.ShadowCastingMode.Off,
                    new Vector3(0f, p.bodyHeight * 0.83f, p.bodyRadius), p.noseSize);
                visuals = new[] { body, nose };
            }

            Collider bodyCollider = null;
            if (p.bodyCollider)
            {
                var capsule = go.AddComponent<CapsuleCollider>();
                capsule.height = p.bodyHeight;
                capsule.radius = p.bodyRadius;
                capsule.center = new Vector3(0f, p.bodyHeight * 0.5f, 0f);
                var rb = go.AddComponent<Rigidbody>();
                rb.isKinematic = true;
                rb.useGravity = false;
                bodyCollider = capsule;
            }

            // Added after the object sits on the NavMesh, so the agent binds to it immediately.
            var agent = go.AddComponent<NavMeshAgent>();
            agent.agentTypeID = p.agentTypeId;
            agent.radius = p.agentRadius;
            agent.height = p.agentHeight;
            agent.baseOffset = 0f;
            agent.speed = Mathf.Lerp(p.walkSpeedRange.x, p.walkSpeedRange.y, (float)rng.NextDouble());
            agent.angularSpeed = p.angularSpeed;
            agent.acceleration = p.acceleration;
            agent.stoppingDistance = p.stoppingDistance;
            agent.autoBraking = true;
            agent.obstacleAvoidanceType = p.avoidanceQuality;
            int lo = Mathf.Clamp(Mathf.Min(p.avoidancePriorityRange.x, p.avoidancePriorityRange.y), 0, 99);
            int hi = Mathf.Clamp(Mathf.Max(p.avoidancePriorityRange.x, p.avoidancePriorityRange.y), 0, 99);
            agent.avoidancePriority = rng.Next(lo, hi + 1);

            var npc = go.AddComponent<NpcAgent>();
            npc.Initialize(session, p, routine, home, rng.Next(), visuals, bodyCollider);
            spawned.Add(npc);
            spawnIndex[npc] = index;
            AddUmbrella(go, npc);

            if (talkConfig != null)
            {
                var talk = go.AddComponent<NpcTalk>();
                talk.Initialize(npc, talkConfig, linePicker, talkBubble, NameKey(index));
                var circles = reputation != null && reputation.Config != null ? reputation.Config.npcCircles : null;
                if (circles != null && circles.Length > 0)
                    talk.SetCircle(reputation, home == p.playerDormId ? "dorm" : circles[index % circles.Length]);
            }
        }

        void AddUmbrella(GameObject go, NpcAgent npc)
        {
            if (umbrellaTemplate == null || weatherConfig == null || Random.value > weatherConfig.npcUmbrellaChance) return;
            var model = Instantiate(umbrellaTemplate, go.transform, false);
            model.name = "Umbrella";
            var colors = weatherConfig.npcUmbrellaColors;
            if (colors != null && colors.Length > 0)
            {
                var block = new MaterialPropertyBlock();
                block.SetColor("_BaseColor", colors[Random.Range(0, colors.Length)]);
                foreach (var r in model.GetComponentsInChildren<Renderer>(true))
                    if (r.name.StartsWith("Panel")) r.SetPropertyBlock(block);
            }
            go.AddComponent<NpcUmbrella>().Initialize(session, npc, model);
        }

        /// <summary>Shared bubble + line picker, and a shuffled name order so names are unique per population.</summary>
        void SetUpTalk()
        {
            if (talkConfig == null)
            {
                Debug.LogWarning($"[Campus Rx] {nameof(NpcSpawner)} on '{name}' has no {nameof(NpcTalkConfig)}: NPCs can't be talked to.", this);
                return;
            }
            linePicker = new NpcLinePicker(talkConfig);
            var bubbleGo = new GameObject("NpcTalkBubble");
            bubbleGo.transform.SetParent(transform, false);
            talkBubble = bubbleGo.AddComponent<NpcTalkBubble>();
            talkBubble.Initialize(talkConfig);

            // Own RNG so adding names doesn't change routine / home / colour assignment.
            int n = Mathf.Max(1, talkConfig.nameCount);
            var nameRng = population.randomSeed != 0 ? new System.Random(population.randomSeed ^ 0x5EED) : new System.Random();
            nameOrder = new int[n];
            for (int i = 0; i < n; i++)
                nameOrder[i] = i + 1;
            for (int i = n - 1; i > 0; i--)
            {
                int j = nameRng.Next(i + 1);
                (nameOrder[i], nameOrder[j]) = (nameOrder[j], nameOrder[i]);
            }
            if (population.ClampedCount > n)
                Debug.LogWarning($"[Campus Rx] {nameof(NpcTalkConfig)} has {n} names for {population.ClampedCount} NPCs; some names repeat.", this);
        }

        string NameKey(int index) => string.Format(talkConfig.nameKeyFormat, nameOrder[index % nameOrder.Length]);

        static Renderer CreateVisual(string objectName, Transform parent, Mesh mesh, Material material,
            UnityEngine.Rendering.ShadowCastingMode shadows, Vector3 localPosition, Vector3 localScale)
        {
            var go = new GameObject(objectName);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localScale = localScale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var meshRenderer = go.AddComponent<MeshRenderer>();
            meshRenderer.sharedMaterial = material;
            meshRenderer.shadowCastingMode = shadows;
            return meshRenderer;
        }

        Material CreateTinted(Material source, Color color, string materialName)
        {
            var m = new Material(source) { name = materialName, color = color };
            createdMaterials.Add(m);
            return m;
        }

        NpcRoutine PickRoutine(System.Random rng)
        {
            float total = 0f;
            foreach (var w in population.routines)
                if (w != null && w.routine != null)
                    total += Mathf.Max(0f, w.weight);
            NpcRoutine last = null;
            float roll = (float)rng.NextDouble() * total;
            foreach (var w in population.routines)
            {
                if (w == null || w.routine == null)
                    continue;
                last = w.routine;
                roll -= Mathf.Max(0f, w.weight);
                if (roll < 0f)
                    return w.routine;
            }
            return last;
        }

        string PickHome(System.Random rng)
        {
            var homes = population.homeDormIds;
            if (homes == null || homes.Length == 0) return null;
            bool hasPlayerDorm = System.Array.IndexOf(homes, population.playerDormId) >= 0;
            if (!hasPlayerDorm || homes.Length == 1) return homes[rng.Next(homes.Length)];
            if (rng.NextDouble() < population.playerDormShare) return population.playerDormId;
            string pick;
            do pick = homes[rng.Next(homes.Length)]; while (pick == population.playerDormId);
            return pick;
        }
    }
}
