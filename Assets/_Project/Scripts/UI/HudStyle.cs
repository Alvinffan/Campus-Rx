using UnityEngine;

namespace CampusRx.UI
{
    /// <summary>Look and timing of the in-game HUD. All sizes are in reference pixels (1920x1080 canvas).</summary>
    [CreateAssetMenu(fileName = "HudStyle", menuName = "Campus Rx/HUD Style")]
    public sealed class HudStyle : ScriptableObject
    {
        [Header("Canvas")]
        public Vector2 referenceResolution = new Vector2(1920f, 1080f);
        [Tooltip("CanvasScaler match: 0 = width, 1 = height.")]
        [Range(0f, 1f)] public float matchWidthOrHeight = 0.5f;
        public int sortingOrder = 100;

        [Header("Font")]
        [Tooltip("OS fonts tried in order; the first installed one is used. Must cover Chinese on Mac and Windows.")]
        public string[] fontNames = { "PingFang SC", "Hiragino Sans GB", "Microsoft YaHei", "Noto Sans CJK SC", "Arial Unicode MS", "Arial" };
        [Tooltip("Base size of the dynamic font atlas. Each Text sets its own size.")]
        [Min(8)] public int fontBaseSize = 32;
        [Min(8)] public int clockFontSize = 40;
        [Min(8)] public int weekFontSize = 24;
        [Min(8)] public int classLineFontSize = 24;
        [Min(8)] public int statsFontSize = 26;
        [Min(8)] public int promptFontSize = 30;
        [Min(8)] public int toastFontSize = 26;
        [Tooltip("Line height as a multiple of font size, used to stack lines.")]
        [Min(1f)] public float lineHeight = 1.45f;

        [Header("Colours")]
        public Color textColor = Color.white;
        public Color classLineColor = new Color(1f, 0.87f, 0.45f, 1f);
        public Color promptColor = Color.white;
        public Color outlineColor = new Color(0f, 0f, 0f, 0.75f);
        public Vector2 outlineDistance = new Vector2(1.5f, -1.5f);
        public Color energyBarBackColor = new Color(0f, 0f, 0f, 0.45f);
        public Color energyBarColor = new Color(0.45f, 0.85f, 0.4f, 1f);
        public Color energyBarLowColor = new Color(0.95f, 0.4f, 0.3f, 1f);
        public Color toastBackColor = new Color(0.08f, 0.08f, 0.12f, 0.75f);
        public Color toastTextColor = Color.white;
        public Color promptBackColor = new Color(0.08f, 0.08f, 0.12f, 0.6f);
        public Color fadeColor = Color.black;

        [Header("Layout")]
        [Tooltip("Distance of the corner blocks (stats, clock) from the screen edges.")]
        public Vector2 screenMargin = new Vector2(40f, 30f);
        [Tooltip("Width of the top-left stats block and the energy bar.")]
        [Min(50f)] public float statsWidth = 320f;
        [Min(2f)] public float energyBarHeight = 10f;
        [Tooltip("Gap above and below the energy bar.")]
        [Min(0f)] public float energyBarGap = 4f;
        [Tooltip("Width of the top-right clock block (text is right-aligned inside).")]
        [Min(50f)] public float clockWidth = 700f;
        [Tooltip("Distance of the interaction prompt from the bottom of the screen.")]
        [Min(0f)] public float promptBottomOffset = 150f;
        [Tooltip("Horizontal / vertical padding inside the prompt and toast backgrounds.")]
        public Vector2 boxPadding = new Vector2(22f, 8f);

        [Header("Toasts")]
        [Tooltip("Distance of the first toast from the top of the screen (toasts stack downward, centred).")]
        [Min(0f)] public float toastTopOffset = 150f;
        [Tooltip("Vertical distance between stacked toasts.")]
        [Min(10f)] public float toastSpacing = 50f;
        [Tooltip("Total time a toast is visible, including its fade in and out.")]
        [Min(0.5f)] public float toastSeconds = 3.5f;
        [Min(0f)] public float toastFadeInSeconds = 0.15f;
        [Min(0.01f)] public float toastFadeOutSeconds = 0.6f;
        [Tooltip("Most toasts on screen at once; a new one pushes out the oldest.")]
        [Min(1)] public int maxToasts = 3;
        [Tooltip("How quickly toasts slide into their new slot when the stack moves (higher = snappier).")]
        [Min(0.1f)] public float toastSlideSharpness = 12f;

        [Header("Screen fade")]
        [Tooltip("Seconds for the black overlay to fade in when the session becomes busy (and out again). " +
                 "Gameplay code that wants to change things while the screen is black (teleport, time jump) " +
                 "should wait at least this long (unscaled time) after GameSession.SetBusy(true).")]
        [Min(0.01f)] public float fadeSeconds = 0.35f;
    }
}
