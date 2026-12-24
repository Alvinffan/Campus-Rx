using CampusRx.Core;
using CampusRx.Player;
using CampusRx.Quests;
using CampusRx.UI;
using UnityEngine;
using UnityEngine.UI;

namespace CampusRx.Tutorial
{
    /// <summary>
    /// 新手引导: a hint panel at the top of the screen walks a new player through
    /// move → open the phone → interact (E) → attend a class → free time. Each step finishes on what the player
    /// actually does (distance walked, <see cref="GameSession.UiOpenChanged"/>, <see cref="PlayerInteractor.Interacted"/>,
    /// the "class.attend" world event). Progress is saved in SaveData.flags; a new game starts it again.
    /// </summary>
    public sealed class TutorialGuide : MonoBehaviour
    {
        public enum Step { Move, Phone, Interact, Class, Done, Finished }

        [SerializeField] GameSession session;
        [SerializeField] TutorialConfig config;
        [SerializeField] HudStyle style;
        [SerializeField] PlayerInteractor interactor;
        [SerializeField] SaveService save;

        const string FlagPrefix = "tutorial.step.";
        static readonly string[] HintKeys =
        {
            "tutorial.hint.move", "tutorial.hint.phone", "tutorial.hint.interact", "tutorial.hint.class", "tutorial.hint.done",
        };

        Step step;
        float walked;
        Vector3 lastPos;
        bool hasLastPos;
        float showAt;
        float hideAt = -1f;
        bool shown;

        Font font;
        bool ownsFont;
        CanvasGroup group;
        Text titleText;
        Text bodyText;

        public Step Current => step;

        void Awake()
        {
            if (session == null || config == null || style == null)
            {
                Debug.LogError($"{nameof(TutorialGuide)} on '{name}' needs Session, Config and Style assigned.", this);
                enabled = false;
                return;
            }
            step = config.enabled ? Step.Move : Step.Finished;
            BuildUi();
        }

        void OnEnable()
        {
            if (session == null || config == null)
                return;
            session.UiOpenChanged += OnUiOpenChanged;
            QuestEvents.Raised += OnWorldEvent;
            Loc.LanguageChanged += Refresh;
            if (interactor != null) interactor.Interacted += OnInteracted;
            if (save != null)
            {
                save.Saving += OnSaving;
                save.Loaded += OnLoaded;
                save.Deleted += OnDeleted;
            }
        }

        void OnDisable()
        {
            if (session != null) session.UiOpenChanged -= OnUiOpenChanged;
            QuestEvents.Raised -= OnWorldEvent;
            Loc.LanguageChanged -= Refresh;
            if (interactor != null) interactor.Interacted -= OnInteracted;
            if (save != null)
            {
                save.Saving -= OnSaving;
                save.Loaded -= OnLoaded;
                save.Deleted -= OnDeleted;
            }
        }

        void OnDestroy()
        {
            if (ownsFont && font != null)
                Destroy(font);
        }

        void Update()
        {
            if (group == null)
                return;
            if (step == Step.Move && session.Player != null && !session.InputLocked)
            {
                Vector3 p = session.Player.position;
                if (hasLastPos)
                {
                    Vector3 d = p - lastPos;
                    d.y = 0f;
                    // Ignore teleports (sleeping, class) — only real walking counts.
                    if (d.sqrMagnitude < 4f)
                        walked += d.magnitude;
                }
                lastPos = p;
                hasLastPos = true;
                if (walked >= config.moveDistance)
                    Advance(Step.Move);
            }
            if (step == Step.Done && hideAt > 0f && Time.unscaledTime >= hideAt)
                SetStep(Step.Finished);

            bool want = step != Step.Finished && Time.unscaledTime >= showAt && !session.IsBusy && GameSettings.TutorialHints
                        && !session.UiOpen; // not over the title / character choice / menus
            float target = want ? 1f : 0f;
            group.alpha = Mathf.MoveTowards(group.alpha, target, Time.unscaledDeltaTime / config.fadeSeconds);
            if (want && !shown)
            {
                shown = true;
                Refresh();
            }
        }

