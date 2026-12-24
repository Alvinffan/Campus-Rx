using CampusRx.Core;
using CampusRx.Quests;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;

namespace CampusRx.UI
{
    /// <summary>
    /// 导航: a glowing arrow line on the ground along the NavMesh path to where the player should go — the class that
    /// is running or about to start, otherwise the errand / quest target the phone map highlights. N (or d-pad up)
    /// toggles it; the setting is GameSettings.NavigationLine. Hidden near the target, inside the target building and
    /// while a UI is open.
    /// </summary>
    public sealed class NavigationGuide : MonoBehaviour
    {
        [SerializeField] GameSession session;
        [SerializeField] QuestService quests;
        [SerializeField] NavigationConfig config;
        [SerializeField] LineRenderer line;

        const int MaxPoints = 400;
        readonly Vector3[] corners = new Vector3[64];
        readonly Vector3[] points = new Vector3[MaxPoints];
        NavMeshPath path;
        InputAction toggleAction;
        Material material;
        float refreshTimer, scroll;
        int count;
        string targetPlace;
        Vector3 targetPos;
        bool hasTarget, targetIsManual;

        /// <summary>Place id the line currently leads to (null = none).</summary>
        public string TargetPlaceId => hasTarget ? targetPlace : null;
        public bool TargetIsManual => hasTarget && targetIsManual;
        public Vector3 TargetPosition => targetPos;
        public bool HasTarget => hasTarget;
        public bool LineVisible => line != null && line.enabled;
        public int PointCount => count;

        void Awake()
        {
            path = new NavMeshPath();
            if (line != null)
            {
                material = line.material; // own instance for scrolling
                line.positionCount = 0;
                line.enabled = false;
            }
        }

        void OnEnable()
        {
            if (config == null) return;
            if (toggleAction == null)
            {
                toggleAction = new InputAction("ToggleNavigation", InputActionType.Button, KeyBindings.Path("nav", config.toggleBinding));
                if (!string.IsNullOrEmpty(config.toggleBindingGamepad)) toggleAction.AddBinding(config.toggleBindingGamepad);
            }
            toggleAction.Enable();
            KeyBindings.Changed += Rebind;
        }

        void Rebind() => toggleAction?.ApplyBindingOverride(0, KeyBindings.Path("nav", config.toggleBinding));

        void OnDisable()
        {
            KeyBindings.Changed -= Rebind;
            toggleAction?.Disable();
        }

        void OnDestroy()
        {
            if (material != null) Destroy(material);
            toggleAction?.Dispose();
        }

        void Update()
        {
            if (session == null || config == null || line == null || session.Player == null || session.Clock == null) return;
            if (toggleAction != null && toggleAction.WasPressedThisFrame() && !session.InputLocked)
            {
                GameSettings.NavigationLine = !GameSettings.NavigationLine;
                GameSettings.Save();
                session.Toast(GameSettings.NavigationLine ? "nav.on" : "nav.off");
                refreshTimer = 0f;
            }

            refreshTimer -= Time.deltaTime;
            if (refreshTimer <= 0f)
            {
                refreshTimer = config.refreshSeconds;
                Rebuild();
            }
            bool show = (GameSettings.NavigationLine || targetIsManual) && hasTarget && count >= 2 && !session.InputLocked;
            if (line.enabled != show) line.enabled = show;
            if (show && material != null)
            {
                scroll = Mathf.Repeat(scroll - config.scrollSpeed * Time.deltaTime, 1f);
                material.SetTextureOffset("_BaseMap", new Vector2(scroll, 0f));
                material.SetTextureOffset("_MainTex", new Vector2(scroll, 0f));
            }
        }

