using System.Collections.Generic;
using CampusRx.Core;
using CampusRx.Interactions;
using CampusRx.Quests;
using UnityEngine;
using UnityEngine.UI;

namespace CampusRx.UI
{
    /// <summary>
    /// 校园广播站: at the times in <see cref="BroadcastConfig"/> a jingle plays and a subtitle bar reads out a short
    /// programme — opener, the next class (morning), a dish tip (noon), the club stage (evening), open side-quest
    /// requests, one random campus news item, closer. Waits while the player is busy (class, sleep), then skips.
    /// </summary>
    public sealed class CampusBroadcast : MonoBehaviour
    {
        [SerializeField] GameSession session;
        [Tooltip("Optional: adds a shower forecast to the morning broadcast.")]
        [SerializeField] CampusRx.Weather.WeatherService weather;
        [SerializeField] BroadcastConfig config;
        [SerializeField] HudStyle style;
        [SerializeField] QuestService quests;
        [SerializeField] CanteenMenu canteenMenu;
        [Tooltip("Optional: the morning broadcast mentions today's weekend activities.")]
        [SerializeField] CampusRx.Events.WeekendEvents weekend;

        readonly List<string> lines = new List<string>();
        int lineIndex = -1;
        float lineTimer;
        BroadcastConfig.Slot pendingSlot;
        float pendingWait;
        int lastDay = -1, lastSlot = -1;
        GameClock subscribed;

        AudioSource source;
        AudioClip jingle;
        Font font;
        bool ownsFont;
        GameObject bar;
        Text label, body;

        public bool IsOnAir => lineIndex >= 0;
        public int Broadcasts { get; private set; }
        public string CurrentLine => IsOnAir ? lines[lineIndex] : null;

        void Awake()
        {
            if (session == null || config == null || style == null)
            {
                Debug.LogError($"{nameof(CampusBroadcast)} on '{name}' needs Session, Config and Style.", this);
                enabled = false;
                return;
            }
            source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            jingle = config.jingleClip != null ? config.jingleClip : CampusRx.Audio.SoundSynth.BroadcastJingle(22050);
            BuildUi();
            bar.SetActive(false);
        }

        void OnEnable()
        {
            if (session == null || session.Clock == null) return;
            subscribed = session.Clock;
            subscribed.MinuteChanged += OnMinute;
        }

        void OnDisable()
        {
            if (subscribed != null) subscribed.MinuteChanged -= OnMinute;
            subscribed = null;
        }

        void OnDestroy() { if (ownsFont && font != null) Destroy(font); }

        void OnMinute(GameTime now)
        {
            if (config.slots == null) return;
            for (int i = 0; i < config.slots.Length; i++)
            {
                var s = config.slots[i];
                if (s == null || s.time.Minutes != now.MinuteOfDay) continue;
                if (lastDay == now.Day && lastSlot == i) return;
                lastDay = now.Day;
                lastSlot = i;
                pendingSlot = s;
                pendingWait = 0f;
                return;
            }
        }

        void Update()
        {
            if (pendingSlot != null && !IsOnAir)
            {
                if (session.IsBusy || session.UiOpen)
                {
                    pendingWait += Time.unscaledDeltaTime;
                    if (pendingWait > config.maxDelaySeconds) pendingSlot = null;
                }
                else
                {
                    StartBroadcast(pendingSlot);
                    pendingSlot = null;
                }
            }
            if (!IsOnAir) return;
            lineTimer += Time.deltaTime;
            if (lineTimer >= config.secondsPerLine)
            {
                lineTimer = 0f;
                lineIndex++;
                if (lineIndex >= lines.Count) { lineIndex = -1; bar.SetActive(false); return; }
                ShowLine();
            }
        }

        /// <summary>Start a broadcast for slot <paramref name="slotIndex"/> now (playtest hook and debug).</summary>
        public void BroadcastNow(int slotIndex)
        {
            if (config.slots == null || config.slots.Length == 0) return;
            StartBroadcast(config.slots[Mathf.Clamp(slotIndex, 0, config.slots.Length - 1)]);
        }

