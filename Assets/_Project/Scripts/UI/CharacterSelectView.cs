using System;
using CampusRx.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace CampusRx.UI
{
    /// <summary>
    /// New-game 选择角色 screen: two cards (男生 / 女生) at the bottom, the player character previewed in the world above.
    /// ←/→ (or A/D, stick) choose, Enter / A confirm. Input is locked (UiOpen) while it is up.
    /// </summary>
    public sealed class CharacterSelectView : MonoBehaviour
    {
        [SerializeField] GameSession session;
        [SerializeField] CharacterSelectConfig config;
        [SerializeField] HudStyle style;
        [SerializeField] InputActionAsset inputActions;

        InputAction navigateAction, submitAction;
        Font font;
        bool ownsFont;
        GameObject root;
        Text titleText, hintText;
        readonly Image[] cards = new Image[2];
        readonly Text[] cardTitles = new Text[2], cardTexts = new Text[2];
        Action<PlayerGender> onPreview, onChosen;
        int selected, navX, openedFrame;
        bool open;

        public bool IsOpen => open;
        public PlayerGender Selected => selected == 1 ? PlayerGender.Female : PlayerGender.Male;

        void Awake()
        {
            if (session == null || config == null || style == null || inputActions == null)
            {
                Debug.LogError($"{nameof(CharacterSelectView)} on '{name}' needs Session, Config, Style and Input Actions.", this);
                enabled = false;
                return;
            }
            navigateAction = inputActions.FindAction("UI/Navigate", throwIfNotFound: false);
            submitAction = inputActions.FindAction("UI/Submit", throwIfNotFound: false);
            BuildUi();
            root.SetActive(false);
        }

        void OnEnable() => Loc.LanguageChanged += Refresh;
        void OnDisable() => Loc.LanguageChanged -= Refresh;
        void OnDestroy() { if (ownsFont && font != null) Destroy(font); }

        /// <summary>Show the choice; <paramref name="preview"/> runs on every change, <paramref name="chosen"/> once on confirm.</summary>
        public void Open(PlayerGender start, Action<PlayerGender> preview, Action<PlayerGender> chosen)
        {
            if (open || !enabled) return;
            onPreview = preview;
            onChosen = chosen;
            selected = start == PlayerGender.Female ? 1 : 0;
            navX = 0;
            openedFrame = Time.frameCount;
            open = true;
            root.SetActive(true);
            session.SetUiOpen(true);
            navigateAction?.Enable();
            submitAction?.Enable();
            Refresh();
            onPreview?.Invoke(Selected);
        }

        void Update()
        {
            if (!open || Time.frameCount == openedFrame) return;
            Vector2 nav = navigateAction != null ? navigateAction.ReadValue<Vector2>() : Vector2.zero;
            int x = nav.x > 0.5f ? 1 : nav.x < -0.5f ? -1 : 0;
            if (x != 0 && x != navX) Select(x > 0 ? PlayerGender.Female : PlayerGender.Male);
            navX = x;
            if (submitAction != null && submitAction.WasPressedThisFrame()) Confirm();
        }

        /// <summary>Highlight a card (also the playtest hook).</summary>
        public void Select(PlayerGender gender)
        {
            if (!open) return;
            int i = gender == PlayerGender.Female ? 1 : 0;
            if (i == selected) return;
            selected = i;
            Refresh();
            onPreview?.Invoke(Selected);
        }

        /// <summary>Take the highlighted card and close.</summary>
        public void Confirm()
        {
            if (!open) return;
            open = false;
            root.SetActive(false);
            session.SetUiOpen(false);
            var cb = onChosen;
            onChosen = null;
            onPreview = null;
            cb?.Invoke(Selected);
        }

        void Refresh()
        {
            if (titleText == null) return;
            titleText.text = Loc.Get("select.title");
            hintText.text = Loc.Get("select.keys");
            string[] title = { "select.boy", "select.girl" }, text = { "select.boy.desc", "select.girl.desc" };
            for (int i = 0; i < 2; i++)
            {
                cards[i].color = i == selected ? config.selectedColor : config.cardColor;
                cardTitles[i].text = Loc.Get(title[i]);
                cardTexts[i].text = Loc.Get(text[i]);
            }
        }

        void BuildUi()
        {
            font = UiFont.Create(style.fontNames, style.fontBaseSize, out ownsFont);
            var canvasRt = UiBuild.CreateRect("CharacterSelectCanvas", transform);
            root = canvasRt.gameObject;
            var canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 300; // over the HUD and the tutorial bar
            var scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = style.referenceResolution;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = style.matchWidthOrHeight;

            var dim = UiBuild.CreateImage("Dim", canvasRt, config.dimColor);
            UiBuild.Stretch(dim.rectTransform);
            titleText = UiBuild.CreateText("Title", canvasRt, font, config.titleFontSize, Color.white, TextAnchor.MiddleCenter, style);
            UiBuild.Place(titleText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -90f), new Vector2(1400f, config.titleFontSize + 20f));

            float cy = config.bottomMargin + config.cardSize.y * 0.5f;
            for (int i = 0; i < 2; i++)
            {
                float cx = (i == 0 ? -1f : 1f) * (config.cardSize.x + config.cardGap) * 0.5f;
                cards[i] = UiBuild.CreateImage(i == 0 ? "Card_Boy" : "Card_Girl", canvasRt, config.cardColor);
                UiBuild.Place(cards[i].rectTransform, new Vector2(0.5f, 0f), new Vector2(cx, cy), config.cardSize);
                var c = cards[i].rectTransform;
                cardTitles[i] = UiBuild.CreateText("Title", c, font, config.cardTitleFontSize, config.textColor, TextAnchor.MiddleCenter, null);
                UiBuild.Place(cardTitles[i].rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -24f), new Vector2(config.cardSize.x - 40f, config.cardTitleFontSize + 12f));
                cardTexts[i] = UiBuild.CreateText("Text", c, font, config.cardTextFontSize, config.mutedColor, TextAnchor.UpperCenter, null);
                float top = 24f + config.cardTitleFontSize + 30f;
                UiBuild.Place(cardTexts[i].rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -top), new Vector2(config.cardSize.x - 50f, config.cardSize.y - top - 16f));
            }
            hintText = UiBuild.CreateText("Hint", canvasRt, font, config.hintFontSize, Color.white, TextAnchor.MiddleCenter, style);
            UiBuild.Place(hintText.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, config.bottomMargin * 0.45f), new Vector2(1200f, config.hintFontSize + 12f));
        }

#if UNITY_EDITOR
        public void Configure(GameSession owner, CharacterSelectConfig settings, HudStyle hudStyle, InputActionAsset actions)
        {
            session = owner; config = settings; style = hudStyle; inputActions = actions;
        }
#endif
    }
}
