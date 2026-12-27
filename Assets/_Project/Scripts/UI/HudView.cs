using CampusRx.Core;
using CampusRx.Player;
using UnityEngine;
using UnityEngine.UI;

namespace CampusRx.UI
{
    /// <summary>
    /// The in-game HUD: clock and class line (top-right), stats (top-left), interaction prompt (bottom-centre),
    /// toasts (top-centre) and a full-screen fade used while the session is busy.
    /// Builds its own Screen Space Overlay canvas in Awake; text is only rebuilt when an event says something changed.
    /// </summary>
    public sealed class HudView : MonoBehaviour
    {
        [SerializeField] GameSession session;
        [Tooltip("Optional: without it the interaction prompt never shows.")]
        [SerializeField] PlayerInteractor interactor;
        [SerializeField] HudStyle style;

        // Localization keys built once (not per refresh).
        readonly string[] weekdayKeys = { "weekday.0", "weekday.1", "weekday.2", "weekday.3", "weekday.4", "weekday.5", "weekday.6" };

        Font font;
        bool ownsFont;
        bool built;
        GameClock subscribedClock;

        Text clockText;
        Text weekText;
        Text classText;
        Text creditsText;
        Text energyText;
        Image energyFill;
        Text moodText;
        Text moneyText;
        RectTransform promptBox;
        Text promptText;
        Image fadeImage;
        ToastStack toasts;

        float fadeAlpha;
        float fadeTarget;

        void Awake()
        {
            if (session == null || style == null)
            {
                Debug.LogError($"{nameof(HudView)} on '{name}' needs Session and Style assigned.", this);
                enabled = false;
                return;
            }
            Build();
        }

        void OnEnable()
        {
            if (!built)
                return;
            subscribedClock = session.Clock;
            if (subscribedClock != null)
            {
                subscribedClock.MinuteChanged += OnMinuteChanged;
                subscribedClock.Jumped += OnJumped;
                subscribedClock.PeriodChanged += OnPeriodChanged;
            }
            session.StatsChanged += RefreshStats;
            session.ToastRequested += OnToastRequested;
            session.BusyChanged += OnBusyChanged;
            if (interactor != null)
                interactor.CurrentChanged += OnInteractableChanged;
            Loc.LanguageChanged += RefreshAll;

            fadeTarget = session.IsBusy ? 1f : 0f;
            RefreshAll();
        }

        void OnDisable()
        {
            if (!built)
                return;
            if (subscribedClock != null)
            {
                subscribedClock.MinuteChanged -= OnMinuteChanged;
                subscribedClock.Jumped -= OnJumped;
                subscribedClock.PeriodChanged -= OnPeriodChanged;
                subscribedClock = null;
            }
            session.StatsChanged -= RefreshStats;
            session.ToastRequested -= OnToastRequested;
            session.BusyChanged -= OnBusyChanged;
            if (interactor != null)
                interactor.CurrentChanged -= OnInteractableChanged;
            Loc.LanguageChanged -= RefreshAll;
        }

        void Start()
        {
            // Loc is initialised by GameSession.Awake; refresh again once every Awake has run.
            if (built)
                RefreshAll();
        }

        void OnDestroy()
        {
            if (ownsFont && font != null)
                Destroy(font);
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            toasts.Tick(dt, session != null ? session.ToastSideOffset : 0f);

            if (fadeAlpha != fadeTarget)
            {
                fadeAlpha = Mathf.MoveTowards(fadeAlpha, fadeTarget, dt / style.fadeSeconds);
                ApplyFade();
            }
        }

        // ------------------------------------------------------------------ events

        void OnMinuteChanged(GameTime _) => RefreshTime();
        void OnJumped(GameTime from, GameTime to) => RefreshTime();
        void OnPeriodChanged(DayPeriod _) => RefreshTime();
        void OnToastRequested(string message) => toasts.Push(message);
        void OnBusyChanged(bool busy) => fadeTarget = busy ? 1f : 0f;
        void OnInteractableChanged(Interactable _) => RefreshPrompt();

