using System;
using System.Collections.Generic;
using System.Text;
using CampusRx.Core;
using CampusRx.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace CampusRx.Characters
{
    /// <summary>
    /// Wardrobe panel: ↑↓ picks a row (8 outfit slots + skin tone + expression), ←→ changes it with a live preview
    /// on the player, Submit keeps the look, Cancel puts the old one back. The look is saved by <see cref="PlayerOutfit"/>.
    /// </summary>
    public sealed class WardrobeView : MonoBehaviour
    {
        [SerializeField] GameSession session;
        [SerializeField] WardrobeConfig config;
        [SerializeField] HudStyle style;
        [SerializeField] InputActionAsset inputActions;
        [SerializeField] CharacterRig playerRig;
        [SerializeField] Transform cameraTransform;

        // Row 0 = whole outfit set, rows 1..8 = slots, then skin and expression.
        const int SetRow = 0, SkinRow = 9, FaceRow = 10, RowCount = 11;
        static readonly FaceStyle[] Faces = (FaceStyle[])Enum.GetValues(typeof(FaceStyle));

        readonly List<string>[] options = new List<string>[8];
        readonly StringBuilder sb = new StringBuilder(512);
        InputAction navigateAction, submitAction, cancelAction;
        Font font;
        bool ownsFont, open;
        int row, navX, navY;
        CharacterAppearance original, working;
        Quaternion originalRotation, previewRotation;
        Vector3 previewPosition;
        InputActionMap playerMap;
        bool playerMapWasEnabled;
        GameObject panel;
        Text titleText, bodyText, hintText;

        public bool IsOpen => open;

        void Awake()
        {
            if (session == null || config == null || style == null || inputActions == null || playerRig == null)
            {
                Debug.LogError($"{nameof(WardrobeView)} on '{name}' needs Session, Config, Style, Input Actions and the player rig.", this);
                enabled = false;
                return;
            }
            navigateAction = inputActions.FindAction("UI/Navigate", throwIfNotFound: false);
            submitAction = inputActions.FindAction("UI/Submit", throwIfNotFound: false);
            cancelAction = inputActions.FindAction("UI/Cancel", throwIfNotFound: false);
            playerMap = inputActions.FindActionMap("Player", throwIfNotFound: false);
            Build();
            panel.SetActive(false);
        }

        void OnEnable() => Loc.LanguageChanged += Refresh;
        void OnDisable()
        {
            Loc.LanguageChanged -= Refresh;
            if (open) Close(false);
        }

        void OnDestroy()
        {
            if (ownsFont && font != null) Destroy(font);
        }

        public void Open()
        {
            if (open || !enabled || playerRig.Catalog == null) return;
            var catalog = playerRig.Catalog;
            for (int i = 0; i < options.Length; i++)
            {
                var slot = (OutfitSlot)i;
                options[i] = new List<string>();
                if (slot >= OutfitSlot.Hat) options[i].Add(""); // nothing
                foreach (var item in catalog.InSlot(slot)) // starters + whatever was bought in the shop
                    if (item.starter || OutfitUnlocks.Has(item.id)) options[i].Add(item.id);
            }
            original = playerRig.Appearance.Clone();
            working = original.Clone();
            row = 0;
            open = true;
            session.SetUiOpen(true);
            navigateAction?.Enable(); submitAction?.Enable(); cancelAction?.Enable();
            var player = playerRig.transform;
            originalRotation = player.rotation;
            if (config.facePlayerToCamera && cameraTransform != null)
            {
                var toCam = cameraTransform.position - player.position;
                toCam.y = 0f;
                if (toCam.sqrMagnitude > 0.01f) player.rotation = Quaternion.LookRotation(toCam);
            }
            // The arrow keys are both UI/Navigate and Player/Move: switch the player map off while choosing clothes,
            // and pin the player in place (LateUpdate) so nothing else can turn or slide them either.
            previewPosition = session.Player != null ? session.Player.position : player.position;
            previewRotation = player.rotation;
            playerMapWasEnabled = playerMap != null && playerMap.enabled;
            if (playerMapWasEnabled) playerMap.Disable();
            panel.SetActive(true);
            Refresh();
        }

        /// <summary>Close the wardrobe, keeping the new look or restoring the old one.</summary>
        public void Close(bool keep)
        {
            if (!open) return;
            open = false;
            if (!keep) playerRig.Apply(original);
            else if (session != null) session.Toast("toast.wardrobe_changed");
            playerRig.transform.rotation = originalRotation;
            panel.SetActive(false);
            session.SetUiOpen(false);
            if (playerMapWasEnabled && playerMap != null) playerMap.Enable();
            playerMapWasEnabled = false;
        }

        void Update()
        {
            if (!open) return;
            if (session.IsBusy) { Close(false); return; }
            Vector2 nav = navigateAction != null ? navigateAction.ReadValue<Vector2>() : Vector2.zero;
            int x = nav.x > 0.5f ? 1 : nav.x < -0.5f ? -1 : 0;
            int y = nav.y > 0.5f ? 1 : nav.y < -0.5f ? -1 : 0;
            bool left = x == -1 && navX != -1, right = x == 1 && navX != 1;
            bool up = y == 1 && navY != 1, down = y == -1 && navY != -1;
            navX = x; navY = y;

            if (cancelAction != null && cancelAction.WasPressedThisFrame()) { Close(false); return; }
            if (submitAction != null && submitAction.WasPressedThisFrame()) { Close(true); return; }
            if (up) { row = (row + RowCount - 1) % RowCount; Refresh(); }
            if (down) { row = (row + 1) % RowCount; Refresh(); }
            if (left || right) Step(right ? 1 : -1);
        }

        void LateUpdate()
        {
            if (!open) return;
            var root = session.Player;
            if (root != null && (root.position - previewPosition).sqrMagnitude > 1e-6f)
                session.TeleportPlayer(previewPosition, root.eulerAngles.y);
            var rig = playerRig.transform;
            if (Quaternion.Angle(rig.rotation, previewRotation) > 0.1f)
                rig.rotation = previewRotation;
        }

        /// <summary>Change the selected row by one option (also used by the automated tests).</summary>
        public void Step(int dir)
        {
            if (!open) return;
            var catalog = playerRig.Catalog;
            if (row == SetRow)
            {
                // Only sets whose pieces you have (starter items or bought in the shop).
                var sets = Array.FindAll(catalog.sets ?? new OutfitSet[0], x => x.IsAvailable(catalog));
                if (sets.Length == 0) return;
                int i = Array.FindIndex(sets, x => x.Matches(working));
                int next = i < 0 ? (dir > 0 ? 0 : sets.Length - 1) : (i + dir + sets.Length) % sets.Length;
                sets[next].ApplyTo(working);
            }
            else if (row < SkinRow)
            {
                var list = options[row - 1];
                if (list.Count == 0) return;
                var slot = (OutfitSlot)(row - 1);
                int i = Mathf.Max(0, list.IndexOf(working.Get(slot)));
                working.Set(slot, list[(i + dir + list.Count) % list.Count]);
            }
            else if (row == SkinRow && catalog.skinTones.Length > 0)
            {
                int i = Mathf.Max(0, Array.FindIndex(catalog.skinTones, c => Same(c, working.skin)));
                working.skin = catalog.skinTones[(i + dir + catalog.skinTones.Length) % catalog.skinTones.Length];
            }
            else if (row == FaceRow)
            {
                int i = Mathf.Max(0, Array.IndexOf(Faces, working.face));
                working.face = Faces[(i + dir + Faces.Length) % Faces.Length];
            }
            playerRig.Apply(working);
            Refresh();
        }

        static bool Same(Color a, Color b) =>
            Mathf.Abs(a.r - b.r) < 0.004f && Mathf.Abs(a.g - b.g) < 0.004f && Mathf.Abs(a.b - b.b) < 0.004f;

        public void SelectRow(int index)
        {
            row = Mathf.Clamp(index, 0, RowCount - 1);
            Refresh();
        }

        string ValueText(int r)
        {
            if (r == SetRow)
            {
                int i = Array.FindIndex(playerRig.Catalog.sets, x => x.Matches(working));
                return i < 0 ? Loc.Get("wardrobe.set_custom") : Loc.Get("outfit.set." + playerRig.Catalog.sets[i].id);
            }
            if (r < SkinRow)
            {
                string id = working.Get((OutfitSlot)(r - 1));
                return string.IsNullOrEmpty(id) ? Loc.Get("wardrobe.none") : Loc.Get("outfit." + id);
            }
            if (r == SkinRow)
            {
                int i = Array.FindIndex(playerRig.Catalog.skinTones, c => Same(c, working.skin));
                return Loc.Get("wardrobe.skin_n", Mathf.Max(0, i) + 1);
            }
            return Loc.Get("face." + (int)working.face);
        }

        /// <summary>"3/12": position of the current choice in its row.</summary>
        string CountText(int r)
        {
            var catalog = playerRig.Catalog;
            if (r == SetRow)
            {
                int i = Array.FindIndex(catalog.sets, x => x.Matches(working));
                return i < 0 ? $"-/{catalog.sets.Length}" : $"{i + 1}/{catalog.sets.Length}";
            }
            if (r < SkinRow)
            {
                var list = options[r - 1];
                return $"{Mathf.Max(0, list.IndexOf(working.Get((OutfitSlot)(r - 1)))) + 1}/{list.Count}";
            }
            if (r == SkinRow)
                return $"{Mathf.Max(0, Array.FindIndex(catalog.skinTones, c => Same(c, working.skin))) + 1}/{catalog.skinTones.Length}";
            return $"{Mathf.Max(0, Array.IndexOf(Faces, working.face)) + 1}/{Faces.Length}";
        }

        void Refresh()
        {
            if (!open || panel == null) return;
            titleText.text = Loc.Get("wardrobe.title");
            sb.Clear();
            string sel = ColorUtility.ToHtmlStringRGB(config.selectedColor);
            for (int r = 0; r < RowCount; r++)
            {
                string label = Loc.Get(r == SetRow ? "wardrobe.row.set" : "wardrobe.row." + (r - 1));
                string mute = ColorUtility.ToHtmlStringRGB(config.mutedColor);
                if (r == row) sb.Append("<color=#").Append(sel).Append(">▶ ").Append(label).Append("    ◀ ").Append(ValueText(r)).Append(" ▶  ").Append(CountText(r)).Append("</color>");
                else sb.Append("    ").Append(label).Append("    ").Append(ValueText(r)).Append("  <color=#").Append(mute).Append(">").Append(CountText(r)).Append("</color>");
                sb.Append('\n');
            }
            bodyText.text = sb.ToString();
            hintText.text = Loc.Get("wardrobe.keys");
        }

        void Build()
        {
            font = UiFont.Create(style.fontNames, style.fontBaseSize, out ownsFont);
            var canvasGo = new GameObject("Wardrobe Canvas", typeof(RectTransform));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = style.sortingOrder + 6;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = style.referenceResolution;
            scaler.matchWidthOrHeight = style.matchWidthOrHeight;

            var back = UiBuild.CreateImage("Panel", canvasGo.transform, config.panelColor).rectTransform;
            UiBuild.Place(back, new Vector2(0f, 0.5f), config.panelOffset, config.panelSize);
            panel = back.gameObject;
            float w = config.panelSize.x, h = config.panelSize.y;
            titleText = UiBuild.CreateText("Title", back, font, config.titleFontSize, config.selectedColor, TextAnchor.UpperLeft, null);
            UiBuild.Place(titleText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -24f), new Vector2(w - 56f, 60f));
            bodyText = UiBuild.CreateText("Rows", back, font, config.rowFontSize, config.textColor, TextAnchor.UpperLeft, null);
            bodyText.supportRichText = true;
            bodyText.lineSpacing = config.rowHeight / Mathf.Max(1f, config.rowFontSize * 1.15f);
            UiBuild.Place(bodyText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -100f), new Vector2(w - 56f, h - 170f));
            hintText = UiBuild.CreateText("Keys", back, font, config.hintFontSize, config.mutedColor, TextAnchor.LowerLeft, null);
            UiBuild.Place(hintText.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 20f), new Vector2(w - 56f, 40f));
        }

#if UNITY_EDITOR
        public void Configure(GameSession owner, WardrobeConfig settings, HudStyle hudStyle, InputActionAsset actions, CharacterRig rig, Transform cam)
        {
            session = owner; config = settings; style = hudStyle; inputActions = actions; playerRig = rig; cameraTransform = cam;
        }
#endif
    }
}
