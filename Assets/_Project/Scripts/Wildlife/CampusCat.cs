using CampusRx.Core;
using CampusRx.Player;
using UnityEngine;
using UnityEngine.AI;

namespace CampusRx.Wildlife
{
    /// <summary>
    /// A campus cat: idles, naps in the sun, wanders around its spot, bolts from sprinting students.
    /// Interact = 撸猫 (pet): mood up, once per cat per game day; shy cats may run off instead (at most once a day).
    /// Fun first: a startled cat only runs a few metres, then settles for <see cref="WildlifeConfig.catCalmSeconds"/>
    /// and won't run again, and a wandering cat stops to look at a student who walks up, so petting always works.
    /// Spawned by <see cref="CatSpawner"/>.
    /// </summary>
    public sealed class CampusCat : Interactable
    {
        enum State { Idle, Nap, Wander, Flee, Purr }

        WildlifeConfig config;
        GameSession session;
        NavMeshAgent agent;
        Transform pose;
        Vector3 home;
        State state;
        float timer;
        bool shy;
        int pettedDay = -1, boltedDay = -1;
        float calmUntil = -1f;
        string nameKey;
        Vector3 lastPlayerPos;
        bool hasLastPlayerPos;

        public override string PromptKey => "interact.pet_cat";
        public override bool IsAvailable(GameSession s) => state != State.Flee;
        /// <summary>Localization key of the cat's name (automation).</summary>
        public string NameKey => nameKey;
        /// <summary>True while the cat is running off (automation).</summary>
        public bool IsFleeing => state == State.Flee;
        /// <summary>True while a startled cat has settled and won't run again (automation).</summary>
        public bool IsCalm => Time.time < calmUntil;

        public void Init(WildlifeConfig settings, GameSession owner, Transform posed, string catNameKey, bool isShy)
        {
            config = settings;
            session = owner;
            pose = posed;
            nameKey = catNameKey;
            shy = isShy;
            home = transform.position;
            agent = GetComponent<NavMeshAgent>();
            Enter(State.Idle);
        }

        void Update()
        {
            if (config == null || agent == null) return;
            float dt = Time.deltaTime;
            timer -= dt;

            // Scare check: a player moving at sprint speed close by.
            if (session != null && session.Player != null && state != State.Flee)
            {
                Vector3 p = session.Player.position;
                if (hasLastPlayerPos && dt > 0f)
                {
                    float moved = (p - lastPlayerPos).magnitude;
                    // A jump of metres in one frame is a teleport (class, sleep, spawn), not a sprint.
                    float speed = moved > 3f ? 0f : moved / dt;
                    Vector3 to = p - transform.position; to.y = 0f;
                    float distSq = to.sqrMagnitude;
                    bool fast = speed > config.catWalkSpeed * 3.5f;
                    // Only a student rushing *towards* the cat startles it, and never while it has settled after a run.
                    bool closing = Vector3.Dot(p - lastPlayerPos, -to) > 0f;
                    if (fast && closing && !IsCalm && distSq < config.catScareRadius * config.catScareRadius)
                        Flee(p);
                    else if (!fast && state == State.Wander && distSq < config.catCuriousRadius * config.catCuriousRadius)
                    {
                        // Curious: stop, sit and look at the student.
                        Enter(State.Idle);
                        if (distSq > 0.01f) transform.rotation = Quaternion.LookRotation(to);
                        timer = Mathf.Max(timer, 12f);
                    }
                }
                lastPlayerPos = p;
                hasLastPlayerPos = true;
            }

            switch (state)
            {
                case State.Idle:
                case State.Nap:
                case State.Purr:
                    // A settled cat stays put (sitting) until its calm time is over.
                    if (timer <= 0f) Enter(IsCalm ? State.Idle : Random.value < 0.6f ? State.Wander : NextRest());
                    break;
                case State.Wander:
                    if (!agent.pathPending && agent.remainingDistance <= agent.stoppingDistance + 0.05f || timer <= 0f)
                        Enter(NextRest());
                    break;
                case State.Flee:
                    if (!agent.pathPending && agent.remainingDistance <= agent.stoppingDistance + 0.05f || timer <= 0f)
                    {
                        calmUntil = Time.time + config.catCalmSeconds;
                        Enter(State.Idle);
                    }
                    break;
            }
        }

