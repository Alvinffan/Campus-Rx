using System;
using UnityEngine;

namespace CampusRx.Characters
{
    /// <summary>One wearable item (wardrobe entry). Display name: localization key outfit.&lt;id&gt;.</summary>
    [Serializable]
    public sealed class OutfitItem
    {
        public string id;
        public OutfitSlot slot;
        public OutfitStyle style;
        public Color color = Color.white;
        [Tooltip("Second colour (collar, stripe, liquid, book lines...).")]
        public Color accent = Color.grey;
        [Tooltip("In the player's wardrobe from the start (otherwise unlocked later). Story-character items default to locked.")]
        public bool starter = true;
        [Tooltip("Picked for random student NPCs.")]
        public bool npc = true;

        public OutfitItem(string id, OutfitSlot slot, OutfitStyle style, string color, string accent = "#FFFFFF", bool? starter = null, bool npc = true)
        {
            this.id = id; this.slot = slot; this.style = style;
            this.color = Hex(color); this.accent = Hex(accent); this.starter = starter ?? npc; this.npc = npc;
        }

        public static Color Hex(string hex) => ColorUtility.TryParseHtmlString(hex, out var c) ? c : Color.magenta;
    }
}