        void RefreshAll()
        {
            RefreshTime();
            RefreshStats();
            RefreshPrompt();
        }

        // ------------------------------------------------------------------ refresh (event-driven only)

        void RefreshTime()
        {
            var clock = session.Clock;
            if (clock == null || !Loc.IsReady)
                return;
            var now = clock.Now;
            clockText.text = Loc.Get("hud.clock", Loc.Get(weekdayKeys[(int)now.Weekday]), now.Hour, now.Minute);

            var period = clock.CurrentPeriod;
            weekText.text = period != null
                ? Loc.Get("hud.week_period", now.Week, Loc.Get(period.nameKey))
                : Loc.Get("hud.week", now.Week);

            classText.text = BuildClassLine(now);
        }

        string BuildClassLine(GameTime now)
        {
            var schedule = session.Schedule;
            if (schedule == null)
                return "";
            if (schedule.TryGetCurrent(now, out var current))
                return Loc.Get("hud.class_now", Loc.Get(current.nameKey), Loc.Get("place." + current.placeId));
            if (schedule.TryGetNext(now, out var next, out var startsAt))
            {
                string day;
                if (startsAt.Day == now.Day)
                    day = Loc.Get("hud.today");
                else if (startsAt.Day == now.Day + 1)
                    day = Loc.Get("hud.tomorrow");
                else
                    day = Loc.Get(weekdayKeys[(int)startsAt.Weekday]);
                return Loc.Get("hud.class_next", Loc.Get(next.nameKey), Loc.Get("place." + next.placeId),
                    day, startsAt.Hour, startsAt.Minute);
            }
            return "";
        }

        void RefreshStats()
        {
            var stats = session.Stats;
            if (stats == null || !Loc.IsReady)
                return;
            var config = session.StatsConfig;
            float maxEnergy = config != null ? config.maxEnergy : Mathf.Max(1f, stats.energy);

            creditsText.text = Loc.Get("hud.stat_credits", stats.credits);
            energyText.text = Loc.Get("hud.stat_energy", Mathf.RoundToInt(stats.energy), Mathf.RoundToInt(maxEnergy));
            string ill = CampusRx.Health.SicknessService.CurrentNameKey;
            moodText.text = Loc.Get("hud.stat_mood", Mathf.RoundToInt(stats.mood)) + (ill != null ? Loc.Get("health.hud", Loc.Get(ill)) : "");
            moneyText.text = Loc.Get("hud.stat_money", stats.money);

            float fraction = maxEnergy > 0f ? Mathf.Clamp01(stats.energy / maxEnergy) : 0f;
            var fill = energyFill.rectTransform;
            fill.anchorMax = new Vector2(fraction, 1f);
            bool low = config != null && stats.energy <= config.lowEnergyWarning;
            energyFill.color = low ? style.energyBarLowColor : style.energyBarColor;
        }

        void RefreshPrompt()
        {
            var target = interactor != null ? interactor.Current : null;
            if (target == null || !Loc.IsReady)
            {
                promptBox.gameObject.SetActive(false);
                return;
            }
            promptBox.gameObject.SetActive(true);
            promptText.text = Loc.Get("hud.prompt", Loc.Get(target.PromptKey));
            promptBox.sizeDelta = new Vector2(promptText.preferredWidth + style.boxPadding.x * 2f, promptBox.sizeDelta.y);
        }

        void ApplyFade()
        {
            var c = style.fadeColor;
            c.a *= fadeAlpha;
            fadeImage.color = c;
            fadeImage.enabled = fadeAlpha > 0f;
        }

        // ------------------------------------------------------------------ build

