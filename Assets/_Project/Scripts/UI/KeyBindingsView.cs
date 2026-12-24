using System.Collections.Generic;
using CampusRx.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.UI;

namespace CampusRx.UI
{
    /// <summary>
    /// 设置 → 按键设置: one row per rebindable key (KeyBindings.All) plus 恢复默认 / 返回. Enter on a row waits for the next
    /// keyboard key (Esc cancels); a key already in use is swapped. Gamepad buttons are shown for reference only.
    /// Opened by SettingsView, which stays paused underneath.
    /// </summary>
    public sealed class KeyBindingsView : MonoBehaviour
    {
        [SerializeField] SettingsConfig config;
        [SerializeField] HudStyle style;
        [SerializeField] InputActionAsset inputActions;

        InputAction navigateAction, submitAction, cancelAction;
        GameObject root;
        Font font;
        bool ownsFont, open, waiting;
        int selected, navY, openedFrame, waitFrame;
        Text titleText, hintText;
        RectTransform highlight;
        readonly List<Text> labels = new List<Text>(), values = new List<Text>(), pads = new List<Text>();

        int RowCount => KeyBindings.All.Length + 2; // + reset + back
        public bool IsOpen => open;
        public bool Waiting => waiting;
        /// <summary>Frame the page closed on (the settings menu ignores that frame's Esc).</summary>
        public int ClosedFrame { get; private set; } = -1;

        void Awake()
        {
            if (config == null || style == null)
            {
                Debug.LogError($"{nameof(KeyBindingsView)} on '{name}' needs Config and Style.", this);
                enabled = false;
                return;
            }
            if (inputActions != null)
            {
                navigateAction = inputActions.FindAction("UI/Navigate", throwIfNotFound: false);
                submitAction = inputActions.FindAction("UI/Submit", throwIfNotFound: false);
                cancelAction = inputActions.FindAction("UI/Cancel", throwIfNotFound: false);
            }
            BuildUi();
            root.SetActive(false);
        }

        void OnEnable() { Loc.LanguageChanged += Refresh; KeyBindings.Changed += Refresh; }
        void OnDisable() { Loc.LanguageChanged -= Refresh; KeyBindings.Changed -= Refresh; }
        void OnDestroy() { if (ownsFont && font != null) Destroy(font); }

        public void Open()
        {
            if (open || !enabled) return;
            open = true;
            waiting = false;
            selected = 0;
            navY = 0;
            openedFrame = Time.frameCount;
            root.SetActive(true);
            navigateAction?.Enable(); submitAction?.Enable(); cancelAction?.Enable();
            Refresh();
        }

        public void Close()
        {
            ClosedFrame = Time.frameCount;
            open = false;
            waiting = false;
            root.SetActive(false);
        }

        /// <summary>Start waiting for a key for row <paramref name="index"/> (also the playtest hook).</summary>
        public void BeginRebind(int index)
        {
            if (!open || index < 0 || index >= KeyBindings.All.Length) return;
            selected = index;
            waiting = true;
            waitFrame = Time.frameCount;
            Refresh();
        }

        void Update()
        {
            if (!open || Time.frameCount == openedFrame) return;
            var kb = Keyboard.current;
            if (waiting)
            {
                if (Time.frameCount == waitFrame || kb == null) return;
                if (kb.escapeKey.wasPressedThisFrame) { waiting = false; Refresh(); return; }
                foreach (KeyControl key in kb.allKeys)
                {
                    if (key == null || !key.wasPressedThisFrame) continue;
                    if (key.keyCode == Key.Escape || key.keyCode == Key.Enter || key.keyCode == Key.NumpadEnter) continue;
                    waiting = false;
                    KeyBindings.Set(KeyBindings.All[selected].id, "<Keyboard>/" + key.name);
                    Refresh();
                    return;
                }
                return;
            }
            Vector2 nav = navigateAction != null ? navigateAction.ReadValue<Vector2>() : Vector2.zero;
            int y = nav.y > 0.5f ? 1 : nav.y < -0.5f ? -1 : 0;
            if (y != 0 && y != navY) { selected = (selected - y + RowCount) % RowCount; Refresh(); }
            navY = y;
            bool cancel = cancelAction != null && cancelAction.WasPressedThisFrame();
            if (cancel) { Close(); return; }
            if (submitAction != null && submitAction.WasPressedThisFrame())
            {
                if (selected < KeyBindings.All.Length) BeginRebind(selected);
                else if (selected == KeyBindings.All.Length) KeyBindings.ResetAll();
                else Close();
            }
        }

