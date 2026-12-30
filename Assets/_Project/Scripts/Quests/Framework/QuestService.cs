using System;
using System.Collections.Generic;
using CampusRx.Core;
using CampusRx.Phone;
using UnityEngine;

namespace CampusRx.Quests
{
    /// <summary>
    /// Side quests (DESIGN.md 任务系统): a quest is offered by a phone message at its time, accepted in the phone's
    /// 任务 app, then each step is done in order — use a floating marker at a campus place, or let something happen
    /// in the world (<see cref="QuestEvents"/>). Finishing pays the reward and the giver says thanks.
    /// The tracked quest (first active one) drives the phone map highlight.
    /// </summary>
    public sealed class QuestService : MonoBehaviour
    {
        [SerializeField] GameSession session;
        [SerializeField] PhoneService phone;
        [SerializeField] SaveService saveService;
        [SerializeField] QuestConfig config;
        [Tooltip("Collect steps read the found counts here (optional).")]
        [SerializeField] CampusRx.Exploration.CollectibleService collectibles;

        readonly List<QuestProgress> progress = new List<QuestProgress>();
        readonly Dictionary<string, QuestDefinition> defs = new Dictionary<string, QuestDefinition>();
        GameClock subscribedClock;
        QuestSpot spot;
        string spotQuestId;
        int spotStep = -1;
        // Main-story marker (only while the regular marker follows a side quest).
        QuestSpot mainSpot;
        string mainSpotQuestId;
        int mainSpotStep = -1;

        /// <summary>Raised whenever any quest changes (offered, accepted, step done, completed).</summary>
        public event Action Changed;

        public IReadOnlyList<QuestProgress> All => progress;

        public QuestDefinition Definition(string id) => id != null && defs.TryGetValue(id, out var d) ? d : null;

        public QuestProgress Get(string id)
        {
            for (int i = 0; i < progress.Count; i++)
                if (progress[i].id == id) return progress[i];
            return null;
        }

        /// <summary>The quest the map and markers follow: the earliest accepted one.</summary>
        public QuestProgress Tracked
        {
            get
            {
                for (int i = 0; i < progress.Count; i++)
                    if (progress[i].status == QuestStatus.Active) return progress[i];
                return null;
            }
        }

        public QuestStep CurrentStep(QuestProgress p)
        {
            var def = p != null ? Definition(p.id) : null;
            if (def == null || p.step < 0 || p.step >= def.steps.Length) return null;
            return def.steps[p.step];
        }

        // ------------------------------------------------------------------ lifecycle

        void Awake()
        {
            if (session == null || phone == null || config == null)
            {
                Debug.LogError($"[Campus Rx] {nameof(QuestService)} on '{name}' is missing references.", this);
                enabled = false;
                return;
            }
            foreach (var def in config.quests)
            {
                if (def == null || string.IsNullOrEmpty(def.id)) continue;
                defs[def.id] = def;
                progress.Add(new QuestProgress { id = def.id, status = QuestStatus.NotOffered });
            }
        }

        void OnEnable()
        {
            QuestEvents.Raised += OnWorldEvent;
            if (saveService != null)
            {
                saveService.Saving += OnSaving;
                saveService.Loaded += OnLoaded;
            }
            subscribedClock = session != null ? session.Clock : null;
            if (subscribedClock != null)
            {
                subscribedClock.MinuteChanged += OnMinute;
                subscribedClock.Jumped += OnJumped;
            }
        }

        void OnDisable()
        {
            QuestEvents.Raised -= OnWorldEvent;
            if (saveService != null)
            {
                saveService.Saving -= OnSaving;
                saveService.Loaded -= OnLoaded;
            }
            if (subscribedClock != null)
            {
                subscribedClock.MinuteChanged -= OnMinute;
                subscribedClock.Jumped -= OnJumped;
                subscribedClock = null;
            }
        }

        void Start()
        {
            if (session.Clock != null) OnMinute(session.Clock.Now);
            SyncWorld();
        }

        // ------------------------------------------------------------------ offering

        void OnJumped(GameTime from, GameTime to) => OnMinute(to);

        /// <summary>Tests (full playtest): offer side quests as soon as they are due, no pacing.</summary>
        public bool DebugNoPacing { get; set; }

        int lastSideOffer = int.MinValue / 2; // game-minute stamp of the last side-quest offer (pacing, not saved)