        void Build()
        {
            font = UiFont.Create(style.fontNames, style.fontBaseSize, out ownsFont);

            var root = UiBuild.CreateRect("HudCanvas", transform);
            var canvas = root.gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = style.sortingOrder;
            var scaler = root.gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = style.referenceResolution;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = style.matchWidthOrHeight;
            // No GraphicRaycaster: the HUD never takes clicks.

            BuildClock(root);
            BuildStats(root);
            BuildPrompt(root);

            // Fade sits above the HUD but below toasts, so "you slept" messages stay readable on black.
            fadeImage = UiBuild.CreateImage("Fade", root, style.fadeColor);
            UiBuild.Stretch(fadeImage.rectTransform);
            fadeAlpha = 0f;
            fadeTarget = 0f;
            ApplyFade();

            var toastRoot = UiBuild.CreateRect("Toasts", root);
            UiBuild.Stretch(toastRoot);
            toasts = new ToastStack(toastRoot, font, style);

            built = true;
        }

        void BuildClock(RectTransform root)
        {
            var anchor = new Vector2(1f, 1f);
            float x = -style.screenMargin.x;
            float y = -style.screenMargin.y;
            clockText = Line("Clock", root, anchor, x, ref y, style.clockWidth, style.clockFontSize, style.textColor, TextAnchor.UpperRight);
            weekText = Line("Week", root, anchor, x, ref y, style.clockWidth, style.weekFontSize, style.textColor, TextAnchor.UpperRight);
            classText = Line("ClassLine", root, anchor, x, ref y, style.clockWidth, style.classLineFontSize, style.classLineColor, TextAnchor.UpperRight);
        }

        void BuildStats(RectTransform root)
        {
            var anchor = new Vector2(0f, 1f);
            float x = style.screenMargin.x;
            float y = -style.screenMargin.y;
            float w = style.statsWidth;
            int size = style.statsFontSize;
            creditsText = Line("Credits", root, anchor, x, ref y, w, size, style.textColor, TextAnchor.UpperLeft);
            energyText = Line("Energy", root, anchor, x, ref y, w, size, style.textColor, TextAnchor.UpperLeft);

            var back = UiBuild.CreateImage("EnergyBar", root, style.energyBarBackColor);
            y -= style.energyBarGap;
            UiBuild.Place(back.rectTransform, anchor, new Vector2(x, y), new Vector2(w, style.energyBarHeight));
            y -= style.energyBarHeight + style.energyBarGap * 2f;
            energyFill = UiBuild.CreateImage("Fill", back.rectTransform, style.energyBarColor);
            var fill = energyFill.rectTransform;
            fill.anchorMin = Vector2.zero;
            fill.anchorMax = Vector2.one;
            fill.pivot = new Vector2(0f, 0.5f);
            fill.offsetMin = Vector2.zero;
            fill.offsetMax = Vector2.zero;

            moodText = Line("Mood", root, anchor, x, ref y, w, size, style.textColor, TextAnchor.UpperLeft);
            moneyText = Line("Money", root, anchor, x, ref y, w, size, style.textColor, TextAnchor.UpperLeft);
        }

        void BuildPrompt(RectTransform root)
        {
            var back = UiBuild.CreateImage("Prompt", root, style.promptBackColor);
            promptBox = back.rectTransform;
            float height = style.promptFontSize * style.lineHeight + style.boxPadding.y * 2f;
            UiBuild.Place(promptBox, new Vector2(0.5f, 0f), new Vector2(0f, style.promptBottomOffset), new Vector2(200f, height));
            promptText = UiBuild.CreateText("Text", promptBox, font, style.promptFontSize, style.promptColor, TextAnchor.MiddleCenter, style);
            UiBuild.Stretch(promptText.rectTransform);
            promptBox.gameObject.SetActive(false);
        }

        /// <summary>One text line anchored at a screen corner; moves <paramref name="y"/> down by its height.</summary>
        Text Line(string label, RectTransform root, Vector2 anchor, float x, ref float y, float width, int size, Color color, TextAnchor align)
        {
            var text = UiBuild.CreateText(label, root, font, size, color, align, style);
            float height = size * style.lineHeight;
            UiBuild.Place(text.rectTransform, anchor, new Vector2(x, y), new Vector2(width, height));
            y -= height;
            return text;
        }
    }
}