        /// <summary>Pick the target and recompute the path.</summary>
        public void Rebuild()
        {
            count = 0;
            hasTarget = PickTarget(out targetPlace, out targetPos);
            if (!hasTarget || (!GameSettings.NavigationLine && !targetIsManual)) { line.positionCount = 0; return; }
            Vector3 from = session.Player.position;
            Vector3 flat = targetPos - from; flat.y = 0f;
            bool arrived = flat.magnitude < config.hideWithin
                           || (session.Campus != null && session.Campus.TryGet(targetPlace, out var place) && place.ContainsPoint(from));
            if (arrived)
            {
                if (targetIsManual)
                {
                    session.ClearManualNavigation();
                    session.Toast("map.arrived");
                }
                hasTarget = false; line.positionCount = 0; return;
            }
            if (!NavMesh.SamplePosition(from, out var a, 3f, NavMesh.AllAreas) ||
                !NavMesh.SamplePosition(targetPos, out var b, 5f, NavMesh.AllAreas) ||
                !NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, path) || path.status == NavMeshPathStatus.PathInvalid)
            {
                line.positionCount = 0;
                return;
            }
            int n = path.GetCornersNonAlloc(corners);
            // Resample every sampleSpacing metres onto the NavMesh so the line follows arched bridges and slopes.
            float skip = config.startAhead;
            for (int i = 1; i < n && count < MaxPoints; i++)
            {
                Vector3 p0 = corners[i - 1], p1 = corners[i];
                float len = Vector3.Distance(p0, p1);
                if (len < 0.01f) continue;
                int steps = Mathf.Max(1, Mathf.CeilToInt(len / config.sampleSpacing));
                for (int k = (count == 0 ? 0 : 1); k <= steps && count < MaxPoints; k++)
                {
                    float d = len * k / steps;
                    if (skip > 0f) { if (d < skip) continue; skip = 0f; }
                    Vector3 p = Vector3.Lerp(p0, p1, (float)k / steps);
                    if (NavMesh.SamplePosition(p, out var hit, 1.5f, NavMesh.AllAreas)) p.y = hit.position.y;
                    points[count++] = p + Vector3.up * config.heightOffset;
                }
                skip = Mathf.Max(0f, skip - len);
            }
            line.positionCount = count;
            line.SetPositions(points);
            line.widthMultiplier = config.width;
            float total = 0f;
            for (int i = 1; i < count; i++) total += Vector3.Distance(points[i - 1], points[i]);
            if (material != null) material.SetTextureScale("_BaseMap", new Vector2(Mathf.Max(1f, total * config.arrowsPerMetre), 1f));
            if (material != null) material.SetTextureScale("_MainTex", new Vector2(Mathf.Max(1f, total * config.arrowsPerMetre), 1f));
        }

        bool PickTarget(out string placeId, out Vector3 position)
        {
            placeId = null; position = default;
            targetIsManual = false;
            // Picked on the big map: first, until reached or cleared.
            if (session.ManualNavigationPoint.HasValue)
            {
                position = session.ManualNavigationPoint.Value;
                targetIsManual = true;
                return true;
            }
            if (!string.IsNullOrEmpty(session.ManualNavigationPlaceId) && Place(session.ManualNavigationPlaceId, out position))
            {
                placeId = session.ManualNavigationPlaceId;
                targetIsManual = true;
                return true;
            }
            var now = session.Clock.Now;
            var schedule = session.Schedule;
            if (schedule != null)
            {
                if (schedule.TryGetCurrent(now, out var current) && Place(current.placeId, out position)) { placeId = current.placeId; return true; }
                if (schedule.TryGetNext(now, out var next, out var startsAt) && startsAt - now <= config.classLeadMinutes && Place(next.placeId, out position))
                {
                    placeId = next.placeId; return true;
                }
            }
            string nav = session.NavigationTargetId;
            if (string.IsNullOrEmpty(nav)) return false;
            placeId = nav;
            if (quests != null && quests.TryGetSpotPosition(out var spot)) { position = spot; return true; }
            return Place(nav, out position);
        }

        bool Place(string id, out Vector3 position)
        {
            position = default;
            if (session.Campus == null || string.IsNullOrEmpty(id) || !session.Campus.TryGet(id, out var place)) return false;
            position = place.Entrance;
            return true;
        }

#if UNITY_EDITOR
        public void Configure(GameSession owner, QuestService questService, NavigationConfig settings, LineRenderer renderer)
        {
            session = owner; quests = questService; config = settings; line = renderer;
        }
#endif
    }
}