        void OnMinute(GameTime now)
        {
            int stamp = now.Day * 1440 + now.MinuteOfDay;
            for (int i = 0; i < progress.Count; i++)
            {
                var p = progress[i];
                if (p.status != QuestStatus.NotOffered) continue;
                var def = defs[p.id];
                if (!string.IsNullOrEmpty(def.requiresQuestId) && Get(def.requiresQuestId)?.status != QuestStatus.Completed) continue;
                bool due = now.Day > def.offerDay || (now.Day == def.offerDay && now.MinuteOfDay >= def.offerAt.Minutes);
                if (!due) continue;
                if (!def.mainStory && !DebugNoPacing)
                {
                    // 开局节奏: one side offer at a time, never mid-class / asleep, nothing before the first class on day one.
                    if (session.IsBusy || HoldFirstDay(now) || (config != null && stamp - lastSideOffer < config.sideOfferGapMinutes)) continue;
                    lastSideOffer = stamp;
                }
                Offer(p, def);
            }
        }

        bool HoldFirstDay(GameTime now)
        {
            if (now.Day != 0 || config == null || now.MinuteOfDay >= config.firstDayHoldUntil.Minutes) return false;
            return saveService == null || saveService.Attendance.Records.Count == 0;
        }

        void Offer(QuestProgress p, QuestDefinition def)
        {
            p.status = QuestStatus.Offered;
            phone.Post(def.phoneThread, def.senderKey, def.offerTextKey);
            // The main story is accepted at once: one toast instead of 新任务 + 已接受.
            if (def.mainStory) session.Toast("quest.toast.main", Loc.Get(def.titleKey));
            else session.Toast("quest.toast.offered", Loc.Get(def.titleKey));
            Changed?.Invoke();
            if (def.mainStory) Accept(def.id, silent: true);
        }

        // ------------------------------------------------------------------ player actions

        /// <summary>Accept an offered quest (phone 任务 app). False if it can't be accepted now.</summary>
        public bool Accept(string id) => Accept(id, false);

        bool Accept(string id, bool silent)
        {
            var p = Get(id);
            if (p == null || p.status != QuestStatus.Offered) return false;
            p.status = QuestStatus.Active;
            p.step = 0;
            p.count = 0;
            if (!silent) session.Toast("quest.toast.accepted", Loc.Get(defs[id].titleKey));
            SyncWorld();
            Changed?.Invoke();
            CheckCollect(p);
            return true;
        }

        /// <summary>Called by the marker of an InteractAtPlace step.</summary>
        public void UseSpot(string id)
        {
            var p = Get(id);
            var step = CurrentStep(p);
            if (p == null || p.status != QuestStatus.Active || step == null || step.kind != QuestStepKind.InteractAtPlace) return;
            if (!string.IsNullOrEmpty(step.doneToastKey)) session.Toast(step.doneToastKey);
            Advance(p);
        }

        /// <summary>Collect steps finish as soon as enough of the set has been found (also finds made before the step).</summary>
        void CheckCollect(QuestProgress p)
        {
            var step = CurrentStep(p);
            if (p == null || p.status != QuestStatus.Active || step == null || step.kind != QuestStepKind.Collect || collectibles == null) return;
            p.count = collectibles.Count(step.eventId);
            if (p.count >= step.count) Advance(p);
        }

        void OnWorldEvent(string eventId)
        {
            if (eventId.StartsWith("collect.", StringComparison.Ordinal))
                for (int i = 0; i < progress.Count; i++)
                {
                    var p = progress[i];
                    var step = CurrentStep(p);
                    if (p.status != QuestStatus.Active || step == null || step.kind != QuestStepKind.Collect || eventId != "collect." + step.eventId) continue;
                    CheckCollect(p);
                    if (p.status == QuestStatus.Active && CurrentStep(p) == step)
                        session.Toast("quest.toast.progress", Loc.Get(step.objectiveKey), p.count, step.count);
                    Changed?.Invoke();
                }
            bool changed = false;
            for (int i = 0; i < progress.Count; i++)
            {
                var p = progress[i];
                if (p.status != QuestStatus.Active) continue;
                var step = CurrentStep(p);
                if (step == null || step.kind != QuestStepKind.Event || step.eventId != eventId) continue;
                p.count++;
                changed = true;
                if (p.count >= step.count) Advance(p);
                else session.Toast("quest.toast.progress", Loc.Get(step.objectiveKey), p.count, step.count);
            }
            if (changed) Changed?.Invoke();
        }