        void StartBroadcast(BroadcastConfig.Slot slot)
        {
            lines.Clear();
            if (!string.IsNullOrEmpty(slot.openerKey)) lines.Add(Loc.Get(slot.openerKey));
            var now = session.Clock.Now;
            if (slot.nextClass && session.Schedule != null && session.Schedule.TryGetNext(now, out var next, out var startsAt) && startsAt.Day == now.Day)
                lines.Add(Loc.Get("broadcast.next_class", Loc.Get(next.nameKey), Loc.Get("place." + next.placeId), next.start.hour, next.start.minute));
            if (slot.nextClass && weather != null && weather.ForecastFor(now.Day, out int rainStart, out _) && rainStart > now.MinuteOfDay - 30)
                lines.Add(Loc.Get("broadcast.rain", rainStart / 60, rainStart % 60));
            if (slot.nextClass && weekend != null && weekend.Config != null)
                foreach (var e in weekend.Config.events)
                    if (e != null && e.day == now.Weekday && now.MinuteOfDay < e.end.Minutes)
                        lines.Add(Loc.Get("broadcast.weekend", Loc.Get(e.nameKey), e.start.ToString(), e.end.ToString()));
            if (slot.canteenTip && canteenMenu != null && canteenMenu.dishes != null)
            {
                var pool = new List<Dish>();
                foreach (var d in canteenMenu.dishes)
                    if (d != null && !d.hidden && d.canteens != null && d.canteens.Length > 0 && System.Array.IndexOf(d.meals, "meal.lunch") >= 0)
                        pool.Add(d);
                if (pool.Count > 0)
                {
                    var d = pool[(now.Day * 7 + 3) % pool.Count];
                    lines.Add(Loc.Get("broadcast.canteen_tip", Loc.Get("place." + d.canteens[0]), Loc.Get(d.nameKey)));
                }
            }
            if (slot.clubTip) lines.Add(Loc.Get("broadcast.club_tip"));
            if (quests != null && config.maxQuestHints > 0)
            {
                int hints = 0;
                foreach (var p in quests.All)
                {
                    if (p.status != QuestStatus.Offered) continue;
                    var def = quests.Definition(p.id);
                    if (def == null) continue;
                    lines.Add(Loc.Get("broadcast.quest_hint", Loc.Get(def.titleKey)));
                    if (++hints >= config.maxQuestHints) break;
                }
            }
            if (config.newsKeys != null && config.newsKeys.Length > 0)
                lines.Add(Loc.Get(config.newsKeys[(now.Day * 3 + (int)now.MinuteOfDay / 60) % config.newsKeys.Length]));
            if (!string.IsNullOrEmpty(config.closerKey)) lines.Add(Loc.Get(config.closerKey));
            if (lines.Count == 0) return;

            Broadcasts++;
            lineIndex = 0;
            lineTimer = 0f;
            bar.SetActive(true);
            ShowLine();
            float vol = config.jingleVolume * GameSettings.EffectsVolume;
            if (vol > 0.001f) source.PlayOneShot(jingle, vol);
            Debug.Log($"[Campus Rx] Campus broadcast on air ({lines.Count} lines).");
        }

        void ShowLine()
        {
            label.text = Loc.Get("broadcast.label");
            body.text = lines[lineIndex];
        }

        void BuildUi()
        {
            font = UiFont.Create(style.fontNames, style.fontBaseSize, out ownsFont);
            var canvasRt = UiBuild.CreateRect("BroadcastCanvas", transform);
            var canvas = canvasRt.gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 30;
            var scaler = canvasRt.gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = style.referenceResolution;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = style.matchWidthOrHeight;
            var back = UiBuild.CreateImage("Bar", canvasRt, config.backColor);
            UiBuild.Place(back.rectTransform, new Vector2(0.5f, 0f), config.position, config.size);
            bar = back.gameObject;
            label = UiBuild.CreateText("Label", back.rectTransform, font, config.fontSize - 4, config.labelColor, TextAnchor.MiddleLeft, style);
            UiBuild.Place(label.rectTransform, new Vector2(0f, 0.5f), new Vector2(20f, 0f), new Vector2(170f, config.size.y));
            body = UiBuild.CreateText("Body", back.rectTransform, font, config.fontSize, config.textColor, TextAnchor.MiddleLeft, style);
            body.horizontalOverflow = HorizontalWrapMode.Wrap;
            UiBuild.Place(body.rectTransform, new Vector2(0f, 0.5f), new Vector2(190f, 0f), new Vector2(config.size.x - 210f, config.size.y));
        }

#if UNITY_EDITOR
        public void Configure(GameSession owner, BroadcastConfig settings, HudStyle hudStyle, QuestService questService, CanteenMenu menu)
        {
            session = owner; config = settings; style = hudStyle; quests = questService; canteenMenu = menu;
        }
#endif
    }
}
