using UnityEngine;

namespace CampusRx.UI
{
    /// <summary>Look of the new-game 选择角色 screen (CharacterSelectView).</summary>
    [CreateAssetMenu(menuName = "Campus Rx/UI/Character Select Config", fileName = "CharacterSelectConfig")]
    public sealed class CharacterSelectConfig : ScriptableObject
    {
        [Tooltip("Size of each of the two cards (reference pixels, 1920x1080).")]
        public Vector2 cardSize = new Vector2(520f, 250f);
        [Min(0f)] public float cardGap = 60f;
        [Tooltip("Distance of the cards' bottom edge from the screen bottom.")]
        [Min(0f)] public float bottomMargin = 90f;
        [Min(8)] public int titleFontSize = 46;
        [Min(8)] public int cardTitleFontSize = 44;
        [Min(8)] public int cardTextFontSize = 24;
        [Min(8)] public int hintFontSize = 24;
        public Color dimColor = new Color(0.05f, 0.07f, 0.1f, 0.35f);
        public Color cardColor = new Color(1f, 0.98f, 0.95f, 0.92f);
        public Color selectedColor = new Color(0.53f, 0.83f, 0.77f, 0.97f);
        public Color textColor = new Color(0.2f, 0.22f, 0.26f, 1f);
        public Color mutedColor = new Color(0.4f, 0.42f, 0.46f, 1f);
        [Tooltip("Player looks previewed on the screen (OutfitCatalog presets).")]
        public string boyPreset = "player_m";
        public string girlPreset = "player_f";
    }
}