        void Advance(QuestProgress p)
        {
            var def = defs[p.id];
            p.step++;
            p.count = 0;
            if (p.step >= def.steps.Length)
            {
                Complete(p, def);
                return;
            }
            session.Toast("quest.toast.next", Loc.Get(def.steps[p.step].objectiveKey));
            SyncWorld();
            Changed?.Invoke();
            CheckCollect(p);
        }

        void Complete(QuestProgress p, QuestDefinition def)
        {
            p.status = QuestStatus.Completed;
            var r = def.reward;
            session.ModifyStats(credits: r.credits, energy: r.energy, mood: r.mood, money: r.money, notify: false, favor: r.favor);
            session.Toast("quest.toast.completed", Loc.Get(def.titleKey), RewardText(r));
            QuestEvents.Raise("quest.completed");
            if (!string.IsNullOrEmpty(def.thanksTextKey))
                phone.Post(def.phoneThread, def.senderKey, def.thanksTextKey);
            QuestEvents.Raise("quest.completed." + def.id);
            SyncWorld();
            Changed?.Invoke();
            if (session.Clock != null) OnMinute(session.Clock.Now); // the next chapter may be waiting for this one
        }

        /// <summary>"+3 心情 · +2 人情" style summary for toasts and the phone.</summary>
        public static string RewardText(QuestReward r)
        {
            var parts = new List<string>(5);
            if (r.credits != 0) parts.Add(Loc.Get("quest.reward.credits", Signed(r.credits)));
            if (r.money != 0) parts.Add(Loc.Get("quest.reward.money", Signed(r.money)));
            if (Mathf.Abs(r.mood) > 0.01f) parts.Add(Loc.Get("quest.reward.mood", Signed(Mathf.RoundToInt(r.mood))));
            if (Mathf.Abs(r.energy) > 0.01f) parts.Add(Loc.Get("quest.reward.energy", Signed(Mathf.RoundToInt(r.energy))));
            if (r.favor != 0) parts.Add(Loc.Get("quest.reward.favor", Signed(r.favor)));
            return string.Join(" · ", parts);
        }

        static string Signed(int v) => v > 0 ? "+" + v : v.ToString();

        // ------------------------------------------------------------------ world: marker + map

        /// <summary>
        /// The quest the marker and map follow: the earliest active quest whose current step is at a place
        /// (an Event step such as petting cats has no place, so it must not hide later quests' markers).
        /// </summary>
        QuestProgress PlaceTracked
        {
            get
            {
                for (int i = 0; i < progress.Count; i++)
                {
                    if (progress[i].status != QuestStatus.Active) continue;
                    var st = CurrentStep(progress[i]);
                    if (st != null && st.kind == QuestStepKind.InteractAtPlace) return progress[i];
                }
                return Tracked;
            }
        }

        /// <summary>Put the marker at the tracked quest's place and point the phone map at it.</summary>
        void SyncWorld()
        {
            var tracked = PlaceTracked;
            var step = CurrentStep(tracked);
            bool wantSpot = step != null && step.kind == QuestStepKind.InteractAtPlace;

            if (!wantSpot || tracked.id != spotQuestId || tracked.step != spotStep)
                RemoveSpot();

            if (wantSpot && spot == null && session.Campus != null && session.Campus.TryGet(step.placeId, out var place))
            {
                spot = CreateSpot(tracked, step, place, config.markerMaterial, 0f);
                spotQuestId = tracked.id;
                spotStep = tracked.step;
            }

            // 主线 keeps its own marker while a side quest holds the regular one.
            var main = MainPlaceTracked;
            var mainStep = CurrentStep(main);
            bool wantMain = main != null && mainStep != null && main.id != SpotQuestId;
            if (!wantMain || main.id != mainSpotQuestId || main.step != mainSpotStep)
                RemoveMainSpot();
            if (wantMain && mainSpot == null && session.Campus != null && session.Campus.TryGet(mainStep.placeId, out var mainPlace))
            {
                bool samePlace = wantSpot && step.placeId == mainStep.placeId;
                mainSpot = CreateSpot(main, mainStep, mainPlace, config.mainMarkerMaterial != null ? config.mainMarkerMaterial : config.markerMaterial,
                    samePlace ? config.mainMarkerSideOffset : 0f);
                mainSpotQuestId = main.id;
                mainSpotStep = main.step;
            }

            if (wantSpot) session.NavigationTargetId = step.placeId;
            else if (session.NavigationTargetId != null && IsQuestPlace(session.NavigationTargetId)) session.NavigationTargetId = null;
        }

