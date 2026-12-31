using System;
using CampusRx.Core;
using UnityEngine;

namespace CampusRx.Shop
{
    public enum ShopItemKind
    {
        /// <summary>Eaten / drunk on the spot: energy and mood.</summary>
        Snack,
        /// <summary>Unlocks an outfit item in the wardrobe.</summary>
        Outfit,
        /// <summary>The bicycle (B to ride).</summary>
        Bike,
        /// <summary>Gear kept once bought (the umbrella opens by itself in the rain).</summary>
        Gear,
        /// <summary>Kept in a stack and used up one at a time (swan feed).</summary>
        Consumable,
    }

    [Serializable]
    public sealed class ShopItem
    {
        public string id;
        public string nameKey;
        [Tooltip("Small grey line under the name (optional).")]
        public string noteKey;
        public ShopItemKind kind;
        [Min(0)] public int price;
        public float energy;
        public float mood;
        [Tooltip("Outfit item id for Outfit goods; several ids separated by commas = a whole set in one purchase.")]
        public string outfitId;
        [Tooltip("Quest that must be completed before this is on sale; empty = always on sale.")]
        public string unlockQuest;
    }

    /// <summary>校园超市: what is on sale, opening hours, the bike, and the shop window look.</summary>
    [CreateAssetMenu(menuName = "Campus Rx/Shop/Shop Config", fileName = "ShopConfig")]
    public sealed class ShopConfig : ScriptableObject
    {
        public ShopItem[] items = Array.Empty<ShopItem>();
        public ClockTime open = new ClockTime(7, 0);
        public ClockTime close = new ClockTime(23, 0);

        [Header("Bike")]
        [Tooltip("Walking speed multiplier while riding (sprint is ignored on the bike).")]
        [Min(1f)] public float bikeSpeedMultiplier = 2.2f;
        public string bikeToggleBinding = "<Keyboard>/b";
        public string bikeToggleBindingGamepad = "<Gamepad>/leftShoulder";
        [Tooltip("Rig lifted this much while riding (sitting on the saddle), metres.")]
        public float bikeSeatLift = 0.22f;
        [Tooltip("Pedalling: leg swing in degrees and cycles per metre.")]
        public float bikePedalAngle = 35f;
        public float bikePedalPerMetre = 0.9f;

        [Header("Window look")]
        public Vector2 panelSize = new Vector2(780f, 980f);
        [Min(8)] public int titleFontSize = 36;
        [Min(8)] public int rowFontSize = 26;
        [Min(8)] public int noteFontSize = 18;
        [Min(10f)] public float rowHeight = 58f;
        public Color panelColor = new Color(0.97f, 0.96f, 0.93f, 0.97f);
        public Color headerColor = new Color(0.16f, 0.42f, 0.62f, 1f);
        public Color textColor = new Color(0.15f, 0.14f, 0.12f, 1f);
        public Color mutedColor = new Color(0.50f, 0.48f, 0.44f, 1f);
        public Color priceColor = new Color(0.80f, 0.30f, 0.18f, 1f);
        public Color ownedColor = new Color(0.20f, 0.55f, 0.30f, 1f);
        public Color selectedColor = new Color(1f, 0.85f, 0.45f, 0.55f);

        public bool IsOpenAt(int minuteOfDay) => minuteOfDay >= open.Minutes && minuteOfDay < close.Minutes;
    }
}
