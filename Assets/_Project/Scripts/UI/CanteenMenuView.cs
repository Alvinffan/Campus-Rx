using System;
using System.Collections.Generic;
using CampusRx.Core;
using CampusRx.Interactions;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace CampusRx.UI
{
    /// <summary>
    /// 点菜 menu shown by a <see cref="CanteenCounter"/>: ↑↓ pick, Enter buy, Esc leave. Dishes you can't afford are
    /// greyed out. Input is locked (UiOpen) while it is up; the game clock keeps running like at a real counter.
    /// </summary>
    public sealed class CanteenMenuView : MonoBehaviour
    {
        [SerializeField] GameSession session;
        [SerializeField] CanteenMenu menu;
        [SerializeField] HudStyle style;
        [SerializeField] InputActionAsset inputActions;

        InputAction navigateAction, submitAction, cancelAction;
        Font font;
        bool ownsFont;
        GameObject root;
        Text titleText, moneyText, hintText;
        RectTransform highlight;
        readonly List<Text> names = new List<Text>();
        readonly List<Text> notes = new List<Text>();
        readonly List<Text> prices = new List<Text>();

        List<Dish> shown = new List<Dish>();
        Action<Dish> onPick;
        string titleKey;
        int selected, navY, openedFrame;
        bool open;

        public bool IsOpen => open;
        public int ShownCount => shown.Count;
        public const int MaxRows = 7;

        void Awake()
        {
            if (session == null || menu == null || style == null || inputActions == null)
            {
                Debug.LogError($"{nameof(CanteenMenuView)} on '{name}' needs Session, Menu, Style and Input Actions.", this);
                enabled = false;
                return;
            }
            navigateAction = inputActions.FindAction("UI/Navigate", throwIfNotFound: false);
            submitAction = inputActions.FindAction("UI/Submit", throwIfNotFound: false);
            cancelAction = inputActions.FindAction("UI/Cancel", throwIfNotFound: false);
            BuildUi();
            root.SetActive(false);
        }

        void OnEnable() => Loc.LanguageChanged += Refresh;
        void OnDisable() => Loc.LanguageChanged -= Refresh;
        void OnDestroy() { if (ownsFont && font != null) Destroy(font); }

        /// <summary>Show the dishes; <paramref name="picked"/> gets the chosen dish, or null if the player leaves.</summary>
        public void Open(string mealTitleKey, List<Dish> dishes, Action<Dish> picked)
        {
            if (open || dishes == null || dishes.Count == 0) { picked?.Invoke(null); return; }
            shown = dishes.Count > MaxRows ? dishes.GetRange(0, MaxRows) : dishes;
            onPick = picked;
            titleKey = mealTitleKey;
            selected = 0;
            navY = 0;
            openedFrame = Time.frameCount;
            open = true;
            root.SetActive(true);
            session.SetUiOpen(true);
            session.ToastSideOffset = menu.panelSize.x * 0.5f + 30f;
            navigateAction?.Enable();
            submitAction?.Enable();
            cancelAction?.Enable();
            Refresh();
        }

        void Close(Dish result)
        {
            if (!open) return;
            open = false;
            root.SetActive(false);
            session.SetUiOpen(false);
            session.ToastSideOffset = 0f;
            var cb = onPick;
            onPick = null;
            cb?.Invoke(result);
        }

        void Update()
        {
            if (!open || Time.frameCount == openedFrame) return;
            Vector2 nav = navigateAction != null ? navigateAction.ReadValue<Vector2>() : Vector2.zero;
            int y = nav.y > 0.5f ? 1 : nav.y < -0.5f ? -1 : 0;
            bool up = y == 1 && navY != 1, down = y == -1 && navY != -1;
            navY = y;
            if (cancelAction != null && cancelAction.WasPressedThisFrame()) { Close(null); return; }
            if (up) { selected = (selected + shown.Count - 1) % shown.Count; Refresh(); }
            if (down) { selected = (selected + 1) % shown.Count; Refresh(); }
            if (submitAction != null && submitAction.WasPressedThisFrame()) Choose(selected);
        }

        /// <summary>Buy row <paramref name="index"/> (also the playtest hook).</summary>
        public void Choose(int index)
        {
            if (!open || index < 0 || index >= shown.Count) return;
            var d = shown[index];
            if (session.Stats.money < d.price)
            {
                session.Toast("toast.canteen_no_money", d.price, session.Stats.money);
                return;
            }
            Close(d);
        }

        public void Cancel() => Close(null);

        void Refresh()
        {
            if (!open || titleText == null) return;
            titleText.text = Loc.Get("canteen.menu_title", Loc.Get(titleKey));
            moneyText.text = Loc.Get("canteen.money", session.Stats.money);
            hintText.text = Loc.Get("canteen.keys");
            for (int i = 0; i < MaxRows; i++)
            {
                bool has = i < shown.Count;
                names[i].gameObject.SetActive(has);
                notes[i].gameObject.SetActive(has);
                prices[i].gameObject.SetActive(has);
                if (!has) continue;
                var d = shown[i];
                bool afford = session.Stats.money >= d.price;
                names[i].text = (d.hidden ? "★ " : "") + Loc.Get(d.nameKey);
                names[i].color = afford ? menu.textColor : menu.mutedColor;
                string effect = Loc.Get("canteen.effect", Mathf.RoundToInt(d.energy), Mathf.RoundToInt(d.mood));
                notes[i].text = string.IsNullOrEmpty(d.noteKey) ? effect : Loc.Get(d.noteKey) + "  ·  " + effect;
                prices[i].text = Loc.Get("canteen.price", d.price);
                prices[i].color = afford ? menu.priceColor : menu.mutedColor;
            }
            highlight.anchoredPosition = new Vector2(0f, RowY(selected));
        }

        float RowY(int i) => -(menu.titleFontSize + 70f) - i * menu.rowHeight;

        void BuildUi()
        {
            font = UiFont.Create(style.fontNames, style.fontBaseSize, out ownsFont);
            var canvasRt = UiBuild.CreateRect("CanteenMenuCanvas", transform);
            root = canvasRt.gameObject;
            var canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 70;
            var scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = style.referenceResolution;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = style.matchWidthOrHeight;

            var panel = UiBuild.CreateImage("Panel", canvasRt, menu.panelColor);
            UiBuild.Place(panel.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, menu.panelSize);
            var p = panel.rectTransform;
            var header = UiBuild.CreateImage("Header", p, menu.headerColor);
            UiBuild.Place(header.rectTransform, new Vector2(0.5f, 1f), Vector2.zero, new Vector2(menu.panelSize.x, menu.titleFontSize + 36f));
            titleText = UiBuild.CreateText("Title", header.rectTransform, font, menu.titleFontSize, Color.white, TextAnchor.MiddleLeft, null);
            UiBuild.Place(titleText.rectTransform, new Vector2(0f, 0.5f), new Vector2(28f, 0f), new Vector2(menu.panelSize.x - 200f, menu.titleFontSize + 10f));
            moneyText = UiBuild.CreateText("Money", header.rectTransform, font, menu.noteFontSize + 4, Color.white, TextAnchor.MiddleRight, null);
            UiBuild.Place(moneyText.rectTransform, new Vector2(1f, 0.5f), new Vector2(-28f, 0f), new Vector2(240f, menu.titleFontSize));

            highlight = UiBuild.CreateImage("Highlight", p, menu.selectedColor).rectTransform;
            UiBuild.Place(highlight, new Vector2(0.5f, 1f), new Vector2(0f, RowY(0)), new Vector2(menu.panelSize.x - 32f, menu.rowHeight - 6f));
            float inner = menu.panelSize.x - 72f;
            for (int i = 0; i < MaxRows; i++)
            {
                float y = RowY(i);
                var n = UiBuild.CreateText("Name_" + i, p, font, menu.rowFontSize, menu.textColor, TextAnchor.UpperLeft, null);
                UiBuild.Place(n.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, y + menu.rowHeight * 0.5f - 8f - (menu.rowFontSize + 6f) * 0.5f), new Vector2(inner, menu.rowFontSize + 6f));
                var o = UiBuild.CreateText("Note_" + i, p, font, menu.noteFontSize, menu.mutedColor, TextAnchor.LowerLeft, null);
                UiBuild.Place(o.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, y - menu.rowHeight * 0.5f + 8f + (menu.noteFontSize + 6f) * 0.5f), new Vector2(inner, menu.noteFontSize + 6f));
                var pr = UiBuild.CreateText("Price_" + i, p, font, menu.rowFontSize, menu.priceColor, TextAnchor.MiddleRight, null);
                UiBuild.Place(pr.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(inner, menu.rowHeight));
                names.Add(n); notes.Add(o); prices.Add(pr);
            }
            hintText = UiBuild.CreateText("Hint", p, font, menu.noteFontSize, menu.mutedColor, TextAnchor.MiddleCenter, null);
            UiBuild.Place(hintText.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 16f), new Vector2(menu.panelSize.x, menu.noteFontSize + 10f));
        }

#if UNITY_EDITOR
        public void Configure(GameSession owner, CanteenMenu dishes, HudStyle hudStyle, InputActionAsset actions)
        {
            session = owner; menu = dishes; style = hudStyle; inputActions = actions;
        }
#endif
    }
}