        State NextRest()
        {
            float chance = config.catNapChance;
            if (session != null && session.Clock != null)
            {
                int h = session.Clock.Now.Hour;
                if (h >= 11 && h < 15) chance = Mathf.Min(1f, chance * 2f); // 午睡
            }
            return Random.value < chance ? State.Nap : State.Idle;
        }

        void Enter(State next)
        {
            state = next;
            agent.speed = next == State.Flee ? config.catFleeSpeed : config.catWalkSpeed;
            switch (next)
            {
                case State.Idle:
                    agent.ResetPath();
                    timer = Random.Range(config.catIdleSeconds.x, config.catIdleSeconds.y);
                    break;
                case State.Nap:
                    agent.ResetPath();
                    timer = Random.Range(config.catIdleSeconds.x, config.catIdleSeconds.y) * 3f;
                    break;
                case State.Purr:
                    agent.ResetPath();
                    timer = config.purrSeconds;
                    break;
                case State.Wander:
                    timer = 30f;
                    var dest = home + Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward * Random.Range(2f, config.catHomeRadius);
                    if (NavMesh.SamplePosition(dest, out var hit, 3f, NavMesh.AllAreas))
                        agent.SetDestination(hit.position);
                    else
                        Enter(State.Idle);
                    break;
            }
            ApplyPose();
        }

        void Flee(Vector3 from)
        {
            Vector3 away = transform.position - from; away.y = 0f;
            if (away.sqrMagnitude < 0.01f) away = -transform.forward;
            var dest = transform.position + away.normalized * config.catFleeDistance;
            state = State.Flee;
            agent.speed = config.catFleeSpeed;
            timer = 4f;
            if (NavMesh.SamplePosition(dest, out var hit, 4f, NavMesh.AllAreas))
                agent.SetDestination(hit.position);
            ApplyPose();
        }

        void ApplyPose()
        {
            if (pose == null) return;
            switch (state)
            {
                case State.Nap: // curled up
                    pose.localScale = new Vector3(1.25f, 0.55f, 0.75f);
                    pose.localRotation = Quaternion.identity;
                    break;
                case State.Idle:
                case State.Purr: // sitting
                    pose.localScale = Vector3.one;
                    pose.localRotation = Quaternion.Euler(-18f, 0f, 0f);
                    break;
                default:
                    pose.localScale = Vector3.one;
                    pose.localRotation = Quaternion.identity;
                    break;
            }
        }

        public override void Interact(GameSession s)
        {
            string name = Loc.Get(nameKey);
            int today = s.Clock != null ? s.Clock.Now.Day : 0;
            if (shy && pettedDay < 0 && boltedDay != today && !IsCalm && Random.value < config.shyCatBoltChance)
            {
                boltedDay = today; // shy cats run off at most once a day; the next try always works
                s.Toast("wildlife.cat_bolted", name);
                Flee(s.Player.position);
                return;
            }
            int day = s.Clock != null ? s.Clock.Now.Day : 0;
            Vector3 look = s.Player.position - transform.position; look.y = 0f;
            if (look.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(look);
            Enter(State.Purr);
            s.RequestSideView(transform.position); // swing the camera so the player doesn't hide the cat
            WildlifeSounds.Raise(AnimalCall.CatMeow, transform.position);
            if (day == pettedDay)
            {
                s.Toast("wildlife.cat_petted_again", name);
                return;
            }
            pettedDay = day;
            s.ModifyStats(mood: config.petMood);
            s.Toast("wildlife.cat_petted", name, config.petMood);
            CampusRx.Quests.QuestEvents.Raise("cat.pet");
        }
    }
}
