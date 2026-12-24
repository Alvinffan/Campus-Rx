using System.Collections.Generic;
using CampusRx.Core;
using CampusRx.MiniGames;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace CampusRx.UI
{
    /// <summary>
    /// 设置 / pause menu. Esc (or gamepad Start) opens it when no other UI is up; the game pauses (time scale 0, clock
    /// paused). ↑↓ pick a row, ←→ change it, Enter runs actions, Esc closes. Options live in <see cref="GameSettings"/>
    /// (PlayerPrefs) except the language, which <see cref="Loc"/> keeps.
    /// </summary>
    public sealed class SettingsView : MonoBehaviour
    {
        enum Row { Master, Music, Effects, Ambience, Language, Mouse, InvertY, Display, VSync, FrameCap, Shadows, Reflections, ViewDistance, Hints, NavLine, Keys, Reset, Resume, Quit }
        static readonly Row[] Rows = (Row[])System.Enum.GetValues(typeof(Row));

        [SerializeField] GameSession session;
        [SerializeField] SettingsConfig config;
        [SerializeField] HudStyle style;
        [SerializeField] InputActionAsset inputActions;
        [Tooltip("Optional: the menu doesn't open while a mini-game runs.")]
        [SerializeField] MiniGameRunner runner;
        [Tooltip("Camera whose far clip follows the view distance option.")]
        [SerializeField] Camera viewCamera;
        [Tooltip("The 按键设置 page (Row.Keys).")]
        [SerializeField] KeyBindingsView keys;

        InputAction navigateAction, submitAction, cancelAction;
        bool open;
        int openedFrame = -1;
        bool uiOpenLastFrame;
        int selected;
        int navX, navY;
        float prevTimeScale = 1f;
        bool clockWasPaused;

        Font font;
        bool ownsFont;
        GameObject root;
        Text titleText, hintText;
        RectTransform highlight;
        readonly List<Text> labels = new List<Text>();
        readonly List<Text> values = new List<Text>();

        public bool IsOpen => open;

        void Awake()
        {
            if (session == null || config == null || style == null || inputActions == null)
            {
                Debug.LogError($"{nameof(SettingsView)} on '{name}' needs Session, Config, Style and Input Actions.", this);
                enabled = false;
                return;
            }
            navigateAction = inputActions.FindAction("UI/Navigate", throwIfNotFound: false);
            submitAction = inputActions.FindAction("UI/Submit", throwIfNotFound: false);
            cancelAction = inputActions.FindAction("UI/Cancel", throwIfNotFound: false);
            GameSettings.Load(config);
            BuildUi();
            root.SetActive(false);
        }

        void Start() => Apply();

        void OnEnable() => Loc.LanguageChanged += Refresh;
        void OnDisable()
        {
            Loc.LanguageChanged -= Refresh;
            if (open) SetOpen(false);
        }

        void OnDestroy()
        {
            if (ownsFont && font != null) Destroy(font);
        }

        void Update()
        {
            if (open)
            {
                if (keys != null && (keys.IsOpen || keys.ClosedFrame == Time.frameCount)) return; // the keys page has the input
                HandleInput();
                return;
            }
            var kb = Keyboard.current;
            var pad = Gamepad.current;
            bool pressed = (kb != null && kb.escapeKey.wasPressedThisFrame) || (pad != null && pad.startButton.wasPressedThisFrame);
            if (pressed && !session.UiOpen && !uiOpenLastFrame && !session.IsBusy && (runner == null || !runner.IsRunning))
                SetOpen(true);
        }

        void LateUpdate() => uiOpenLastFrame = session.UiOpen;

        public void SetOpen(bool value)
        {
            if (open == value) return;
            open = value;
            root.SetActive(value);
            session.SetUiOpen(value);
            if (value)
            {
                openedFrame = Time.frameCount;
                selected = 0;
                navX = navY = 0;
                navigateAction?.Enable();
                submitAction?.Enable();
                cancelAction?.Enable();
                prevTimeScale = Time.timeScale;
                Time.timeScale = 0f;
                if (session.Clock != null)
                {
                    clockWasPaused = session.Clock.Paused;
                    session.Clock.Paused = true;
                }
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                Refresh();
            }
            else
            {
                Time.timeScale = prevTimeScale;
                if (session.Clock != null) session.Clock.Paused = clockWasPaused;
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
                GameSettings.Save();
            }
        }

        // ------------------------------------------------------------------ input

        void HandleInput()
        {
            Vector2 nav = navigateAction != null ? navigateAction.ReadValue<Vector2>() : Vector2.zero;
            int x = nav.x > 0.5f ? 1 : nav.x < -0.5f ? -1 : 0;
            int y = nav.y > 0.5f ? 1 : nav.y < -0.5f ? -1 : 0;
            bool left = x == -1 && navX != -1, right = x == 1 && navX != 1;
            bool up = y == 1 && navY != 1, down = y == -1 && navY != -1;
            navX = x; navY = y;
            bool submit = submitAction != null && submitAction.WasPressedThisFrame();
            bool cancel = Time.frameCount != openedFrame && cancelAction != null && cancelAction.WasPressedThisFrame();
            var pad = Gamepad.current;
            if (Time.frameCount != openedFrame && pad != null && pad.startButton.wasPressedThisFrame) cancel = true;

            if (cancel) { SetOpen(false); return; }
            if (up) { selected = (selected + Rows.Length - 1) % Rows.Length; Refresh(); }
            if (down) { selected = (selected + 1) % Rows.Length; Refresh(); }
            if (left || right) Change(Rows[selected], right ? 1 : -1);
            if (submit) Submit(Rows[selected]);
        }

        /// <summary>Change a row by one step (tests call this too).</summary>
        public void Change(int rowIndex, int dir) => Change(Rows[Mathf.Clamp(rowIndex, 0, Rows.Length - 1)], dir);

        void Change(Row row, int dir)
        {
            float vs = config.volumeStep;
            switch (row)
            {
                case Row.Master: GameSettings.MasterVolume = StepVolume(GameSettings.MasterVolume, dir * vs); break;
                case Row.Music: GameSettings.MusicVolume = StepVolume(GameSettings.MusicVolume, dir * vs); break;
                case Row.Effects: GameSettings.EffectsVolume = StepVolume(GameSettings.EffectsVolume, dir * vs); break;
                case Row.Ambience: GameSettings.AmbienceVolume = StepVolume(GameSettings.AmbienceVolume, dir * vs); break;
                case Row.Language:
                    var langs = Loc.AvailableLanguages;
                    if (langs.Count > 1)
                    {
                        int i = Mathf.Max(0, IndexOf(langs, Loc.CurrentLanguage));
                        Loc.SetLanguage(langs[(i + dir + langs.Count) % langs.Count]);
                    }
                    break;
                case Row.Mouse:
                    GameSettings.MouseSensitivity = Mathf.Clamp(Mathf.Round((GameSettings.MouseSensitivity + dir * config.sensitivityStep) * 100f) / 100f,
                        config.sensitivityRange.x, config.sensitivityRange.y);
                    break;
                case Row.InvertY: GameSettings.InvertY = !GameSettings.InvertY; break;
                case Row.Display: GameSettings.Fullscreen = !GameSettings.Fullscreen; break;
                case Row.VSync: GameSettings.VSync = !GameSettings.VSync; break;
                case Row.FrameCap: GameSettings.FrameCapIndex = Wrap(GameSettings.FrameCapIndex + dir, config.frameCaps.Length); break;
                case Row.Shadows: GameSettings.Shadows = !GameSettings.Shadows; break;
                case Row.Reflections: GameSettings.WaterReflections = !GameSettings.WaterReflections; break;
                case Row.ViewDistance: GameSettings.ViewDistanceIndex = Wrap(GameSettings.ViewDistanceIndex + dir, config.viewDistances.Length); break;
                case Row.Hints: GameSettings.TutorialHints = !GameSettings.TutorialHints; break;
                case Row.NavLine: GameSettings.NavigationLine = !GameSettings.NavigationLine; break;
                default: return;
            }
            Apply();
            GameSettings.NotifyChanged();
            Refresh();
        }

        void Submit(Row row)
        {
            switch (row)
            {
                case Row.Reset:
                    GameSettings.ResetToDefaults(config);
                    Apply();
                    GameSettings.NotifyChanged();
                    session.Toast("settings.reset_done");
                    Refresh();
                    break;
                case Row.Resume:
                    SetOpen(false);
                    break;
                case Row.Keys:
                    if (keys != null) keys.Open();
                    break;
                case Row.Quit:
                    GameSettings.Save();
                    Debug.Log("[Campus Rx] Quit from the settings menu.");
                    Application.Quit();
                    break;
                default:
                    Change(row, 1); // Enter on a toggle / option advances it
                    break;
            }
        }

        static float StepVolume(float v, float d) => Mathf.Clamp01(Mathf.Round((v + d) * 100f) / 100f);
        static int Wrap(int i, int n) => n <= 0 ? 0 : ((i % n) + n) % n;
        static int IndexOf(IReadOnlyList<string> list, string s)
        {
            for (int i = 0; i < list.Count; i++) if (list[i] == s) return i;
            return -1;
        }

        // ------------------------------------------------------------------ apply

        /// <summary>Push the options that live outside the game's own scripts (listener volume, screen, frame rate, camera).</summary>
        public void Apply()
        {
            AudioListener.volume = GameSettings.MasterVolume;
            QualitySettings.vSyncCount = GameSettings.VSync ? 1 : 0;
            int cap = config.frameCaps.Length > 0 ? config.frameCaps[Wrap(GameSettings.FrameCapIndex, config.frameCaps.Length)] : 0;
            Application.targetFrameRate = cap > 0 ? cap : -1;
            if (!Application.isEditor)
                Screen.fullScreenMode = GameSettings.Fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
            if (viewCamera != null && config.viewDistances.Length > 0)
                viewCamera.farClipPlane = config.viewDistances[Wrap(GameSettings.ViewDistanceIndex, config.viewDistances.Length)];
        }

        // ------------------------------------------------------------------ UI

        string ValueText(Row row)
        {
            switch (row)
            {
                case Row.Master: return Percent(GameSettings.MasterVolume);
                case Row.Music: return Percent(GameSettings.MusicVolume);
                case Row.Effects: return Percent(GameSettings.EffectsVolume);
                case Row.Ambience: return Percent(GameSettings.AmbienceVolume);
                case Row.Language:
                    foreach (var k in LanguageKeys)
                        if (k.EndsWith("." + Loc.CurrentLanguage)) return Loc.Get(k);
                    return Loc.CurrentLanguage;
                case Row.Mouse: return GameSettings.MouseSensitivity.ToString("0.00") + "x";
                case Row.InvertY: return OnOff(GameSettings.InvertY);
                case Row.Display: return Loc.Get(GameSettings.Fullscreen ? "settings.fullscreen" : "settings.windowed");
                case Row.VSync: return OnOff(GameSettings.VSync);
                case Row.FrameCap:
                    int cap = config.frameCaps.Length > 0 ? config.frameCaps[Wrap(GameSettings.FrameCapIndex, config.frameCaps.Length)] : 0;
                    return cap > 0 ? Loc.Get("settings.fps", cap) : Loc.Get("settings.unlimited");
                case Row.Shadows: return OnOff(GameSettings.Shadows);
                case Row.Reflections: return OnOff(GameSettings.WaterReflections);
                case Row.ViewDistance: return Loc.Get(ViewKeys[Mathf.Min(ViewKeys.Length - 1, Wrap(GameSettings.ViewDistanceIndex, config.viewDistances.Length))]);
                case Row.Hints: return OnOff(GameSettings.TutorialHints);
                case Row.NavLine: return OnOff(GameSettings.NavigationLine);
                default: return "";
            }
        }

        static string Percent(float v) => v <= 0.001f ? Loc.Get("settings.off") : Mathf.RoundToInt(v * 100f) + "%";
        static string OnOff(bool v) => Loc.Get(v ? "settings.on" : "settings.off");

        static readonly string[] LanguageKeys = { "settings.lang.zh-Hans", "settings.lang.en" };
        static readonly string[] ViewKeys = { "settings.view.0", "settings.view.1", "settings.view.2" };

        static readonly string[] RowKeys =
        {
            "settings.row.master", "settings.row.music", "settings.row.effects", "settings.row.ambience", "settings.row.language",
            "settings.row.mouse", "settings.row.invert_y", "settings.row.display", "settings.row.vsync", "settings.row.frame_cap",
            "settings.row.shadows", "settings.row.reflections", "settings.row.view_distance", "settings.row.hints", "settings.row.nav_line", "settings.row.keys", "settings.row.reset", "settings.row.resume",
            "settings.row.quit",
        };

        void Refresh()
        {
            if (titleText == null) return;
            titleText.text = Loc.Get("settings.title");
            hintText.text = Loc.Get("settings.keys");
            for (int i = 0; i < Rows.Length; i++)
            {
                labels[i].text = Loc.Get(RowKeys[i]);
                string v = ValueText(Rows[i]);
                values[i].text = v.Length > 0 && i == selected ? "◀  " + v + "  ▶" : v;
                values[i].color = i == selected ? config.valueColor : config.mutedColor;
                labels[i].color = i == selected ? config.valueColor : config.textColor;
            }
            highlight.anchoredPosition = new Vector2(0f, RowY(selected));
        }

        float RowY(int i) => -(config.titleFontSize + 60f) - i * config.rowHeight;

        void BuildUi()
        {
            font = UiFont.Create(style.fontNames, style.fontBaseSize, out ownsFont);
            var canvasRt = UiBuild.CreateRect("SettingsCanvas", transform);
            root = canvasRt.gameObject;
            var canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 170; // above the HUD toasts, phone and map
            var scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = style.referenceResolution;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = style.matchWidthOrHeight;

            var backdrop = UiBuild.CreateImage("Backdrop", canvasRt, config.backdropColor);
            UiBuild.Stretch(backdrop.rectTransform);
            var panel = UiBuild.CreateImage("Panel", canvasRt, config.panelColor);
            // Tall enough for every row plus the footer hint, whatever the configured size.
            var panelSize = new Vector2(config.panelSize.x, Mathf.Max(config.panelSize.y, config.titleFontSize + 60f + Rows.Length * config.rowHeight + config.hintFontSize + 50f));
            UiBuild.Place(panel.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, panelSize);
            var p = panel.rectTransform;

            titleText = UiBuild.CreateText("Title", p, font, config.titleFontSize, config.textColor, TextAnchor.MiddleCenter, null);
            UiBuild.Place(titleText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -24f), new Vector2(config.panelSize.x, config.titleFontSize + 16f));

            var hl = UiBuild.CreateImage("Highlight", p, config.selectedColor);
            highlight = hl.rectTransform;
            UiBuild.Place(highlight, new Vector2(0.5f, 1f), new Vector2(0f, RowY(0)), new Vector2(config.panelSize.x - 40f, config.rowHeight - 4f));

            float inner = config.panelSize.x - 80f;
            for (int i = 0; i < Rows.Length; i++)
            {
                var label = UiBuild.CreateText("Label_" + Rows[i], p, font, config.rowFontSize, config.textColor, TextAnchor.MiddleLeft, null);
                UiBuild.Place(label.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, RowY(i)), new Vector2(inner, config.rowHeight));
                var value = UiBuild.CreateText("Value_" + Rows[i], p, font, config.rowFontSize, config.mutedColor, TextAnchor.MiddleRight, null);
                UiBuild.Place(value.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, RowY(i)), new Vector2(inner, config.rowHeight));
                labels.Add(label);
                values.Add(value);
            }

            hintText = UiBuild.CreateText("Hint", p, font, config.hintFontSize, config.mutedColor, TextAnchor.MiddleCenter, null);
            UiBuild.Place(hintText.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 20f), new Vector2(config.panelSize.x, config.hintFontSize + 10f));
        }

#if UNITY_EDITOR
        public void Configure(GameSession owner, SettingsConfig settings, HudStyle hudStyle, InputActionAsset actions, MiniGameRunner miniGames, Camera cam)
        {
            session = owner; config = settings; style = hudStyle; inputActions = actions; runner = miniGames; viewCamera = cam;
        }

        /// <summary>Playtest hook: index of a row by its enum name.</summary>
        public static int RowIndex(string rowName) => System.Array.FindIndex(Rows, r => r.ToString() == rowName);
#endif
    }
}
