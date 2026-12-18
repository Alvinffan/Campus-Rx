using CampusRx.Core;
using CampusRx.Player;
using CampusRx.Quests;
using UnityEngine;
using UnityEngine.AI;

namespace CampusRx.Errands
{
    /// <summary>
    /// The suspect in 抓偷外卖的人: appears near the delivery rack while the "thief" quest is on its photo step,
    /// loiters around it and is wary — come at him from the front or sprint nearby and he walks off quickly.
    /// Sneak up from behind and press E to photograph him (raises "thief.photo"). No contact, no chase fights.
    /// </summary>
    public sealed class DeliveryThief : Interactable
    {
        enum State { Hidden, Wander, Idle, Flee }

        [SerializeField] GameSession session;
        [SerializeField] QuestService quests;
        [SerializeField] ThiefConfig config;
        [SerializeField] Transform home;
        [SerializeField] Transform body;

        NavMeshAgent agent;
        Renderer[] renderers;
        State state = State.Hidden;
        float timer;
        Vector3 lastPlayerPos;
        bool hasLastPlayerPos;

        public override string PromptKey => "interact.photo_thief";
        public bool IsVisible => state != State.Hidden;
        public bool IsFleeing => state == State.Flee;
        public int TimesSpooked { get; private set; }

        public override bool IsAvailable(GameSession s) => state == State.Wander || state == State.Idle;

        void Awake()
        {
            agent = GetComponent<NavMeshAgent>();
            renderers = (body != null ? body : transform).GetComponentsInChildren<Renderer>(true);
            SetVisible(false);
        }

        void Update()
        {
            if (session == null || quests == null || config == null || session.Clock == null) return;
            bool want = ShouldAppear();
            if (!want)
            {
                if (state != State.Hidden) SetVisible(false);
                return;
            }
            if (state == State.Hidden)
            {
                SetVisible(true);
                if (agent != null) agent.Warp(RandomPointNear(home.position, config.loiterRadius));
                StartIdle();
            }

            float dt = Time.deltaTime;
            timer -= dt;
            switch (state)
            {
                case State.Idle:
                    if (timer <= 0f) StartWander();
                    break;
                case State.Wander:
                    if (agent != null && !agent.pathPending && agent.remainingDistance <= agent.stoppingDistance + 0.1f) StartIdle();
                    break;
                case State.Flee:
                    if (timer <= 0f) StartWander();
                    break;
            }
            if (state != State.Flee) CheckNotice(dt);
        }

        bool ShouldAppear()
        {
            var p = quests.Get(config.questId);
            if (p == null || p.status != QuestStatus.Active || p.step != config.photoStep) return false;
            int h = session.Clock.Now.Hour;
            return h >= config.activeHours.x && h < config.activeHours.y;
        }

        void CheckNotice(float dt)
        {
            var player = session.Player;
            if (player == null) return;
            Vector3 pp = player.position;
            float speed = 0f;
            if (hasLastPlayerPos && dt > 0f)
            {
                float moved = (pp - lastPlayerPos).magnitude;
                speed = moved > 3f ? 0f : moved / dt; // teleports are not sprints
            }
            lastPlayerPos = pp;
            hasLastPlayerPos = true;
            if (session.InputLocked) return;

            Vector3 to = pp - transform.position; to.y = 0f;
            float dist = to.magnitude;
            bool inFront = dist > 0.01f && Vector3.Dot(transform.forward, to / dist) > config.noticeDot;
            if ((dist < config.noticeRadius && inFront) || (dist < config.scareRadius && speed > config.sprintSpeed))
            {
                TimesSpooked++;
                session.Toast("thief.spotted");
                Flee(pp);
            }
        }

        public override void Interact(GameSession s)
        {
            if (!IsAvailable(s)) return;
            s.Toast("thief.photo_taken");
            QuestEvents.Raise("thief.photo");
            Flee(s.Player != null ? s.Player.position : transform.position);
        }

        void StartIdle()
        {
            state = State.Idle;
            timer = Random.Range(config.idleSeconds.x, config.idleSeconds.y);
            if (agent != null && agent.isOnNavMesh) agent.ResetPath();
            // Mostly keeps an eye on the rack.
            Vector3 look = home.position - transform.position; look.y = 0f;
            if (look.sqrMagnitude > 0.5f && Random.value < 0.6f) transform.rotation = Quaternion.LookRotation(look);
        }

        void StartWander()
        {
            state = State.Wander;
            if (agent == null || !agent.isOnNavMesh) { StartIdle(); return; }
            agent.speed = config.walkSpeed;
            agent.SetDestination(RandomPointNear(home.position, config.loiterRadius));
        }

        void Flee(Vector3 from)
        {
            state = State.Flee;
            timer = config.fleeSeconds;
            if (agent == null || !agent.isOnNavMesh) return;
            Vector3 away = transform.position - from; away.y = 0f;
            if (away.sqrMagnitude < 0.01f) away = -transform.forward;
            agent.speed = config.fleeSpeed;
            agent.SetDestination(RandomPointNear(transform.position + away.normalized * config.fleeDistance, 4f));
        }

        static Vector3 RandomPointNear(Vector3 centre, float radius)
        {
            for (int i = 0; i < 8; i++)
            {
                Vector2 r = Random.insideUnitCircle * radius;
                if (NavMesh.SamplePosition(centre + new Vector3(r.x, 0f, r.y), out var hit, 3f, NavMesh.AllAreas))
                    return hit.position;
            }
            return centre;
        }

        void SetVisible(bool visible)
        {
            state = visible ? State.Idle : State.Hidden;
            foreach (var r in renderers) if (r != null) r.enabled = visible;
            if (agent != null) agent.enabled = visible;
        }

#if UNITY_EDITOR
        public void Configure(GameSession owner, QuestService questService, ThiefConfig settings, Transform rack, Transform rig)
        {
            session = owner; quests = questService; config = settings; home = rack; body = rig;
        }
#endif
    }
}