        void OnUiOpenChanged(bool open)
        {
            if (open) Advance(Step.Phone);
        }

        void OnInteracted(Interactable _) => Advance(Step.Interact);

        void OnWorldEvent(string id)
        {
            if (id == "class.attend") Advance(Step.Class);
        }

        /// <summary>Finish <paramref name="from"/> if it is the current step (later steps never skip back).</summary>
        void Advance(Step from)
        {
            if (step != from)
                return;
            SetStep(from + 1);
        }

        void SetStep(Step next)
        {
            step = next;
            showAt = Time.unscaledTime + config.stepDelay;
            shown = false;
            hideAt = next == Step.Done ? showAt + config.doneSeconds : -1f;
            if (next == Step.Move)
            {
                walked = 0f;
                hasLastPos = false;
            }
            Debug.Log($"[Campus Rx] Tutorial step: {next}");
        }

        void Refresh()
        {
            if (titleText == null || step == Step.Finished)
                return;
            int i = (int)step;
            titleText.text = step == Step.Done
                ? Loc.Get("tutorial.title_done")
                : Loc.Get("tutorial.title", i + 1, (int)Step.Done);
            bodyText.text = Loc.Get(HintKeys[i]);
        }

        void OnSaving(SaveData data)
        {
            data.flags.RemoveAll(f => f.StartsWith(FlagPrefix));
            // The Done hint is only a goodbye: a save made while it shows counts as finished.
            var saved = step >= Step.Done ? Step.Finished : step;
            data.flags.Add(FlagPrefix + saved);
        }

        void OnLoaded(SaveData data)
        {
            var loaded = Step.Finished; // Saves from before the tutorial existed: skip it.
            if (data.flags != null)
                foreach (var f in data.flags)
                    if (f.StartsWith(FlagPrefix) && System.Enum.TryParse(f.Substring(FlagPrefix.Length), out Step s))
                        loaded = s;
            if (!config.enabled) loaded = Step.Finished;
            SetStep(loaded);
        }

        void OnDeleted() => SetStep(config.enabled ? Step.Move : Step.Finished);

        void BuildUi()
        {
            font = UiFont.Create(style.fontNames, style.fontBaseSize, out ownsFont);
            var root = UiBuild.CreateRect("TutorialCanvas", transform);
            var canvas = root.gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 40;
            var scaler = root.gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = style.referenceResolution;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = style.matchWidthOrHeight;

            var panel = UiBuild.CreateImage("Panel", root, config.panelColor);
            UiBuild.Place(panel.rectTransform, config.panelAnchor, config.panelPosition, config.panelSize);
            group = panel.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            group.blocksRaycasts = false;
            group.interactable = false;

            titleText = UiBuild.CreateText("Title", panel.rectTransform, font, config.titleFontSize, config.titleColor, TextAnchor.UpperLeft, style);
            UiBuild.Place(titleText.rectTransform, new Vector2(0f, 1f), new Vector2(16f, -10f), new Vector2(config.panelSize.x - 32f, config.titleFontSize + 6f));
            bodyText = UiBuild.CreateText("Body", panel.rectTransform, font, config.bodyFontSize, config.bodyColor, TextAnchor.UpperLeft, style);
            bodyText.horizontalOverflow = HorizontalWrapMode.Wrap;
            UiBuild.Place(bodyText.rectTransform, new Vector2(0f, 1f), new Vector2(16f, -config.titleFontSize - 20f), new Vector2(config.panelSize.x - 32f, config.panelSize.y - config.titleFontSize - 24f));
        }

#if UNITY_EDITOR
        public void Configure(GameSession owner, TutorialConfig settings, HudStyle hudStyle, PlayerInteractor playerInteractor, SaveService saveService)
        {
            session = owner;
            config = settings;
            style = hudStyle;
            interactor = playerInteractor;
            save = saveService;
        }

        /// <summary>Playtest hook: jump to a step.</summary>
        public void DebugSetStep(Step s) => SetStep(s);
#endif
    }
}
