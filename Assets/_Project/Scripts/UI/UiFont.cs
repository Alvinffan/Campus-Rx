using UnityEngine;

namespace CampusRx.UI
{
    /// <summary>
    /// The one place that decides which font the UI uses. Today: a dynamic OS font (legacy uGUI Text),
    /// because no CJK TextMeshPro font asset exists yet. Swap this when moving to TMP.
    /// </summary>
    public static class UiFont
    {
        /// <summary>
        /// Creates a dynamic font from the OS fonts in <paramref name="osFontNames"/> (Unity uses the first installed one
        /// and falls back through the list per glyph). Falls back to Unity's built-in LegacyRuntime font (no CJK).
        /// </summary>
        /// <param name="owned">True if the caller created the font and must Destroy it when done.</param>
        public static Font Create(string[] osFontNames, int size, out bool owned)
        {
            Font font = null;
            if (osFontNames != null && osFontNames.Length > 0)
                font = Font.CreateDynamicFontFromOSFont(osFontNames, Mathf.Max(1, size));
            owned = font != null;
            if (font == null)
            {
                Debug.LogWarning("[Campus Rx] UiFont: no OS font list, using LegacyRuntime.ttf (Chinese will not render).");
                font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            }
            return font;
        }
    }
}
