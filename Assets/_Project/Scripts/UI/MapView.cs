using System.Collections.Generic;
using CampusRx.Core;
using CampusRx.Phone;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace CampusRx.UI
{
    /// <summary>
    /// 校园地图, full screen (M, or Enter on the phone's map app): the painted campus map with round icons for every
    /// place, you, and the destination pin; a list of places on the right. Pan with WASD / left stick / mouse drag,
    /// zoom with the wheel / Q E / triggers, pick a place with ↑↓ or a click (or click anywhere for a free point),
    /// Enter / double-click to navigate there (the guide line leads you; it clears itself on arrival), X / Backspace
    /// to cancel navigation, Esc / M to close.
    /// </summary>
    public sealed class MapView : MonoBehaviour
    {
        [SerializeField] GameSession session;
        [SerializeField] PhoneConfig phoneConfig;
        [SerializeField] MapViewConfig config;

        InputAction toggleAction;
        bool open;
        float zoom = 0.45f;
        Vector2 centre = new Vector2(0.5f, 0.5f);
        Rect crop;

        // selection: index into places, or -1 with a free point
        readonly List<CampusPlace> places = new List<CampusPlace>();
        int selected;
        Vector3? freePoint;
        float lastClickTime = -1f;
        Vector2 pressPos;
        bool pressing, dragging;
        Vector2 dragUvStart, dragMouseStart;

        // view
        GameObject root;
        Font font;
        bool ownsFont;
        Sprite circle;
        RectTransform mapRect, playerMarker, pin, selRing;
        RawImage mapImage;
        readonly List<RectTransform> icons = new List<RectTransform>();
        readonly List<Text> labels = new List<Text>();
        readonly List<Text> rows = new List<Text>();
        RectTransform rowHighlight;
        Text navText, infoText, hintText;
        int listOffset;
        int visibleRows;

        public bool IsOpen => open;
        public int SelectedIndex => selected;
        public IReadOnlyList<CampusPlace> Places => places;

        void Awake()
        {
            if (config == null) return;
            toggleAction = new InputAction("ToggleMap", InputActionType.Button);
            toggleAction.AddBinding(KeyBindings.Path("map", config.toggleBinding));
            if (!string.IsNullOrEmpty(config.toggleBindingGamepad)) toggleAction.AddBinding(config.toggleBindingGamepad);
            zoom = config.startZoom;
        }

        void OnEnable()
        {
            toggleAction?.Enable();
            KeyBindings.Changed += Rebind;
        }

        void OnDisable()
        {
            KeyBindings.Changed -= Rebind;
            toggleAction?.Disable();
        }

        void Rebind() => toggleAction?.ApplyBindingOverride(0, KeyBindings.Path("map", config.toggleBinding));

        void OnDestroy()
        {
            toggleAction?.Dispose();
            if (root != null) Destroy(root);
            if (ownsFont && font != null) Destroy(font);
            if (circle != null) { Destroy(circle.texture); Destroy(circle); }
        }

        void Update()
        {
            if (session == null || config == null) return;
            bool toggle = toggleAction != null && toggleAction.WasPressedThisFrame();
            if (!open)
            {
                if (toggle && !session.UiOpen && !session.IsBusy) SetOpen(true);
                return;
            }
            if (session.IsBusy) { SetOpen(false); return; }
            var kb = Keyboard.current;
            var pad = Gamepad.current;
            bool padToggle = pad != null && pad.dpad.down.wasPressedThisFrame; // d-pad down moves in the list while open
            if ((toggle && !padToggle) || (kb != null && kb.escapeKey.wasPressedThisFrame) || (pad != null && pad.buttonEast.wasPressedThisFrame))
            {
                SetOpen(false);
                return;
            }
            HandleInput(kb, pad);
            Layout();
        }

        /// <summary>Open / close. Opening from the phone (Enter on the map app) centres on the player.</summary>
        public void SetOpen(bool value)
        {
            if (open == value || config == null) return;
            if (value && root == null) Build();
            open = value;
            root.SetActive(value);
            session.SetUiOpen(value);
            if (value)
            {
                RefreshPlaces();
                centre = session.Player != null ? WorldToUv(session.Player.position) : new Vector2(0.5f, 0.5f);
                freePoint = null;
                selected = Mathf.Clamp(SelectedFromNavigation(), 0, Mathf.Max(0, places.Count - 1));
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                RefreshList();
                Layout();
            }
            else
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
        }

        int SelectedFromNavigation()
        {
            string id = session.ManualNavigationPlaceId ?? session.NavigationTargetId;
            for (int i = 0; i < places.Count; i++) if (places[i].PlaceId == id) return i;
            return 0;
        }

        // ------------------------------------------------------------------ input

        void HandleInput(Keyboard kb, Gamepad pad)
        {
            float dt = Time.unscaledDeltaTime;
            // Pan.
            Vector2 pan = Vector2.zero;
            if (kb != null)
            {
                if (kb.wKey.isPressed) pan.y += 1f;
                if (kb.sKey.isPressed) pan.y -= 1f;
                if (kb.aKey.isPressed) pan.x -= 1f;
                if (kb.dKey.isPressed) pan.x += 1f;
            }
            if (pad != null) pan += pad.leftStick.ReadValue();
            if (pan.sqrMagnitude > 0.01f) centre += pan * (config.panSpeed * zoom * dt);
            // Zoom.
            float zoomIn = 0f;
            if (kb != null) { if (kb.eKey.isPressed || kb.equalsKey.isPressed) zoomIn += 1f; if (kb.qKey.isPressed || kb.minusKey.isPressed) zoomIn -= 1f; }
            if (pad != null) zoomIn += pad.rightTrigger.ReadValue() - pad.leftTrigger.ReadValue();
            if (Mathf.Abs(zoomIn) > 0.05f) zoom = Mathf.Clamp(zoom * Mathf.Pow(config.wheelZoomStep, -zoomIn * dt * 6f), config.minZoom, 1f);
            // List.
            int move = 0;
            if (kb != null) { if (kb.upArrowKey.wasPressedThisFrame) move = -1; if (kb.downArrowKey.wasPressedThisFrame) move = 1; }
            if (pad != null) { if (pad.dpad.up.wasPressedThisFrame) move = -1; if (pad.dpad.down.wasPressedThisFrame) move = 1; }
            if (move != 0 && places.Count > 0)
            {
                selected = ((freePoint.HasValue ? 0 : selected) + move + places.Count) % places.Count;
                freePoint = null;
                centre = WorldToUv(places[selected].Entrance);
                RefreshList();
            }
            bool confirm = (kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame))
                           || (pad != null && pad.buttonSouth.wasPressedThisFrame);
            if (confirm) NavigateToSelection();
            bool cancelNav = (kb != null && (kb.xKey.wasPressedThisFrame || kb.backspaceKey.wasPressedThisFrame || kb.deleteKey.wasPressedThisFrame))
                             || (pad != null && pad.buttonWest.wasPressedThisFrame);
            if (cancelNav && session.HasManualNavigation)
            {
                session.ClearManualNavigation();
                session.Toast("map.nav_cleared");
                RefreshList();
            }
            HandleMouse();
            ClampView();
        }

        void HandleMouse()
        {
            var mouse = Mouse.current;
            if (mouse == null) return;
            Vector2 screen = mouse.position.ReadValue();
            bool overMap = RectTransformUtility.ScreenPointToLocalPointInRectangle(mapRect, screen, null, out var local)
                           && mapRect.rect.Contains(local);
            float wheel = mouse.scroll.ReadValue().y;
            if (overMap && Mathf.Abs(wheel) > 0.01f)
            {
                // Zoom about the cursor.
                Vector2 before = LocalToUv(local);
                zoom = Mathf.Clamp(zoom * (wheel > 0f ? 1f / config.wheelZoomStep : config.wheelZoomStep), config.minZoom, 1f);
                ClampView();
                Vector2 after = LocalToUv(local);
                centre += before - after;
            }
            if (mouse.leftButton.wasPressedThisFrame && overMap)
            {
                pressing = true; dragging = false;
                pressPos = screen; dragMouseStart = local; dragUvStart = centre;
            }
            if (pressing && mouse.leftButton.isPressed)
            {
                if (!dragging && (screen - pressPos).magnitude > config.clickSlop) dragging = true;
                if (dragging && RectTransformUtility.ScreenPointToLocalPointInRectangle(mapRect, screen, null, out var now))
                {
                    Vector2 size = mapRect.rect.size;
                    centre = dragUvStart - new Vector2((now.x - dragMouseStart.x) / size.x, (now.y - dragMouseStart.y) / size.y) * zoom;
                }
            }
            if (pressing && mouse.leftButton.wasReleasedThisFrame)
            {
                pressing = false;
                if (!dragging && overMap)
                {
                    bool same = ClickAt(local);
                    if (same && Time.unscaledTime - lastClickTime < 0.4f) NavigateToSelection();
                    lastClickTime = Time.unscaledTime;
                }
            }
            if (mouse.rightButton.wasPressedThisFrame && overMap)
            {
                ClickAt(local);
                NavigateToSelection();
            }
        }

        /// <summary>Select the icon under the click, or a free point. Returns true if the selection did not change.</summary>
        bool ClickAt(Vector2 local)
        {
            int best = -1;
            float bestD = config.iconPickRadius;
            for (int i = 0; i < places.Count; i++)
            {
                Vector2 p = UvToLocal(WorldToUv(places[i].Entrance));
                float d = (p - local).magnitude;
                if (d < bestD) { bestD = d; best = i; }
            }
            if (best >= 0)
            {
                bool same = !freePoint.HasValue && best == selected;
                selected = best;
                freePoint = null;
                RefreshList();
                return same;
            }
            Vector3 world = UvToWorld(LocalToUv(local));
            if (NavMesh.SamplePosition(world, out var hit, 8f, NavMesh.AllAreas)) world = hit.position;
            bool samePoint = freePoint.HasValue && (freePoint.Value - world).magnitude < 3f;
            freePoint = world;
            RefreshList();
            return samePoint;
        }

        /// <summary>Navigate to the selected place (or the free point), close the map.</summary>
        public void NavigateToSelection()
        {
            if (freePoint.HasValue)
            {
                session.ManualNavigationPlaceId = null;
                session.ManualNavigationPoint = freePoint.Value;
                session.Toast("map.nav_set_point");
            }
            else if (selected >= 0 && selected < places.Count)
            {
                session.ManualNavigationPoint = null;
                session.ManualNavigationPlaceId = places[selected].PlaceId;
                session.Toast("map.nav_set", PlaceName(places[selected]));
            }
            else return;
            SetOpen(false);
        }

        /// <summary>Tests: pick a place by id (as if chosen in the list).</summary>
        public bool Select(string placeId)
        {
            for (int i = 0; i < places.Count; i++)
                if (places[i].PlaceId == placeId) { selected = i; freePoint = null; RefreshList(); return true; }
            return false;
        }

        /// <summary>Tests: pick a free point.</summary>
        public void SelectPoint(Vector3 world) { freePoint = world; RefreshList(); }

        // ------------------------------------------------------------------ geometry

        Vector2 WorldToUv(Vector3 w) => new Vector2(
            Mathf.InverseLerp(phoneConfig.mapWorldMin.x, phoneConfig.mapWorldMax.x, w.x),
            Mathf.InverseLerp(phoneConfig.mapWorldMin.y, phoneConfig.mapWorldMax.y, w.z));

        Vector3 UvToWorld(Vector2 uv) => new Vector3(
            Mathf.Lerp(phoneConfig.mapWorldMin.x, phoneConfig.mapWorldMax.x, uv.x), 0f,
            Mathf.Lerp(phoneConfig.mapWorldMin.y, phoneConfig.mapWorldMax.y, uv.y));

        Vector2 UvToLocal(Vector2 uv)
        {
            var size = mapRect.rect.size;
            return new Vector2(((uv.x - crop.x) / crop.width - 0.5f) * size.x, ((uv.y - crop.y) / crop.height - 0.5f) * size.y);
        }

        Vector2 LocalToUv(Vector2 local)
        {
            var size = mapRect.rect.size;
            return new Vector2(crop.x + (local.x / size.x + 0.5f) * crop.width, crop.y + (local.y / size.y + 0.5f) * crop.height);
        }

        void ClampView()
        {
            float h = zoom * 0.5f;
            centre.x = Mathf.Clamp(centre.x, h, 1f - h);
            centre.y = Mathf.Clamp(centre.y, h, 1f - h);
            crop = new Rect(centre.x - h, centre.y - h, zoom, zoom);
        }

        // ------------------------------------------------------------------ layout

        void Layout()
        {
            ClampView();
            mapImage.uvRect = crop;
            bool labelsOn = zoom <= config.labelsBelowZoom;
            for (int i = 0; i < places.Count && i < icons.Count; i++)
            {
                Vector2 uv = WorldToUv(places[i].Entrance);
                bool visible = crop.Contains(uv);
                icons[i].gameObject.SetActive(visible);
                if (!visible) continue;
                icons[i].anchoredPosition = UvToLocal(uv);
                labels[i].gameObject.SetActive(labelsOn || i == selected);
                icons[i].localScale = Vector3.one * (i == selected && !freePoint.HasValue ? 1.3f : 1f);
            }
            if (session.Player != null)
            {
                Vector2 uv = WorldToUv(session.Player.position);
                playerMarker.gameObject.SetActive(crop.Contains(uv));
                playerMarker.anchoredPosition = UvToLocal(uv);
                playerMarker.localRotation = Quaternion.Euler(0f, 0f, -session.Player.eulerAngles.y + 45f);
            }
            // Destination pin: the navigation target, or the free point being chosen.
            Vector3? dest = freePoint ?? session.ManualNavigationPoint;
            if (!dest.HasValue && !string.IsNullOrEmpty(session.ManualNavigationPlaceId) && session.Campus != null
                && session.Campus.TryGet(session.ManualNavigationPlaceId, out var target))
                dest = target.Entrance;
            if (dest.HasValue)
            {
                Vector2 uv = WorldToUv(dest.Value);
                pin.gameObject.SetActive(crop.Contains(uv));
                pin.anchoredPosition = UvToLocal(uv) + new Vector2(0f, config.iconSize * 0.7f);
            }
            else pin.gameObject.SetActive(false);
            if (!freePoint.HasValue && selected >= 0 && selected < places.Count)
            {
                Vector2 uv = WorldToUv(places[selected].Entrance);
                selRing.gameObject.SetActive(crop.Contains(uv));
                selRing.anchoredPosition = UvToLocal(uv);
            }
            else selRing.gameObject.SetActive(false);
        }

        void RefreshPlaces()
        {
            places.Clear();
            if (session.Campus != null)
                foreach (var p in session.Campus.Places)
                    if (p != null && !string.IsNullOrEmpty(p.PlaceId)) places.Add(p);
            places.Sort((a, b) => string.CompareOrdinal(a.PlaceId, b.PlaceId));
            // (Re)build icons to match.
            foreach (var i in icons) if (i != null) Destroy(i.gameObject);
            icons.Clear(); labels.Clear();
            foreach (var p in places)
            {
                var icon = new GameObject("Icon_" + p.PlaceId, typeof(RectTransform)).GetComponent<RectTransform>();
                icon.SetParent(mapRect, false);
                icon.sizeDelta = Vector2.one * config.iconSize;
                var img = icon.gameObject.AddComponent<Image>();
                img.sprite = circle;
                img.color = config.IconColor(p.PlaceId);
                img.raycastTarget = false;
                var outline = icon.gameObject.AddComponent<Outline>();
                outline.effectColor = Color.white;
                outline.effectDistance = new Vector2(2f, -2f);
                string name = PlaceName(p);
                var glyph = UiBuild.CreateText("Glyph", icon, font, Mathf.RoundToInt(config.iconSize * 0.55f), Color.white, TextAnchor.MiddleCenter, null);
                UiBuild.Stretch(glyph.rectTransform);
                glyph.text = name.Length > 0 ? name.Substring(0, 1) : "?";
                var label = UiBuild.CreateText("Label", icon, font, config.labelFontSize, config.labelColor, TextAnchor.UpperCenter, null);
                label.gameObject.AddComponent<Outline>().effectColor = new Color(1f, 1f, 1f, 0.9f);
                UiBuild.Place(label.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, -config.labelFontSize * 0.8f), new Vector2(240f, config.labelFontSize + 8f));
                label.text = name;
                icons.Add(icon); labels.Add(label);
            }
            selRing.SetAsLastSibling();
            pin.SetAsLastSibling();
            playerMarker.SetAsLastSibling();
        }

        static string PlaceName(CampusPlace p) => Loc.Get("place." + p.PlaceId);

        void RefreshList()
        {
            if (rows.Count == 0) return;
            if (selected < listOffset) listOffset = selected;
            if (selected >= listOffset + visibleRows) listOffset = selected - visibleRows + 1;
            for (int r = 0; r < rows.Count; r++)
            {
                int i = listOffset + r;
                bool has = i < places.Count;
                rows[r].gameObject.SetActive(has);
                if (!has) continue;
                bool nav = places[i].PlaceId == session.ManualNavigationPlaceId;
                rows[r].text = (nav ? "★ " : "   ") + PlaceName(places[i]);
                rows[r].color = config.textColor;
            }
            int sel = selected - listOffset;
            rowHighlight.gameObject.SetActive(!freePoint.HasValue && sel >= 0 && sel < rows.Count);
            if (rowHighlight.gameObject.activeSelf) rowHighlight.anchoredPosition = new Vector2(0f, -sel * config.rowHeight);
            // Current navigation and what Enter will do.
            string current = session.ManualNavigationPoint.HasValue ? Loc.Get("map.point")
                : !string.IsNullOrEmpty(session.ManualNavigationPlaceId) && session.Campus != null && session.Campus.TryGet(session.ManualNavigationPlaceId, out var cp) ? PlaceName(cp)
                : Loc.Get("map.none");
            navText.text = Loc.Get("map.current", current);
            if (freePoint.HasValue && session.Player != null)
                infoText.text = Loc.Get("map.selected_point", Mathf.RoundToInt(Vector3.Distance(session.Player.position, freePoint.Value)));
            else if (selected >= 0 && selected < places.Count && session.Player != null)
                infoText.text = Loc.Get("map.selected", PlaceName(places[selected]), Mathf.RoundToInt(Vector3.Distance(session.Player.position, places[selected].Entrance)));
            else infoText.text = "";
        }

        void Build()
        {
            font = UiFont.Create(config.fontNames, config.fontBaseSize, out ownsFont);
            circle = MakeCircle(64);
            var canvasRect = UiBuild.CreateRect("MapCanvas", transform);
            root = canvasRect.gameObject;
            var canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = config.sortingOrder;
            var scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = config.referenceResolution;
            scaler.matchWidthOrHeight = config.matchWidthOrHeight;
            UiBuild.Stretch(UiBuild.CreateImage("Backdrop", canvasRect, config.backdropColor).rectTransform);

            float gap = 40f, total = config.mapSize + gap + config.listWidth;
            float left = -total * 0.5f;
            // Map with a white frame.
            var frame = UiBuild.CreateImage("MapFrame", canvasRect, config.frameColor).rectTransform;
            UiBuild.Place(frame, new Vector2(0.5f, 0.5f), new Vector2(left + config.mapSize * 0.5f, 0f), Vector2.one * (config.mapSize + 16f));
            mapRect = UiBuild.CreateRect("Map", frame);
            UiBuild.Place(mapRect, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.one * config.mapSize);
            mapRect.gameObject.AddComponent<RectMask2D>();
            mapImage = mapRect.gameObject.AddComponent<RawImage>();
            mapImage.texture = phoneConfig != null ? phoneConfig.mapTexture : null;
            mapImage.raycastTarget = false;

            selRing = new GameObject("SelectRing", typeof(RectTransform)).GetComponent<RectTransform>();
            selRing.SetParent(mapRect, false);
            selRing.sizeDelta = Vector2.one * (config.iconSize + 18f);
            var ringImg = selRing.gameObject.AddComponent<Image>();
            ringImg.sprite = circle;
            ringImg.color = new Color(1f, 0.85f, 0.3f, 0.75f);
            pin = UiBuild.CreateImage("Pin", mapRect, config.pinColor).rectTransform;
            pin.GetComponent<Image>().sprite = circle;
            pin.sizeDelta = Vector2.one * (config.iconSize * 0.8f);
            var star = UiBuild.CreateText("Star", pin, font, Mathf.RoundToInt(config.iconSize * 0.55f), Color.white, TextAnchor.MiddleCenter, null);
            UiBuild.Stretch(star.rectTransform);
            star.text = "★";
            playerMarker = UiBuild.CreateImage("You", mapRect, config.playerColor).rectTransform;
            playerMarker.sizeDelta = Vector2.one * 20f;
            var nose = UiBuild.CreateImage("Nose", playerMarker, Color.white).rectTransform;
            UiBuild.Place(nose, new Vector2(1f, 1f), Vector2.zero, Vector2.one * 8f);

            // List panel.
            var panel = UiBuild.CreateImage("Panel", canvasRect, config.panelColor).rectTransform;
            UiBuild.Place(panel, new Vector2(0.5f, 0.5f), new Vector2(left + config.mapSize + gap + config.listWidth * 0.5f, 0f), new Vector2(config.listWidth, config.mapSize + 16f));
            var title = UiBuild.CreateText("Title", panel, font, config.titleFontSize, config.accentColor, TextAnchor.MiddleLeft, null);
            UiBuild.Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -50f), new Vector2(config.listWidth - 60f, 60f));
            title.text = Loc.Get("map.title");
            navText = UiBuild.CreateText("Nav", panel, font, config.rowFontSize - 2, config.textColor, TextAnchor.MiddleLeft, null);
            UiBuild.Place(navText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -100f), new Vector2(config.listWidth - 60f, 40f));
            infoText = UiBuild.CreateText("Info", panel, font, config.rowFontSize - 4, config.mutedColor, TextAnchor.MiddleLeft, null);
            infoText.horizontalOverflow = HorizontalWrapMode.Wrap;
            UiBuild.Place(infoText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -145f), new Vector2(config.listWidth - 60f, 50f));

            float listTop = 190f, listBottom = 120f;
            visibleRows = Mathf.Max(3, Mathf.FloorToInt((config.mapSize + 16f - listTop - listBottom) / config.rowHeight));
            var list = UiBuild.CreateRect("List", panel);
            UiBuild.Place(list, new Vector2(0.5f, 1f), new Vector2(0f, -listTop - visibleRows * config.rowHeight * 0.5f), new Vector2(config.listWidth - 40f, visibleRows * config.rowHeight));
            rowHighlight = UiBuild.CreateImage("Highlight", list, config.selectedRowColor).rectTransform;
            rowHighlight.anchorMin = rowHighlight.anchorMax = new Vector2(0.5f, 1f);
            rowHighlight.pivot = new Vector2(0.5f, 1f);
            rowHighlight.sizeDelta = new Vector2(config.listWidth - 40f, config.rowHeight);
            for (int r = 0; r < visibleRows; r++)
            {
                var t = UiBuild.CreateText("Row" + r, list, font, config.rowFontSize, config.textColor, TextAnchor.MiddleLeft, null);
                t.rectTransform.anchorMin = t.rectTransform.anchorMax = new Vector2(0.5f, 1f);
                t.rectTransform.pivot = new Vector2(0.5f, 1f);
                t.rectTransform.sizeDelta = new Vector2(config.listWidth - 60f, config.rowHeight);
                t.rectTransform.anchoredPosition = new Vector2(0f, -r * config.rowHeight);
                rows.Add(t);
            }
            hintText = UiBuild.CreateText("Hint", panel, font, config.hintFontSize, config.mutedColor, TextAnchor.LowerLeft, null);
            hintText.horizontalOverflow = HorizontalWrapMode.Wrap;
            UiBuild.Place(hintText.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 60f), new Vector2(config.listWidth - 60f, 100f));
            hintText.text = Loc.Get("map.hint");
            root.SetActive(false);
        }

        static Sprite MakeCircle(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            float r = size * 0.5f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = new Vector2(x + 0.5f - r, y + 0.5f - r).magnitude;
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(r - d)));
                }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

#if UNITY_EDITOR
        public void Configure(GameSession owner, PhoneConfig phone, MapViewConfig settings)
        {
            session = owner; phoneConfig = phone; config = settings;
        }
#endif
    }
}
