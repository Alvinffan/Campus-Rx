using CampusRx.Core;
using UnityEngine;
using UnityEngine.AI;

namespace CampusRx.NPC
{
    /// <summary>
    /// One student walking the campus by <see cref="NpcRoutine"/>. Destination changes are driven by clock events
    /// (MinuteChanged / Jumped), not by polling; Update only runs throttled arrival and idle checks.
    /// Created and initialised by <see cref="NpcSpawner"/>.
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent))]
    public sealed class NpcAgent : MonoBehaviour
    {
        enum State { Idle, Travelling, Hidden }
        enum Area { None, Interior, Lake, Loiter, HideAtDoor }

        [Tooltip("Debug: routine this NPC follows.")]
        [SerializeField] NpcRoutine routine;
        [Tooltip("Debug: home dorm place id.")]
        [SerializeField] string homeDormId;

        GameSession session;
        GameClock clock;
        NpcPopulation population;
        NavMeshAgent agent;
        Renderer[] renderers;
        Collider bodyCollider;
        int seed;
        bool initialized;
        bool subscribed;

        NpcPlan currentPlan = NpcPlan.None;
        NpcPlan pendingPlan = NpcPlan.None;
        bool hasPending;
        GameTime departAt;

        State state = State.Idle;
        Area area = Area.None;
        CampusPlace place;
        Vector3 target;
        float nextCheckTime;
        float idleUntil;
        float travelStartTime;
        bool warnedMissingPlace;

        // Talk pause (NpcTalk): stand still and face someone, then carry on with the plan.
        bool paused;
        float pausedUntil;
        float pauseStartedAt;
        float turnSpeed;
        Transform faceTarget;

        public NpcRoutine Routine => routine;
        public string HomeDormId => homeDormId;

        /// <summary>After the character is re-dressed (its renderers are rebuilt).</summary>
        public void SetRenderers(Renderer[] visuals)
        {
            renderers = visuals;
            if (IsHidden && renderers != null)
                foreach (var r in renderers)
                    if (r != null) r.enabled = false;
        }
        public NpcPlan CurrentPlan => currentPlan;
        public bool IsHidden => state == State.Hidden;
        public Vector3 Target => target;
        public bool IsTravelling => state == State.Travelling;
        public bool IsPaused => paused;

        /// <summary>
        /// Stop walking for <paramref name="seconds"/> and turn toward <paramref name="lookAt"/> (may be null),
        /// then resume the current plan. Calling again while paused extends the pause. Schedule changes during
        /// the pause are applied but the NPC only starts moving when it ends; time jumps cancel it.
        /// </summary>
        public void PauseAndFace(Transform lookAt, float seconds, float turnDegreesPerSecond)
        {
            if (!initialized || state == State.Hidden || !agent.enabled)
                return;
            if (!paused)
            {
                paused = true;
                pauseStartedAt = Time.time;
                agent.updateRotation = false;
            }
            pausedUntil = Time.time + Mathf.Max(0f, seconds);
            faceTarget = lookAt;
            turnSpeed = turnDegreesPerSecond;
            if (agent.isOnNavMesh)
            {
                agent.isStopped = true;
                agent.velocity = Vector3.zero;
            }
        }

        void EndPause()
        {
            if (!paused)
                return;
            paused = false;
            faceTarget = null;
            float duration = Time.time - pauseStartedAt;
            // Don't count the chat against the stuck timer or the idle wait.
            if (travelStartTime <= pauseStartedAt)
                travelStartTime += duration;
            idleUntil += duration;
            if (agent.enabled)
            {
                agent.updateRotation = true;
                if (agent.isOnNavMesh)
                    agent.isStopped = false;
            }
        }

        void TurnToFaceTarget()
        {
            if (faceTarget == null)
                return;
            var dir = faceTarget.position - transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.0001f)
                return;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(dir), turnSpeed * Time.deltaTime);
        }

        public void Initialize(GameSession gameSession, NpcPopulation populationConfig, NpcRoutine npcRoutine,
            string homeDorm, int npcSeed, Renderer[] visuals, Collider visualCollider)
        {
            session = gameSession;
            clock = gameSession.Clock;
            population = populationConfig;
            routine = npcRoutine;
            homeDormId = homeDorm;
            seed = npcSeed;
            renderers = visuals;
            bodyCollider = visualCollider;
            agent = GetComponent<NavMeshAgent>();
            nextCheckTime = Time.time + Random.value * population.checkInterval;
            initialized = true;
            if (isActiveAndEnabled)
                Subscribe();
            if (clock != null)
                SnapTo(Resolve(clock.Now));
        }

        void OnEnable()
        {
            if (initialized)
                Subscribe();
        }

        void OnDisable() => Unsubscribe();

        void Subscribe()
        {
            if (subscribed || clock == null)
                return;
            clock.MinuteChanged += OnMinute;
            clock.Jumped += OnJumped;
            subscribed = true;
        }

        void Unsubscribe()
        {
            if (!subscribed || clock == null)
                return;
            clock.MinuteChanged -= OnMinute;
            clock.Jumped -= OnJumped;
            subscribed = false;
        }

        NpcPlan Resolve(GameTime time) =>
            routine != null ? routine.Resolve(time, session.Schedule, seed, homeDormId) : NpcPlan.Place(homeDormId, true, false, -1);

        void OnMinute(GameTime now)
        {
            var plan = Resolve(now);
            if (plan.SameDestination(currentPlan))
            {
                hasPending = false;
                return;
            }
            if (!hasPending || !plan.SameDestination(pendingPlan))
            {
                pendingPlan = plan;
                hasPending = true;
                departAt = now.AddMinutes(Random.Range(0, population.maxDepartureDelayMinutes + 1));
            }
            if (now >= departAt)
            {
                hasPending = false;
                GoTo(plan);
            }
        }

        void OnJumped(GameTime from, GameTime to)
        {
            EndPause();
            hasPending = false;
            SnapTo(Resolve(to));
        }

        /// <summary>Choose area + first target point for a plan. Returns false if the place is unknown.</summary>
        bool Prepare(in NpcPlan plan)
        {
            currentPlan = plan;
            place = null;
            if (plan.IsLake)
            {
                area = Area.Lake;
                target = LakePoint();
                return true;
            }
            var campus = session.Campus;
            if (campus == null || !campus.TryGet(plan.PlaceId, out place))
            {
                if (!warnedMissingPlace)
                {
                    warnedMissingPlace = true;
                    Debug.LogWarning($"[Campus Rx] NPC '{name}': unknown place id '{plan.PlaceId}'.", this);
                }
                area = Area.None;
                return false;
            }
            if (place.Enterable && plan.EnterBuilding)
                area = Area.Interior;
            else if (plan.EnterBuilding)
                area = Area.HideAtDoor;
            else
                area = Area.Loiter;
            target = NextPointInArea();
            return true;
        }

        /// <summary>Start walking to a new plan.</summary>
        void GoTo(in NpcPlan plan)
        {
            if (!Prepare(plan))
                return;
            Show();
            BeginTravel(target);
        }

        /// <summary>Teleport to where the plan says the NPC should already be (spawn, sleep, skipped time).</summary>
        void SnapTo(in NpcPlan plan)
        {
            if (!Prepare(plan))
                return;
            Show();
            if (agent.isOnNavMesh)
                agent.Warp(target);
            else
                transform.position = target;
            if (area == Area.HideAtDoor)
                Hide();
            else
                StartIdle();
        }

        void BeginTravel(Vector3 point)
        {
            target = point;
            state = State.Travelling;
            travelStartTime = Time.time;
            if (agent.isOnNavMesh)
            {
                agent.isStopped = paused;
                agent.SetDestination(point);
            }
        }

        void StartIdle()
        {
            state = State.Idle;
            var range = currentPlan.InClass ? population.classIdleSecondsRange : population.idleSecondsRange;
            idleUntil = Time.time + Random.Range(range.x, range.y);
            if (agent.isOnNavMesh)
                agent.ResetPath();
        }

        void Update()
        {
            if (!initialized || state == State.Hidden)
                return;
            if (paused)
            {
                if (Time.time < pausedUntil)
                {
                    TurnToFaceTarget();
                    return;
                }
                EndPause();
            }
            if (area == Area.None)
                return;
            float t = Time.time;
            if (t < nextCheckTime)
                return;
            nextCheckTime = t + population.checkInterval;

            if (state == State.Travelling)
            {
                if (!agent.isOnNavMesh)
                    return;
                bool arrived = !agent.pathPending && agent.remainingDistance <= agent.stoppingDistance;
                bool stuck = t - travelStartTime > population.maxTravelSeconds
                             || (!agent.pathPending && agent.pathStatus == NavMeshPathStatus.PathInvalid);
                if (stuck)
                {
                    agent.Warp(target);
                    arrived = true;
                }
                if (arrived)
                    Arrive();
            }
            else if (t >= idleUntil)
            {
                // Pick the next wander point in the same area.
                BeginTravel(NextPointInArea());
            }
        }

        void Arrive()
        {
            if (area == Area.HideAtDoor)
                Hide();
            else
                StartIdle();
        }

        Vector3 NextPointInArea()
        {
            Vector3 raw;
            switch (area)
            {
                case Area.Lake:
                    return LakePoint();
                case Area.Interior:
                    raw = place.RandomInsidePoint();
                    break;
                case Area.Loiter:
                    var offset = Random.insideUnitCircle * population.loiterRadius;
                    raw = place.Entrance + new Vector3(offset.x, 0f, offset.y);
                    break;
                case Area.HideAtDoor:
                    raw = place.Entrance;
                    break;
                default:
                    return transform.position;
            }
            return Sample(raw, out var p) ? p : (place != null ? place.Entrance : transform.position);
        }

        Vector3 LakePoint()
        {
            var radii = population.lakeWanderRadii;
            float inner = Mathf.Min(radii.x, radii.y);
            float outer = Mathf.Max(radii.x, radii.y);
            for (int attempt = 0; attempt < 4; attempt++)
            {
                float angle = Random.value * Mathf.PI * 2f;
                // Uniform over the ring's area.
                float r = Mathf.Sqrt(Mathf.Lerp(inner * inner, outer * outer, Random.value));
                var raw = population.lakeCenter + new Vector3(Mathf.Cos(angle) * r, 0f, Mathf.Sin(angle) * r);
                if (Sample(raw, out var p))
                    return p;
            }
            return transform.position;
        }

        bool Sample(Vector3 point, out Vector3 result)
        {
            var filter = new NavMeshQueryFilter { agentTypeID = population.agentTypeId, areaMask = NavMesh.AllAreas };
            if (NavMesh.SamplePosition(point, out var hit, population.navSampleRadius, filter))
            {
                result = hit.position;
                return true;
            }
            result = point;
            return false;
        }

        void Hide()
        {
            EndPause();
            state = State.Hidden;
            SetVisible(false);
            // Disabled agents cost nothing and don't crowd the doorway for other NPCs.
            agent.enabled = false;
        }

        void Show()
        {
            if (!agent.enabled)
                agent.enabled = true;
            SetVisible(true);
            if (state == State.Hidden)
                state = State.Idle;
        }

        void SetVisible(bool visible)
        {
            if (renderers != null)
                foreach (var r in renderers)
                    if (r != null)
                        r.enabled = visible;
            if (bodyCollider != null)
                bodyCollider.enabled = visible;
        }

#if UNITY_EDITOR
        void OnDrawGizmosSelected()
        {
            if (!initialized)
                return;
            Gizmos.color = state == State.Hidden ? Color.gray : (currentPlan.InClass ? Color.magenta : Color.green);
            Gizmos.DrawLine(transform.position + Vector3.up, target + Vector3.up);
            Gizmos.DrawWireSphere(target, 0.5f);
            UnityEditor.Handles.Label(transform.position + Vector3.up * 2.2f,
                $"{currentPlan} [{state}]" + (hasPending ? $" -> {pendingPlan} @ {departAt}" : string.Empty));
        }
#endif
    }
}
