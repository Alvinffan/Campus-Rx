using UnityEngine;

namespace CampusRx.Phone
{
    /// <summary>Phone look, map and message settings.</summary>
    [CreateAssetMenu(fileName = "PhoneConfig", menuName = "Campus Rx/Phone Config")]
    public sealed class PhoneConfig : ScriptableObject
    {
        [Header("Layout (reference pixels, bottom-right corner)")]
        public Vector2 size = new Vector2(520f, 900f);
        public Vector2 margin = new Vector2(48f, 40f);
        [Min(1f)] public float slideSeconds = 0.18f;
        [Min(8)] public int titleFontSize = 30;
        [Min(8)] public int bodyFontSize = 24;
        [Min(8)] public int smallFontSize = 20;

        [Header("Colours")]
        public Color frameColor = new Color(0.08f, 0.08f, 0.1f, 1f);
        public Color screenColor = new Color(0.96f, 0.96f, 0.97f, 1f);
        public Color headerColor = new Color(0.18f, 0.55f, 0.42f, 1f);
        public Color textColor = new Color(0.12f, 0.12f, 0.14f, 1f);
        public Color mutedColor = new Color(0.45f, 0.45f, 0.5f, 1f);
        public Color accentColor = new Color(0.18f, 0.55f, 0.42f, 1f);
        public Color warnColor = new Color(0.85f, 0.3f, 0.25f, 1f);
        public Color tabBackColor = new Color(0.9f, 0.9f, 0.92f, 1f);
        public Color hintColor = new Color(1f, 1f, 1f, 0.85f);

        [Header("Messages")]
        [Min(1)] public int messagesShown = 7;
        [Min(1)] public int keepPerThread = 40;

        [Header("Map (rendered by the campus builder)")]
        public Texture2D mapTexture;
        [Tooltip("World XZ of the map image's bottom-left and top-right corners.")]
        public Vector2 mapWorldMin = new Vector2(-300f, -300f);
        public Vector2 mapWorldMax = new Vector2(300f, 300f);
        [Min(4f)] public float playerMarkerSize = 18f;
    }
}
