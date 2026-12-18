using UnityEngine;

namespace CampusRx.Characters
{
    /// <summary>Layout and colours of the wardrobe panel.</summary>
    [CreateAssetMenu(fileName = "WardrobeConfig", menuName = "Campus Rx/Wardrobe Config")]
    public sealed class WardrobeConfig : ScriptableObject
    {
        public Vector2 panelSize = new Vector2(660f, 820f);
        [Tooltip("Offset from the screen's left-centre.")]
        public Vector2 panelOffset = new Vector2(60f, 0f);
        public Color panelColor = new Color(1f, 0.965f, 0.918f, 0.94f);
        public Color textColor = new Color(0.227f, 0.188f, 0.188f, 1f);
        public Color selectedColor = new Color(0.69f, 0.29f, 0.17f, 1f);
        public Color mutedColor = new Color(0.42f, 0.37f, 0.34f, 1f);
        [Min(8)] public int titleFontSize = 40;
        [Min(8)] public int rowFontSize = 28;
        [Min(8)] public int hintFontSize = 22;
        [Min(10f)] public float rowHeight = 50f;
        [Tooltip("Turn the player to face the camera while the wardrobe is open.")]
        public bool facePlayerToCamera = true;
    }
}
