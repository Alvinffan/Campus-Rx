using System;
using UnityEngine;

namespace CampusRx.UI
{
    /// <summary>Icon colour for places whose id starts with <see cref="idPrefix"/>.</summary>
    [Serializable]
    public sealed class MapIconStyle
    {
        public string idPrefix;
        public Color color = Color.grey;
        public MapIconStyle(string prefix, Color c) { idPrefix = prefix; color = c; }
    }

    /// <summary>The full-screen campus map (M): look, zoom range and controls.</summary>
    [CreateAssetMenu(menuName = "Campus Rx/UI/Map View Config", fileName = "MapViewConfig")]
    public sealed class MapViewConfig : ScriptableObject
    {
        [Header("Keys")]
        public string toggleBinding = "<Keyboard>/m";
        public string toggleBindingGamepad = "<Gamepad>/dpad/down";

        [Header("Zoom (fraction of the whole map shown)")]
        [Range(0.05f, 1f)] public float minZoom = 0.12f;
        [Range(0.05f, 1f)] public float startZoom = 0.45f;
        [Min(1.01f)] public float wheelZoomStep = 1.15f;
        [Tooltip("Keys / stick pan speed: fraction of the shown map per second.")]
        [Min(0.05f)] public float panSpeed = 0.7f;
        [Tooltip("Labels appear when less than this fraction of the map is shown.")]
        [Range(0.05f, 1f)] public float labelsBelowZoom = 0.6f;
        [Tooltip("Pixels the mouse may move for a press to still count as a click.")]
        [Min(0f)] public float clickSlop = 6f;
        [Tooltip("Click this close to an icon (pixels) to pick the place.")]
        [Min(4f)] public float iconPickRadius = 26f;

        [Header("Look")]
        public Vector2 referenceResolution = new Vector2(1920f, 1080f);
        [Range(0f, 1f)] public float matchWidthOrHeight = 0.5f;
        public int sortingOrder = 150;
        public string[] fontNames = { "PingFang SC", "Hiragino Sans GB", "Microsoft YaHei", "Noto Sans CJK SC", "Arial Unicode MS", "Arial" };
        [Min(8)] public int fontBaseSize = 28;
        [Min(8)] public int titleFontSize = 40;
        [Min(8)] public int rowFontSize = 26;
        [Min(8)] public int labelFontSize = 20;
        [Min(8)] public int hintFontSize = 20;
        [Min(100f)] public float mapSize = 960f;
        [Min(100f)] public float listWidth = 640f;
        [Min(20f)] public float rowHeight = 44f;
        [Min(10f)] public float iconSize = 34f;
        public Color backdropColor = new Color(0.05f, 0.06f, 0.08f, 0.82f);
        public Color panelColor = new Color(0.97f, 0.96f, 0.93f, 0.98f);
        public Color frameColor = new Color(1f, 1f, 1f, 1f);
        public Color textColor = new Color(0.15f, 0.15f, 0.17f, 1f);
        public Color mutedColor = new Color(0.48f, 0.48f, 0.50f, 1f);
        public Color accentColor = new Color(0.18f, 0.55f, 0.42f, 1f);
        public Color selectedRowColor = new Color(1f, 0.85f, 0.45f, 0.6f);
        public Color playerColor = new Color(0.90f, 0.30f, 0.25f, 1f);
        public Color pinColor = new Color(0.90f, 0.20f, 0.30f, 1f);
        public Color labelColor = new Color(0.12f, 0.13f, 0.16f, 1f);
        public Color defaultIconColor = new Color(0.45f, 0.45f, 0.48f, 1f);
        public MapIconStyle[] iconStyles =
        {
            new MapIconStyle("dorm", new Color(0.40f, 0.62f, 0.85f)),
            new MapIconStyle("teaching", new Color(0.52f, 0.45f, 0.76f)),
            new MapIconStyle("canteen", new Color(0.90f, 0.55f, 0.20f)),
            new MapIconStyle("lab", new Color(0.25f, 0.52f, 0.56f)),
            new MapIconStyle("library", new Color(0.22f, 0.50f, 0.78f)),
            new MapIconStyle("museum", new Color(0.64f, 0.30f, 0.47f)),
            new MapIconStyle("shop", new Color(0.38f, 0.64f, 0.30f)),
            new MapIconStyle("parcel", new Color(0.70f, 0.40f, 0.10f)),
            new MapIconStyle("sports", new Color(0.20f, 0.55f, 0.30f)),
            new MapIconStyle("club", new Color(0.78f, 0.45f, 0.62f)),
            new MapIconStyle("gate", new Color(0.55f, 0.55f, 0.55f)),
        };

        public Color IconColor(string placeId)
        {
            if (!string.IsNullOrEmpty(placeId) && iconStyles != null)
                foreach (var s in iconStyles)
                    if (s != null && !string.IsNullOrEmpty(s.idPrefix) && placeId.StartsWith(s.idPrefix)) return s.color;
            return defaultIconColor;
        }
    }
}
