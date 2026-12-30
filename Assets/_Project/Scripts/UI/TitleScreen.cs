using System.Collections.Generic;
using CampusRx.Core;
using CampusRx.Story;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CampusRx.UI
{
    /// <summary>
    /// Title screen / main menu: the live campus behind (a slow camera drift across the lake to the library) and
    /// 继续游戏 / 新游戏 / 设置 / 退出. A new game over an existing save asks first, deletes the save and reloads the scene;
    /// a new game then plays the prologue (PrologueView) before the 选择角色 screen. While it is up the clock is
    /// paused, input is locked and the HUD canvases are hidden.
    /// </summary>
    public sealed class TitleScreen : MonoBehaviour
    {
        [SerializeField] GameSession session;
        [SerializeField] SaveService save;
        [SerializeField] TitleConfig config;
        [SerializeField] HudStyle style;
        [SerializeField] InputActionAsset inputActions;
        [SerializeField] SettingsView settings;
        [SerializeField] PrologueView prologue;
        [Tooltip("What the title camera looks at (the library).")]
        [SerializeField] Transform pivot;
        [Tooltip("A new game wakes up here (the player's bed in dorm 309), facing newGameWakeYaw.")]
        [SerializeField] Transform newGameWakePoint;
        [SerializeField] float newGameWakeYaw;

        /// <summary>Set by editor automation (playtest / perftest / trailer) before entering Play mode: no title, no prologue.</summary>
        public static bool AutomationSkip;

        static bool pendingNewGame;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => pendingNewGame = false;

        enum State { Closed, Menu, Confirm, Settings, Prologue }
        enum Item { Continue, NewGame, Language, Settings, Quit }

        State state = State.Closed;
        readonly List<Item> items = new List<Item>();
        readonly List<Text> itemTexts = new List<Text>();
        readonly List<Image> itemBars = new List<Image>();
        readonly List<Canvas> hiddenCanvases = new List<Canvas>();
        InputAction navigateAction, submitAction, cancelAction;
        GameObject root, confirmRoot;
        CanvasGroup group;
        Text logo, logoSub, tagline, footer, version, confirmText;
        readonly Text[] confirmOptions = new Text[2];
        RectTransform menuRoot;
        Font font;
        bool ownsFont, clockWasPaused, locked;
        int selected, confirmSelected, navY, navX, openedFrame;
        float openTime, closeFade = -1f;
        CinemachineCamera titleCam;
        Texture2D gradient;

        /// <summary>True while the title, its dialogs or the prologue hold the game (new-game setup waits for this).</summary>
        public bool Blocking => state != State.Closed || closeFade >= 0f || prologue != null && prologue.IsPlaying;
        public bool IsMenuOpen => state == State.Menu || state == State.Confirm || state == State.Settings;
        public bool ProloguePlaying => state == State.Prologue;

        void Awake()
        {
            if (session == null || config == null || style == null)
            {
                Debug.LogError($"{nameof(TitleScreen)} on '{name}' needs Session, Config and Style.", this);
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

        void Start()
        {
            if (!enabled) return;
            bool newGame = pendingNewGame;
            pendingNewGame = false;
            if (newGame) { Lock(); BeginPrologue(); return; } // a confirmed new game always gets its prologue
            if (AutomationSkip || !config.showTitle)
                return;
            Open();
        }

        void OnEnable() => Loc.LanguageChanged += Refresh;
        void OnDisable() => Loc.LanguageChanged -= Refresh;

        void OnDestroy()
        {
            if (ownsFont && font != null) Destroy(font);
            if (gradient != null) Destroy(gradient);
            if (locked) Unlock();
        }

        // ------------------------------------------------------------------ open / close

        /// <summary>Show the main menu (also the playtest hook).</summary>
        public void Open()
        {
            if (state != State.Closed && state != State.Settings) return;
            Lock();
            state = State.Menu;
            openedFrame = Time.frameCount;
            openTime = Time.unscaledTime;
            closeFade = -1f;
            root.SetActive(true);
            confirmRoot.SetActive(false);
            menuRoot.gameObject.SetActive(true);
            BuildItems();
            selected = 0;
            navY = navX = 0;
            navigateAction?.Enable(); submitAction?.Enable(); cancelAction?.Enable();
            Refresh();
        }

        void Lock()
        {
            if (locked) return;
            locked = true;
            session.SetUiOpen(true);
            if (session.Clock != null) { clockWasPaused = session.Clock.Paused; session.Clock.Paused = true; }
            hiddenCanvases.Clear();
            foreach (var c in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
                if (c.enabled && c.isRootCanvas && c.gameObject != root && c.sortingOrder < 400)
                {
                    c.enabled = false;
                    hiddenCanvases.Add(c);
                }
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            if (titleCam == null && pivot != null)
            {
                var go = new GameObject("TitleCamera");
                titleCam = go.AddComponent<CinemachineCamera>();
                titleCam.Priority = 100;
                titleCam.Lens = LensSettings.Default;
                titleCam.Lens.FieldOfView = 42f;
                titleCam.Lens.FarClipPlane = 1500f;
                UpdateCamera();
            }
        }

        void Unlock()
        {
            if (!locked) return;
            locked = false;
            foreach (var c in hiddenCanvases) if (c != null) c.enabled = true;
            hiddenCanvases.Clear();
            if (session != null)
            {
                session.SetUiOpen(false);
                if (session.Clock != null) session.Clock.Paused = clockWasPaused;
            }
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            if (titleCam != null) Destroy(titleCam.gameObject);
            titleCam = null;
        }

        /// <summary>Play the prologue without touching the save (playtest hook; a real new game goes through NewGame).</summary>
        public void PlayPrologue()
        {
            if (state != State.Closed) return;
            Lock();
            BeginPrologue();
        }

        /// <summary>Close the menu and play (继续游戏), with a short fade.</summary>
        public void Continue()
        {
            if (state != State.Menu) return;
            state = State.Closed;
            closeFade = 0f;
        }

        /// <summary>新游戏: confirm over an existing save, otherwise straight into the prologue.</summary>
        public void NewGame()
        {
            if (save != null && save.HasSave)
            {
                state = State.Confirm;
                confirmSelected = 1; // default to 取消
                confirmRoot.SetActive(true);
                menuRoot.gameObject.SetActive(false);
                Refresh();
                return;
            }
            root.SetActive(false);
            BeginPrologue();
        }

        /// <summary>Confirmed: delete the save and restart the campus scene as a fresh game (the prologue plays after the reload).</summary>
        public void ConfirmNewGame()
        {
            if (save != null) save.DeleteSave();
            pendingNewGame = true;
            Unlock();
            state = State.Closed;
            SceneManager.LoadScene(gameObject.scene.buildIndex >= 0 ? gameObject.scene.buildIndex : 0);
        }

        void BeginPrologue()
        {
            state = State.Prologue;
            root.SetActive(false);
            if (prologue == null || !config.playPrologue) { FinishPrologue(); return; }
            AudioListener.pause = true; // campus ambience off; the prologue's own sources ignore the pause
            prologue.Play(FinishPrologue);
        }

        /// <summary>The prologue reached white: hand over to the campus (the 选择角色 screen opens next).</summary>
        void FinishPrologue()
        {
            AudioListener.pause = false;
            if (newGameWakePoint != null) session.TeleportPlayer(newGameWakePoint.position, newGameWakeYaw); // wake up in the dorm
            state = State.Closed;
            closeFade = -1f;
            root.SetActive(false);
            Unlock();
        }

        // ------------------------------------------------------------------ update

        void Update()
        {
            if (titleCam != null) UpdateCamera();
            if (closeFade >= 0f)
            {
                closeFade += Time.unscaledDeltaTime;
                group.alpha = 1f - Mathf.Clamp01(closeFade / 0.6f);
                if (closeFade >= 0.6f)
                {
                    closeFade = -1f;
                    root.SetActive(false);
                    Unlock();
                }
                return;
            }
            if (state == State.Settings)
            {
                if (settings == null || !settings.IsOpen)
                {
                    // SettingsView handed input and the cursor back to the game: take them again (still locked otherwise).
                    session.SetUiOpen(true);
                    Cursor.lockState = CursorLockMode.None;
                    Cursor.visible = true;
                    Open();
                }
                return;
            }
            if (state != State.Menu && state != State.Confirm) return;
            group.alpha = Mathf.Clamp01((Time.unscaledTime - openTime) / 1.0f);
            if (Time.frameCount == openedFrame) return;

            Vector2 nav = navigateAction != null ? navigateAction.ReadValue<Vector2>() : Vector2.zero;
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.upArrowKey.isPressed || kb.wKey.isPressed) nav.y = 1f;
                if (kb.downArrowKey.isPressed || kb.sKey.isPressed) nav.y = -1f;
                if (kb.leftArrowKey.isPressed || kb.aKey.isPressed) nav.x = -1f;
                if (kb.rightArrowKey.isPressed || kb.dKey.isPressed) nav.x = 1f;
            }
            int y = nav.y > 0.5f ? 1 : nav.y < -0.5f ? -1 : 0, x = nav.x > 0.5f ? 1 : nav.x < -0.5f ? -1 : 0;
            bool submit = (submitAction != null && submitAction.WasPressedThisFrame()) || (kb != null && (kb.enterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame));
            bool cancel = (cancelAction != null && cancelAction.WasPressedThisFrame()) || (kb != null && kb.escapeKey.wasPressedThisFrame);

            if (state == State.Menu)
            {
                if (y != 0 && y != navY) { selected = (selected - y + items.Count) % items.Count; Refresh(); }
                int hover = HoverIndex(itemTexts);
                if (hover >= 0 && hover != selected) { selected = hover; Refresh(); }
                if (submit || (hover >= 0 && MouseClicked())) Choose(items[selected]);
                else if (x != 0 && x != navX && items[selected] == Item.Language) Choose(Item.Language);
            }
            else
            {
                int move = x != 0 ? x : y != 0 ? -y : 0;
                if (move != 0 && (x != navX || y != navY)) { confirmSelected = 1 - confirmSelected; Refresh(); }
                int hover = HoverIndex(confirmOptions);
                if (hover >= 0 && hover != confirmSelected) { confirmSelected = hover; Refresh(); }
                if (submit || (hover >= 0 && MouseClicked()))
                {
                    if (confirmSelected == 0) ConfirmNewGame();
                    else CancelConfirm();
                }
                else if (cancel) CancelConfirm();
            }
            navY = y;
            navX = x;
        }

        void CancelConfirm()
        {
            state = State.Menu;
            confirmRoot.SetActive(false);
            menuRoot.gameObject.SetActive(true);
            Refresh();
        }

        void Choose(Item item)
        {
            switch (item)
            {
                case Item.Continue: Continue(); break;
                case Item.NewGame: NewGame(); break;
                case Item.Language: Loc.CycleLanguage(); break; // LanguageChanged → Refresh
                case Item.Settings:
                    if (settings == null) return;
                    state = State.Settings;
                    root.SetActive(false);
                    session.SetUiOpen(false); // SettingsView opens only over a free UI
                    settings.SetOpen(true);
                    break;
                case Item.Quit:
#if UNITY_EDITOR
                    UnityEditor.EditorApplication.isPlaying = false;
#else
                    Application.Quit();
#endif
                    break;
            }
        }

        static bool MouseClicked() => Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;

        static int HoverIndex(IList<Text> texts)
        {
            var mouse = Mouse.current;
            if (mouse == null || mouse.delta.ReadValue().sqrMagnitude < 0.01f && !mouse.leftButton.wasPressedThisFrame) return -1;
            Vector2 p = mouse.position.ReadValue();
            for (int i = 0; i < texts.Count; i++)
                if (texts[i] != null && texts[i].gameObject.activeInHierarchy && RectTransformUtility.RectangleContainsScreenPoint(texts[i].rectTransform, p, null))
                    return i;
            return -1;
        }

        void UpdateCamera()
        {
            if (pivot == null || titleCam == null) return;
            float s = Mathf.Sin(Time.unscaledTime * 2f * Mathf.PI / config.swayPeriod);
            var t = titleCam.transform;
            t.position = pivot.position + pivot.forward * config.cameraDistance + pivot.right * (s * config.cameraSway) + Vector3.up * config.cameraHeight;
            t.rotation = Quaternion.LookRotation(pivot.position + Vector3.up * config.lookHeight - t.position);
        }

        // ------------------------------------------------------------------ UI

        void BuildItems()
        {
            items.Clear();
            if (save != null && save.HasSave) items.Add(Item.Continue);
            items.Add(Item.NewGame);
            if (Loc.AvailableLanguages.Count > 1) items.Add(Item.Language);
            if (settings != null) items.Add(Item.Settings);
            items.Add(Item.Quit);
            for (int i = 0; i < itemTexts.Count; i++)
            {
                bool on = i < items.Count;
                itemTexts[i].gameObject.SetActive(on);
                itemBars[i].gameObject.SetActive(on);
            }
        }

        static string ItemKey(Item item) => item switch
        {
            Item.Continue => "title.continue",
            Item.NewGame => "title.new_game",
            Item.Language => "title.language",
            Item.Settings => "title.settings",
            _ => "title.quit",
        };

        void Refresh()
        {
            if (logo == null) return;
            logo.text = Loc.Get("title.logo");
            logoSub.text = Loc.Get("title.logo_sub");
            tagline.text = Loc.Get("title.tagline");
            footer.text = Loc.Get(state == State.Confirm ? "title.keys_confirm" : "title.keys");
            version.text = $"{config.version} · {Loc.Get("title.build")}";
            for (int i = 0; i < items.Count && i < itemTexts.Count; i++)
            {
                bool on = i == selected;
                itemTexts[i].text = Loc.Get(ItemKey(items[i]));
                itemTexts[i].color = on ? config.selectedColor : config.itemColor;
                itemTexts[i].rectTransform.anchoredPosition = new Vector2(on ? 22f : 0f, itemTexts[i].rectTransform.anchoredPosition.y);
                itemBars[i].enabled = on;
            }
            confirmText.text = Loc.Get("title.confirm_new");
            string[] opt = { "title.confirm_yes", "title.confirm_no" };
            for (int i = 0; i < 2; i++)
            {
                confirmOptions[i].text = Loc.Get(opt[i]);
                confirmOptions[i].color = i == confirmSelected ? config.accent : config.itemColor;
            }
        }

        void BuildUi()
        {
            font = UiFont.Create(style.fontNames, style.fontBaseSize, out ownsFont);
            var canvasRt = UiBuild.CreateRect("TitleCanvas", transform);
            root = canvasRt.gameObject;
            var canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 450;
            var scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = style.referenceResolution;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = style.matchWidthOrHeight;
            group = root.AddComponent<CanvasGroup>();

            // soft dark band on the left, fading out to the right
            gradient = new Texture2D(256, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int x = 0; x < 256; x++)
            {
                float u = x / 255f;
                float a = config.panelTint.a * (1f - u * u * (3f - 2f * u));
                gradient.SetPixel(x, 0, new Color(config.panelTint.r, config.panelTint.g, config.panelTint.b, a));
            }
            gradient.Apply();
            var band = UiBuild.CreateRect("Band", canvasRt).gameObject.AddComponent<RawImage>();
            band.texture = gradient;
            band.raycastTarget = false;
            band.rectTransform.anchorMin = Vector2.zero;
            band.rectTransform.anchorMax = new Vector2(0.62f, 1f);
            band.rectTransform.offsetMin = band.rectTransform.offsetMax = Vector2.zero;

            logo = UiBuild.CreateText("Logo", canvasRt, font, config.logoFontSize, Color.white, TextAnchor.LowerLeft, style);
            UiBuild.Place(logo.rectTransform, new Vector2(0f, 1f), new Vector2(150f, -150f), new Vector2(1100f, config.logoFontSize + 30f));
            logo.rectTransform.pivot = new Vector2(0f, 1f);
            var accentBar = UiBuild.CreateImage("Accent", canvasRt, config.accent);
            UiBuild.Place(accentBar.rectTransform, new Vector2(0f, 1f), new Vector2(150f, -352f), new Vector2(90f, 6f));
            logoSub = UiBuild.CreateText("LogoSub", canvasRt, font, config.subtitleFontSize, config.accent, TextAnchor.UpperLeft, null);
            UiBuild.Place(logoSub.rectTransform, new Vector2(0f, 1f), new Vector2(256f, -334f), new Vector2(900f, config.subtitleFontSize + 12f));
            tagline = UiBuild.CreateText("Tagline", canvasRt, font, config.subtitleFontSize - 8, new Color(1f, 1f, 1f, 0.8f), TextAnchor.UpperLeft, null);
            UiBuild.Place(tagline.rectTransform, new Vector2(0f, 1f), new Vector2(150f, -392f), new Vector2(1100f, config.subtitleFontSize + 8f));

            menuRoot = UiBuild.CreateRect("Menu", canvasRt);
            UiBuild.Place(menuRoot, new Vector2(0f, 0.5f), new Vector2(150f, -150f), new Vector2(700f, 400f));
            for (int i = 0; i < 5; i++)
            {
                var t = UiBuild.CreateText("Item" + i, menuRoot, font, config.itemFontSize, config.itemColor, TextAnchor.MiddleLeft, style);
                UiBuild.Place(t.rectTransform, new Vector2(0f, 1f), new Vector2(0f, -i * 74f), new Vector2(680f, config.itemFontSize + 26f));
                itemTexts.Add(t);
                var bar = UiBuild.CreateImage("Bar" + i, menuRoot, config.accent);
                UiBuild.Place(bar.rectTransform, new Vector2(0f, 1f), new Vector2(-4f, -i * 74f - 18f), new Vector2(8f, config.itemFontSize - 4f));
                itemBars.Add(bar);
            }

            footer = UiBuild.CreateText("Footer", canvasRt, font, config.footerFontSize, new Color(1f, 1f, 1f, 0.6f), TextAnchor.LowerLeft, style);
            UiBuild.Place(footer.rectTransform, new Vector2(0f, 0f), new Vector2(150f, 50f), new Vector2(1000f, config.footerFontSize + 10f));
            version = UiBuild.CreateText("Version", canvasRt, font, config.footerFontSize, new Color(1f, 1f, 1f, 0.5f), TextAnchor.LowerRight, style);
            UiBuild.Place(version.rectTransform, new Vector2(1f, 0f), new Vector2(-50f, 50f), new Vector2(800f, config.footerFontSize + 10f));

            var confirmRt = UiBuild.CreateRect("Confirm", canvasRt);
            confirmRoot = confirmRt.gameObject;
            UiBuild.Stretch(confirmRt);
            var dim = UiBuild.CreateImage("Dim", confirmRt, new Color(0f, 0f, 0f, 0.55f));
            UiBuild.Stretch(dim.rectTransform);
            var box = UiBuild.CreateImage("Box", confirmRt, new Color(0.08f, 0.09f, 0.12f, 0.95f));
            UiBuild.Place(box.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(860f, 320f));
            confirmText = UiBuild.CreateText("Text", box.rectTransform, font, 32, Color.white, TextAnchor.MiddleCenter, null);
            UiBuild.Place(confirmText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -50f), new Vector2(780f, 140f));
            confirmText.horizontalOverflow = HorizontalWrapMode.Wrap;
            for (int i = 0; i < 2; i++)
            {
                confirmOptions[i] = UiBuild.CreateText("Option" + i, box.rectTransform, font, 34, config.itemColor, TextAnchor.MiddleCenter, null);
                UiBuild.Place(confirmOptions[i].rectTransform, new Vector2(0.5f, 0f), new Vector2(i == 0 ? -170f : 170f, 50f), new Vector2(280f, 60f));
            }
            confirmRoot.SetActive(false);
        }

#if UNITY_EDITOR
        public void Configure(GameSession owner, SaveService saveService, TitleConfig settingsAsset, HudStyle hudStyle, InputActionAsset actions,
            SettingsView settingsView, PrologueView prologueView, Transform cameraPivot)
        {
            session = owner; save = saveService; config = settingsAsset; style = hudStyle; inputActions = actions;
            settings = settingsView; prologue = prologueView; pivot = cameraPivot;
        }

        public void SetWakePoint(Transform point, float yaw) { newGameWakePoint = point; newGameWakeYaw = yaw; }
#endif
    }
}
