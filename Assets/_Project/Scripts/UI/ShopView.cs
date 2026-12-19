using System.Collections.Generic;
using CampusRx.Core;
using CampusRx.Shop;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace CampusRx.UI
{
    /// <summary>
    /// 校园超市 list: ↑↓ pick, Enter buy, Esc leave. Snacks can be bought again and again; the bike and outfits once.
    /// Goods still locked show which quest unlocks them. Input is locked (UiOpen) while it is up.
    /// </summary>
    public sealed class ShopView : MonoBehaviour
    {
        [SerializeField] GameSession session;
        [SerializeField] ShopConfig config;
        [SerializeField] HudStyle style;
        [SerializeField] InputActionAsset inputActions;

        public const int MaxRows = 14;

        InputAction navigateAction, submitAction, cancelAction;
        Font font;
        bool ownsFont, open;
        GameObject root;
        Text titleText, moneyText, hintText;
        RectTransform highlight;
        readonly List<Text> names = new List<Text>();
        readonly List<Text> notes = new List<Text>();
        readonly List<Text> prices = new List<Text>();
        readonly List<ShopItem> shown = new List<ShopItem>();
        ShopService shop;
        int selected, navY, openedFrame;

        public bool IsOpen => open;
        public int ShownCount => shown.Count;
        public IReadOnlyList<ShopItem> Shown => shown;

        void Awake()
        {
            if (session == null || config == null || style == null || inputActions == null)
            {
                Debug.LogError($"{nameof(ShopView)} on '{name}' needs Session, Config, Style and Input Actions.", this);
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

        public void Open(ShopService service)
        {
            if (open || service == null) return;
            shop = service;
            shown.Clear();
            foreach (var i in config.items)
                if (i != null && shown.Count < MaxRows) shown.Add(i);
            if (shown.Count == 0) return;
            selected = 0;
            navY = 0;
            openedFrame = Time.frameCount;
            open = true;
            root.SetActive(true);
            session.SetUiOpen(true);
            session.ToastSideOffset = config.panelSize.x * 0.5f + 30f;
            navigateAction?.Enable(); submitAction?.Enable(); cancelAction?.Enable();
            Refresh();
        }

        public void Close()
        {
            if (!open) return;
            open = false;
            root.SetActive(false);
            session.SetUiOpen(false);
            session.ToastSideOffset = 0f;
        }

        void Update()
        {
            if (!open || Time.frameCount == openedFrame) return;
            if (session.IsBusy) { Close(); return; }
            Vector2 nav = navigateAction != null ? navigateAction.ReadValue<Vector2>() : Vector2.zero;
            int y = nav.y > 0.5f ? 1 : nav.y < -0.5f ? -1 : 0;
            bool up = y == 1 && navY != 1, down = y == -1 && navY != -1;
            navY = y;
            if (cancelAction != null && cancelAction.WasPressedThisFrame()) { Close(); return; }
            if (up) { selected = (selected + shown.Count - 1) % shown.Count; Refresh(); }
            if (down) { selected = (selected + 1) % shown.Count; Refresh(); }
            if (submitAction != null && submitAction.WasPressedThisFrame()) Choose(selected);
        }

        /// <summary>Buy row <paramref name="index"/> (also the playtest hook). The list stays open.</summary>
        public ShopService.BuyResult Choose(int index)
        {
            if (!open || index < 0 || index >= shown.Count) return ShopService.BuyResult.Locked;
            var item = shown[index];
            var result = shop.Buy(item);
            switch (result)
            {
                case ShopService.BuyResult.NoMoney: session.Toast("toast.canteen_no_money", item.price, session.Stats.money); break;
                case ShopService.BuyResult.AlreadyOwned: session.Toast("shop.owned", Loc.Get(item.nameKey)); break;
                case ShopService.BuyResult.Locked:
                    shop.IsOnSale(item, out var questKey);
                    session.Toast("shop.locked", questKey != null ? Loc.Get(questKey) : "?");
                    break;
                case ShopService.BuyResult.Closed: Close(); break;
            }
            Refresh();
            return result;
        }

        public void SelectRow(int index) { selected = Mathf.Clamp(index, 0, Mathf.Max(0, shown.Count - 1)); Refresh(); }

        void Refresh()
        {
            if (!open || titleText == null || shop == null) return;
            titleText.text = Loc.Get("shop.title");
            moneyText.text = Loc.Get("canteen.money", session.Stats.money);
            hintText.text = Loc.Get("shop.keys");
            for (int i = 0; i < MaxRows; i++)
            {
                bool has = i < shown.Count;
                names[i].gameObject.SetActive(has);
                notes[i].gameObject.SetActive(has);
                prices[i].gameObject.SetActive(has);
                if (!has) continue;
                var item = shown[i];
                bool onSale = shop.IsOnSale(item, out var questKey);
                bool owned = item.kind != ShopItemKind.Snack && item.kind != ShopItemKind.Consumable && shop.Owns(item.id);
                bool afford = session.Stats.money >= item.price;
                names[i].text = Loc.Get(item.nameKey);
                names[i].color = onSale && (afford || owned) ? config.textColor : config.mutedColor;
                string note;
                if (!onSale) note = Loc.Get("shop.locked_note", questKey != null ? Loc.Get(questKey) : "?");
                else if (item.kind == ShopItemKind.Snack) note = Loc.Get("canteen.effect", Mathf.RoundToInt(item.energy), Mathf.RoundToInt(item.mood));
                else if (item.kind == ShopItemKind.Consumable) note = (string.IsNullOrEmpty(item.noteKey) ? "" : Loc.Get(item.noteKey)) + Loc.Get("shop.have_count", shop.Count(item.id));
                else note = string.IsNullOrEmpty(item.noteKey) ? Loc.Get(item.kind == ShopItemKind.Bike ? "shop.note_bike" : item.kind == ShopItemKind.Gear ? "shop.note_gear" : "shop.note_outfit") : Loc.Get(item.noteKey);
                notes[i].text = note;
                prices[i].text = owned ? Loc.Get("shop.owned_tag") : Loc.Get("canteen.price", item.price);
                prices[i].color = owned ? config.ownedColor : afford && onSale ? config.priceColor : config.mutedColor;
            }
            highlight.anchoredPosition = new Vector2(0f, RowY(selected));
        }

        float RowY(int i) => -(config.titleFontSize + 62f) - i * config.rowHeight;

        void BuildUi()
        {
            font = UiFont.Create(style.fontNames, style.fontBaseSize, out ownsFont);
            var canvasRt = UiBuild.CreateRect("ShopCanvas", transform);
            root = canvasRt.gameObject;
            var canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 70;
            var scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = style.referenceResolution;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = style.matchWidthOrHeight;

            var panel = UiBuild.CreateImage("Panel", canvasRt, config.panelColor);
            UiBuild.Place(panel.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, config.panelSize);
            var p = panel.rectTransform;
            var header = UiBuild.CreateImage("Header", p, config.headerColor);
            UiBuild.Place(header.rectTransform, new Vector2(0.5f, 1f), Vector2.zero, new Vector2(config.panelSize.x, config.titleFontSize + 36f));
            titleText = UiBuild.CreateText("Title", header.rectTransform, font, config.titleFontSize, Color.white, TextAnchor.MiddleLeft, null);
            UiBuild.Place(titleText.rectTransform, new Vector2(0f, 0.5f), new Vector2(28f, 0f), new Vector2(config.panelSize.x - 200f, config.titleFontSize + 10f));
            moneyText = UiBuild.CreateText("Money", header.rectTransform, font, config.noteFontSize + 6, Color.white, TextAnchor.MiddleRight, null);
            UiBuild.Place(moneyText.rectTransform, new Vector2(1f, 0.5f), new Vector2(-28f, 0f), new Vector2(240f, config.titleFontSize));

            highlight = UiBuild.CreateImage("Highlight", p, config.selectedColor).rectTransform;
            UiBuild.Place(highlight, new Vector2(0.5f, 1f), new Vector2(0f, RowY(0)), new Vector2(config.panelSize.x - 32f, config.rowHeight - 4f));
            float inner = config.panelSize.x - 72f;
            for (int i = 0; i < MaxRows; i++)
            {
                float y = RowY(i);
                var n = UiBuild.CreateText("Name_" + i, p, font, config.rowFontSize, config.textColor, TextAnchor.UpperLeft, null);
                UiBuild.Place(n.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, y + config.rowHeight * 0.5f - 6f - (config.rowFontSize + 6f) * 0.5f), new Vector2(inner, config.rowFontSize + 6f));
                var o = UiBuild.CreateText("Note_" + i, p, font, config.noteFontSize, config.mutedColor, TextAnchor.LowerLeft, null);
                UiBuild.Place(o.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, y - config.rowHeight * 0.5f + 5f + (config.noteFontSize + 6f) * 0.5f), new Vector2(inner, config.noteFontSize + 6f));
                var pr = UiBuild.CreateText("Price_" + i, p, font, config.rowFontSize, config.priceColor, TextAnchor.MiddleRight, null);
                UiBuild.Place(pr.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(inner, config.rowHeight));
                names.Add(n); notes.Add(o); prices.Add(pr);
            }
            hintText = UiBuild.CreateText("Hint", p, font, config.noteFontSize, config.mutedColor, TextAnchor.MiddleCenter, null);
            UiBuild.Place(hintText.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 16f), new Vector2(config.panelSize.x, config.noteFontSize + 10f));
        }

#if UNITY_EDITOR
        public void Configure(GameSession owner, ShopConfig settings, HudStyle hudStyle, InputActionAsset actions)
        {
            session = owner; config = settings; style = hudStyle; inputActions = actions;
        }
#endif
    }
}