        /// <summary>Earliest active main-story quest whose current step is at a place.</summary>
        QuestProgress MainPlaceTracked
        {
            get
            {
                for (int i = 0; i < progress.Count; i++)
                {
                    if (progress[i].status != QuestStatus.Active) continue;
                    var def = Definition(progress[i].id);
                    if (def == null || !def.mainStory) continue;
                    var st = CurrentStep(progress[i]);
                    if (st != null && st.kind == QuestStepKind.InteractAtPlace) return progress[i];
                }
                return null;
            }
        }

        void RemoveMainSpot()
        {
            if (mainSpot != null) Destroy(mainSpot.gameObject);
            mainSpot = null;
            mainSpotQuestId = null;
            mainSpotStep = -1;
        }

        /// <summary>Quest whose main-story marker is up (null = none).</summary>
        public string MainSpotQuestId => mainSpot != null ? mainSpotQuestId : null;

        bool IsQuestPlace(string placeId)
        {
            foreach (var def in defs.Values)
                foreach (var s in def.steps)
                    if (s.placeId == placeId) return true;
            return false;
        }

        QuestSpot CreateSpot(QuestProgress p, QuestStep step, CampusPlace place, Material material, float sideOffset)
        {
            Vector3 entrance = place.Entrance;
            Vector3 away = entrance - place.transform.position;
            away.y = 0f;
            Vector3 pos = away.sqrMagnitude > 0.01f ? entrance + away.normalized * config.markerOutset : entrance;
            if (sideOffset != 0f && away.sqrMagnitude > 0.01f)
                pos += Vector3.Cross(Vector3.up, away.normalized) * sideOffset;

            var root = new GameObject($"QuestSpot_{p.id}_{p.step}");
            root.transform.SetParent(transform, false);
            root.transform.position = pos;

            var visual = GameObject.CreatePrimitive(PrimitiveType.Cube);
            visual.name = "Marker";
            Destroy(visual.GetComponent<Collider>());
            visual.transform.SetParent(root.transform, false);
            visual.transform.localPosition = Vector3.up * config.markerHeight;
            visual.transform.localRotation = Quaternion.Euler(45f, 0f, 45f);
            visual.transform.localScale = Vector3.one * config.markerSize;
            if (material != null) visual.GetComponent<Renderer>().sharedMaterial = material;

            var created = root.AddComponent<QuestSpot>();
            created.Init(this, p.id, step.promptKey, visual.transform, config.markerSpinDegreesPerSecond, config.markerBobAmplitude);
            return created;
        }

        void RemoveSpot()
        {
            if (spot != null) Destroy(spot.gameObject);
            spot = null;
            spotQuestId = null;
            spotStep = -1;
        }

        /// <summary>Quest whose marker is up (null = none).</summary>
        public string SpotQuestId => spot != null ? spotQuestId : null;

        /// <summary>Where the current marker is (tests / automation). False when there is none.</summary>
        public bool TryGetSpotPosition(out Vector3 position)
        {
            position = spot != null ? spot.Position : default;
            return spot != null;
        }

        // ------------------------------------------------------------------ save

        void OnSaving(SaveData data)
        {
            data.quests = new List<QuestProgress>(progress.Count);
            foreach (var p in progress)
                data.quests.Add(new QuestProgress { id = p.id, status = p.status, step = p.step, count = p.count });
        }

        void OnLoaded(SaveData data)
        {
            foreach (var p in progress)
            {
                p.status = QuestStatus.NotOffered;
                p.step = 0;
                p.count = 0;
            }
            if (data.quests != null)
                foreach (var saved in data.quests)
                {
                    var p = Get(saved.id);
                    if (p == null) continue; // quest removed from the game
                    p.status = saved.status;
                    p.step = Mathf.Clamp(saved.step, 0, Mathf.Max(0, defs[p.id].steps.Length - 1));
                    p.count = saved.count;
                }
            SyncWorld();
            Changed?.Invoke();
        }

#if UNITY_EDITOR
        public void SetCollectibles(CampusRx.Exploration.CollectibleService service) => collectibles = service;

        public void Configure(GameSession owner, PhoneService phoneService, SaveService save, QuestConfig settings)
        {
            session = owner; phone = phoneService; saveService = save; config = settings;
        }
#endif
    }
}