        void Refresh()
        {
            if (titleText == null) return;
            titleText.text = Loc.Get("keys.title");
            hintText.text = Loc.Get(waiting ? "keys.waiting" : "keys.hint");
            for (int i = 0; i < RowCount; i++)
            {
                bool sel = i == selected;
                if (i < KeyBindings.All.Length)
                {
                    var e = KeyBindings.All[i];
                    labels[i].text = Loc.Get("keys." + e.id);
                    values[i].text = sel && waiting ? Loc.Get("keys.press") : KeyBindings.KeyLabel(KeyBindings.Path(e.id));
                    pads[i].text = Loc.Has("glyph." + e.id + ".pad") ? Loc.Get("keys.pad", Loc.Raw("glyph." + e.id + ".pad")) : "";
                }
                else
                {
                    labels[i].text = Loc.Get(i == KeyBindings.All.Length ? "keys.reset" : "keys.back");
                    values[i].text = "";
                    pads[i].text = "";
                }
                labels[i].color = sel ? config.valueColor : config.textColor;
                values[i].color = sel ? config.valueColor : config.mutedColor;
            }
            highlight.anchoredPosition = new Vector2(0f, RowY(selected));
        }

        float RowY(int i) => -(config.titleFontSize + 60f) - i * config.rowHeight;

        void BuildUi()
        {
            font = UiFont.Create(style.fontNames, style.fontBaseSize, out ownsFont);
            var canvasRt = UiBuild.CreateRect("KeyBindingsCanvas", transform);
            root = canvasRt.gameObject;
            var canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 180; // over the settings menu
            var scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = style.referenceResolution;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = style.matchWidthOrHeight;

            var backdrop = UiBuild.CreateImage("Backdrop", canvasRt, config.backdropColor);
            UiBuild.Stretch(backdrop.rectTransform);
            float height = config.titleFontSize + 60f + RowCount * config.rowHeight + config.hintFontSize + 50f;
            var panel = UiBuild.CreateImage("Panel", canvasRt, config.panelColor);
            UiBuild.Place(panel.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(config.panelSize.x, height));
            var p = panel.rectTransform;
            titleText = UiBuild.CreateText("Title", p, font, config.titleFontSize, config.textColor, TextAnchor.MiddleCenter, null);
            UiBuild.Place(titleText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -24f), new Vector2(config.panelSize.x, config.titleFontSize + 16f));
            var hl = UiBuild.CreateImage("Highlight", p, config.selectedColor);
            highlight = hl.rectTransform;
            UiBuild.Place(highlight, new Vector2(0.5f, 1f), new Vector2(0f, RowY(0)), new Vector2(config.panelSize.x - 40f, config.rowHeight - 4f));
            float inner = config.panelSize.x - 80f;
            for (int i = 0; i < RowCount; i++)
            {
                var label = UiBuild.CreateText("Label" + i, p, font, config.rowFontSize, config.textColor, TextAnchor.MiddleLeft, null);
                UiBuild.Place(label.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, RowY(i)), new Vector2(inner, config.rowHeight));
                labels.Add(label);
                var value = UiBuild.CreateText("Value" + i, p, font, config.rowFontSize, config.mutedColor, TextAnchor.MiddleCenter, null);
                UiBuild.Place(value.rectTransform, new Vector2(0.5f, 1f), new Vector2(inner * 0.12f, RowY(i)), new Vector2(inner * 0.3f, config.rowHeight));
                values.Add(value);
                var pad = UiBuild.CreateText("Pad" + i, p, font, config.rowFontSize - 6, config.mutedColor, TextAnchor.MiddleRight, null);
                UiBuild.Place(pad.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, RowY(i)), new Vector2(inner, config.rowHeight));
                pads.Add(pad);
            }
            hintText = UiBuild.CreateText("Hint", p, font, config.hintFontSize, config.mutedColor, TextAnchor.MiddleCenter, null);
            UiBuild.Place(hintText.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 24f), new Vector2(config.panelSize.x - 40f, config.hintFontSize + 10f));
        }

#if UNITY_EDITOR
        public void Configure(SettingsConfig settings, HudStyle hudStyle, InputActionAsset actions)
        {
            config = settings; style = hudStyle; inputActions = actions;
        }
#endif
    }
}
