using System.Collections.Generic;
using CampusRx.Core;
using CampusRx.Player;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CampusRx.Interactions
{
    /// <summary>
    /// The line in front of a canteen window (食堂排队). Students arrive at meal times (long lines in the rush
    /// windows), wait, get served one by one and walk off. The player can join at the back (E), wait their turn
    /// (Esc leaves the line) and order when they reach the window — or walk straight up to the counter and try to
    /// cut in, which usually gets them called out (人情值 / 心情 down, no food).
    /// </summary>
    public sealed class CanteenQueue : Interactable
    {
        [SerializeField] GameSession session;
        [SerializeField] CanteenQueueConfig config;
        [SerializeField] CanteenCounter counter;
        [Tooltip("Front of the line (the order point); its forward points down the line, away from the counter.")]
        [SerializeField] Transform head;
        [Tooltip("Moved to the back of the line each frame: where the player stands to join.")]
        [SerializeField] Transform tail;
        [Tooltip("Pool of student characters (inactive until they join the line).")]
        [SerializeField] Transform[] people;

        public static bool DebugSuspended;
        public static float DebugCutRoll = -1f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { DebugSuspended = false; DebugCutRoll = -1f; }

        readonly List<Transform> line = new List<Transform>();
        readonly List<Transform> leaving = new List<Transform>();
        readonly List<Vector3> leavingTo = new List<Vector3>();
        readonly Queue<Transform> pool = new Queue<Transform>();
        InputAction leaveAction;
        float serveTimer, arriveTimer;
        bool wasOpen;
        GameTime lastSeen;
        bool playerQueued, playerServing;
        int varianceDay = -1, variance;

        public override string PromptKey => "interact.queue_join";
        public int PeopleInLine { get { int n = 0; foreach (var t in line) if (!IsPlayer(t)) n++; return n; } }
        public bool PlayerQueued => playerQueued;
        public bool PlayerServing => playerServing;
        /// <summary>People ahead of the player (0 when not queued).</summary>
        public int AheadOfPlayer => playerQueued ? Mathf.Max(0, line.IndexOf(session.Player)) : 0;

        public override bool IsAvailable(GameSession s) => !playerQueued && !playerServing && PeopleInLine > 0 && !s.InputLocked;

        void Awake()
        {
            if (people == null) return;
            foreach (var p in people)
                if (p != null) { p.gameObject.SetActive(false); pool.Enqueue(p); }
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            leaveAction ??= CreateLeaveAction();
            leaveAction.Enable();
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            leaveAction?.Disable();
            if (playerQueued) LeaveLine(false);
        }

        static InputAction CreateLeaveAction()
        {
            var a = new InputAction("LeaveQueue", InputActionType.Button, "<Keyboard>/escape");
            a.AddBinding("<Gamepad>/buttonEast");
            return a;
        }

        bool IsPlayer(Transform t) => session != null && t == session.Player;

        Vector3 SlotPos(int index) => head.position + Flat(head.forward).normalized * (config.spacing * index);

        static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

        int DesiredCount(GameTime now)
        {
            if (now.Day != varianceDay)
            {
                varianceDay = now.Day;
                variance = Random.Range(-config.dailyVariance, config.dailyVariance + 1);
            }
            int m = now.MinuteOfDay;
            bool rush = false;
            if (config.rushWindows != null)
                foreach (var w in config.rushWindows)
                    if (m >= w.x && m < w.y) rush = true;
            int baseCount = rush ? config.rushPeople : config.quietPeople;
            return Mathf.Clamp(baseCount + (rush ? variance : 0), 0, people != null ? people.Length : 0);
        }

        void Update()
        {
            if (session == null || config == null || counter == null || head == null || session.Clock == null) return;
            float dt = Time.deltaTime;
            var player = session.Player;
            bool open = !DebugSuspended && counter.IsOpenAt(session.Clock.Now.MinuteOfDay);
            if (!open)
            {
                if (playerQueued) LeaveLine(true);
                ClearAll();
                playerServing = false;
                wasOpen = false;
                return;
            }

            if (playerServing && player != null && !session.InputLocked && Flat(player.position - head.position).magnitude > config.servingReleaseDistance)
                playerServing = false;

            var now = session.Clock.Now;
            int want = DesiredCount(now);
            bool jumped = Mathf.Abs(now - lastSeen) > 10; // slept, sat a class, skipped time ...
            lastSeen = now;
            if (!wasOpen || (jumped && !playerQueued))
            {
                // Opening (or arriving after a time jump): the line is already there.
                wasOpen = true;
                while (PeopleInLine < want && pool.Count > 0)
                {
                    var p = TakeFromPool();
                    p.position = SlotPos(line.Count + (playerServing ? 1 : 0));
                    line.Add(p);
                }
            }
            else
            {
                arriveTimer -= dt;
                if (arriveTimer <= 0f && PeopleInLine < want && pool.Count > 0)
                {
                    var p = TakeFromPool();
                    p.position = SlotPos(line.Count + (playerServing ? 1 : 0) + 3);
                    line.Add(p);
                    arriveTimer = Random.Range(config.arriveSeconds.x, config.arriveSeconds.y);
                }
            }

            // Walk everyone to their slot.
            int offset = playerServing ? 1 : 0;
            Quaternion faceCounter = Quaternion.LookRotation(-Flat(head.forward));
            for (int i = 0; i < line.Count; i++)
            {
                var t = line[i];
                if (IsPlayer(t)) continue;
                Step(t, SlotPos(i + offset), faceCounter, dt);
            }
            if (playerQueued && player != null)
            {
                int i = line.IndexOf(player);
                Vector3 target = SlotPos(i + offset);
                Vector3 next = Vector3.MoveTowards(player.position, new Vector3(target.x, player.position.y, target.z), config.walkSpeed * dt);
                session.TeleportPlayer(next, faceCounter.eulerAngles.y);
            }
            for (int i = leaving.Count - 1; i >= 0; i--)
            {
                var t = leaving[i];
                Vector3 to = leavingTo[i] - t.position; to.y = 0f;
                if (to.magnitude < 0.1f)
                {
                    t.gameObject.SetActive(false);
                    pool.Enqueue(t);
                    leaving.RemoveAt(i);
                    leavingTo.RemoveAt(i);
                    continue;
                }
                Step(t, leavingTo[i], Quaternion.LookRotation(to), dt);
            }
            if (tail != null) tail.position = SlotPos(line.Count + offset);

            // Serve the front of the line.
            if (line.Count == 0 || playerServing) { serveTimer = 0f; return; }
            var front = line[0];
            Vector3 gap = front.position - SlotPos(offset); gap.y = 0f;
            if (gap.magnitude > 0.08f) return;
            if (IsPlayer(front))
            {
                line.RemoveAt(0);
                playerQueued = false;
                playerServing = true;
                session.SetUiOpen(false);
                session.Toast("canteen.queue_your_turn");
                counter.Interact(session);
                return;
            }
            serveTimer += dt;
            if (serveTimer < config.serveSeconds) return;
            serveTimer = 0f;
            line.RemoveAt(0);
            float side = Random.value < 0.5f ? -1f : 1f;
            Vector3 right = Vector3.Cross(Vector3.up, Flat(head.forward).normalized);
            leaving.Add(front);
            leavingTo.Add(front.position + right * side * config.leaveDistance + Flat(head.forward).normalized * 1.5f);
        }

        void Step(Transform t, Vector3 target, Quaternion idleFacing, float dt)
        {
            target.y = t.position.y;
            Vector3 to = target - t.position;
            if (to.sqrMagnitude > 0.0004f)
            {
                t.position = Vector3.MoveTowards(t.position, target, config.walkSpeed * dt);
                t.rotation = Quaternion.Slerp(t.rotation, Quaternion.LookRotation(to), 1f - Mathf.Exp(-10f * dt));
            }
            else
                t.rotation = Quaternion.Slerp(t.rotation, idleFacing, 1f - Mathf.Exp(-6f * dt));
        }

        Transform TakeFromPool()
        {
            var p = pool.Dequeue();
            p.rotation = Quaternion.LookRotation(-Flat(head.forward));
            p.gameObject.SetActive(true);
            return p;
        }

        void ClearAll()
        {
            foreach (var t in line)
                if (!IsPlayer(t)) { t.gameObject.SetActive(false); pool.Enqueue(t); }
            foreach (var t in leaving) { t.gameObject.SetActive(false); pool.Enqueue(t); }
            line.Clear();
            leaving.Clear();
            leavingTo.Clear();
            serveTimer = 0f;
        }

        public override void Interact(GameSession s)
        {
            if (!IsAvailable(s) || s.Player == null) return;
            int ahead = PeopleInLine;
            line.Add(s.Player);
            playerQueued = true;
            s.SetUiOpen(true);
            s.Toast("canteen.queue_joined", ahead);
        }

        void LateUpdate()
        {
            if (playerQueued && leaveAction != null && leaveAction.WasPressedThisFrame())
                LeaveLine(true);
        }

        void LeaveLine(bool toast)
        {
            if (!playerQueued) return;
            playerQueued = false;
            if (session != null)
            {
                line.Remove(session.Player);
                session.SetUiOpen(false);
                if (toast) session.Toast("canteen.queue_left");
            }
        }

        /// <summary>
        /// The player walked straight up to the counter while people are waiting. Returns true when the line still
        /// blocks the counter (the cut-in was refused), false when the player may order.
        /// </summary>
        public bool BlocksCounter(GameSession s)
        {
            if (playerServing || PeopleInLine == 0 || config == null) return false;
            float chance = Mathf.Min(config.cutCaughtMax, config.cutCaughtBase + config.cutCaughtPerPerson * (PeopleInLine - 1));
            float roll = DebugCutRoll >= 0f ? DebugCutRoll : Random.value;
            if (roll < chance)
            {
                s.ModifyStats(mood: -config.cutMoodPenalty, favor: -config.cutFavorPenalty);
                s.Toast("canteen.queue_caught");
                CampusRx.Quests.QuestEvents.Raise("canteen.cut_caught");
                return true;
            }
            playerServing = true;
            s.Toast("canteen.queue_cut_ok");
            return false;
        }

#if UNITY_EDITOR
        public void Configure(GameSession owner, CanteenQueueConfig settings, CanteenCounter window, Transform front, Transform back, Transform[] students)
        {
            session = owner; config = settings; counter = window; head = front; tail = back; people = students;
        }
#endif
    }
}
