using System;
using UnityEngine;

namespace CampusRx.Characters
{
    /// <summary>
    /// What a character wears: skin tone, face, build and one item id per slot (ids from <see cref="OutfitCatalog"/>;
    /// empty = nothing in that slot). Saved as-is for the wardrobe.
    /// </summary>
    [Serializable]
    public sealed class CharacterAppearance
    {
        public Color skin = new Color(1f, 0.878f, 0.78f);
        public FaceStyle face = FaceStyle.Smile;
        [Tooltip("Torso width multiplier (1 = standard, 1.25 = round).")]
        [Range(0.85f, 1.4f)] public float build = 1f;
        public string hair = "hair_short_brown";
        public string top = "top_hoodie_teal";
        [Tooltip("Overrides the top colour when alpha > 0 (random student shades).")]
        public Color topTint = Color.clear;
        public string bottom = "bottom_trousers_navy";
        public string shoes = "shoes_white";
        public string hat = "";
        public string glasses = "";
        public string hand = "";
        public string back = "backpack_orange";

        public string Get(OutfitSlot slot) => slot switch
        {
            OutfitSlot.Hair => hair, OutfitSlot.Top => top, OutfitSlot.Bottom => bottom, OutfitSlot.Shoes => shoes,
            OutfitSlot.Hat => hat, OutfitSlot.Glasses => glasses, OutfitSlot.Hand => hand, _ => back,
        };

        public void Set(OutfitSlot slot, string id)
        {
            switch (slot)
            {
                case OutfitSlot.Hair: hair = id; break;
                case OutfitSlot.Top: top = id; break;
                case OutfitSlot.Bottom: bottom = id; break;
                case OutfitSlot.Shoes: shoes = id; break;
                case OutfitSlot.Hat: hat = id; break;
                case OutfitSlot.Glasses: glasses = id; break;
                case OutfitSlot.Hand: hand = id; break;
                default: back = id; break;
            }
        }

        public CharacterAppearance Clone() => (CharacterAppearance)MemberwiseClone();
    }
}
