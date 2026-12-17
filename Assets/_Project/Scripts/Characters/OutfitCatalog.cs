using System;
using System.Collections.Generic;
using UnityEngine;

namespace CampusRx.Characters
{
    /// <summary>A named look for a story character (player default, roommates, teachers...).</summary>
    [Serializable]
    public sealed class CharacterPreset
    {
        public string id;
        public CharacterAppearance look;
        public CharacterPreset(string id, CharacterAppearance look) { this.id = id; this.look = look; }
    }

    /// <summary>
    /// All wearable items, skin tones and story-character presets (colours from the 角色设定 sheet, plan B
    /// 软萌 Q 版: mint #86D4C5, coral #FF8A7A, macaron pastels, no outlines). Used by the wardrobe and to dress NPCs.
    /// </summary>
    [CreateAssetMenu(fileName = "OutfitCatalog", menuName = "Campus Rx/Outfit Catalog")]
    public sealed class OutfitCatalog : ScriptableObject
    {
        public const string StandardSkin = "#FFE0C7", ElderSkin = "#FBD8BE";

        public Color[] skinTones =
        {
            OutfitItem.Hex(StandardSkin), OutfitItem.Hex("#FBD8BE"), OutfitItem.Hex("#F7CFAE"), OutfitItem.Hex("#E9B994"),
        };

        [Tooltip("Student NPC tops are tinted from these macaron shades (style sheet plan B).")]
        public Color[] studentTopShades =
        {
            OutfitItem.Hex("#86D4C5"), OutfitItem.Hex("#B5E8DC"), OutfitItem.Hex("#A9C8E8"), OutfitItem.Hex("#FFD98E"),
            OutfitItem.Hex("#FFFFFF"), OutfitItem.Hex("#C7C3F5"), OutfitItem.Hex("#FFC2C2"),
        };

        public OutfitItem[] items =
        {
            // Hair
            new OutfitItem("hair_short_black", OutfitSlot.Hair, OutfitStyle.HairShort, "#2E2A2A"),
            new OutfitItem("hair_short_brown", OutfitSlot.Hair, OutfitStyle.HairShort, "#7A5236"),
            new OutfitItem("hair_long_brown", OutfitSlot.Hair, OutfitStyle.HairLong, "#B97A4E"),
            new OutfitItem("hair_long_black", OutfitSlot.Hair, OutfitStyle.HairLong, "#4A3B35"),
            new OutfitItem("hair_straight_black", OutfitSlot.Hair, OutfitStyle.HairStraightLong, "#2E2A2A"),
            new OutfitItem("hair_bob_brown", OutfitSlot.Hair, OutfitStyle.HairBob, "#8A5A3B"),
            new OutfitItem("hair_messy_brown", OutfitSlot.Hair, OutfitStyle.HairMessy, "#5B4636"),
            new OutfitItem("hair_buzz_black", OutfitSlot.Hair, OutfitStyle.HairBuzz, "#2E2A2A"),
            new OutfitItem("hair_bun_grey", OutfitSlot.Hair, OutfitStyle.HairBun, "#BDBDBD", npc: false),
            new OutfitItem("hair_curly_dark", OutfitSlot.Hair, OutfitStyle.HairCurly, "#6E5548", npc: false),
            new OutfitItem("hair_short_dyed", OutfitSlot.Hair, OutfitStyle.HairShort, "#D9A066", starter: false),

            // Tops (accent = collar / stripe / inner shirt)
            new OutfitItem("top_hoodie_teal", OutfitSlot.Top, OutfitStyle.TopHoodie, "#86D4C5"),
            new OutfitItem("top_hoodie_grey", OutfitSlot.Top, OutfitStyle.TopHoodie, "#C9CED6"),
            new OutfitItem("top_tee_white", OutfitSlot.Top, OutfitStyle.TopTee, "#FFFFFF"),
            new OutfitItem("top_tee_teal", OutfitSlot.Top, OutfitStyle.TopTee, "#B5E8DC"),
            new OutfitItem("top_bigtee_grey", OutfitSlot.Top, OutfitStyle.TopBigTee, "#D5D5D5"),
            new OutfitItem("top_shirt_blue", OutfitSlot.Top, OutfitStyle.TopShirtCollar, "#A9C8E8", "#FFFFFF"),
            new OutfitItem("top_sweater_yellow", OutfitSlot.Top, OutfitStyle.TopSweater, "#FFD98E"),
            new OutfitItem("top_sweater_orange", OutfitSlot.Top, OutfitStyle.TopSweater, "#FFD27F"),
            new OutfitItem("top_dress_navy", OutfitSlot.Top, OutfitStyle.TopDress, "#7B8CE0", "#FFFFFF"),
            new OutfitItem("top_labcoat", OutfitSlot.Top, OutfitStyle.TopLabCoat, "#FFFFFF", "#8EC5F0"),
            new OutfitItem("top_cardigan_wine", OutfitSlot.Top, OutfitStyle.TopCardigan, "#C97B8E", "#FFF3EC", npc: false),
            new OutfitItem("top_apron_pink", OutfitSlot.Top, OutfitStyle.TopApron, "#C7C3F5", "#FFA3B5", npc: false),
            new OutfitItem("top_jacket_courier", OutfitSlot.Top, OutfitStyle.TopJacket, "#7DCB95", "#FFE27A", npc: false),

            // Bottoms
            new OutfitItem("bottom_trousers_navy", OutfitSlot.Bottom, OutfitStyle.BottomTrousers, "#5B7DB1"),
            new OutfitItem("bottom_trousers_slate", OutfitSlot.Bottom, OutfitStyle.BottomTrousers, "#6E7391"),
            new OutfitItem("bottom_trousers_grey", OutfitSlot.Bottom, OutfitStyle.BottomTrousers, "#7E9AAE"),
            new OutfitItem("bottom_trousers_purple", OutfitSlot.Bottom, OutfitStyle.BottomTrousers, "#9A86B4"),
            new OutfitItem("bottom_trousers_light", OutfitSlot.Bottom, OutfitStyle.BottomTrousers, "#8FA9C9"),
            new OutfitItem("bottom_trousers_dark", OutfitSlot.Bottom, OutfitStyle.BottomTrousers, "#4F5D75"),
            new OutfitItem("bottom_shorts_blue", OutfitSlot.Bottom, OutfitStyle.BottomShorts, "#7EA6D8"),
            new OutfitItem("bottom_skirt_navy", OutfitSlot.Bottom, OutfitStyle.BottomSkirt, "#7B8CE0"),
            new OutfitItem("bottom_longskirt_slate", OutfitSlot.Bottom, OutfitStyle.BottomLongSkirt, "#7E7AA8", npc: false),

            // Shoes
            new OutfitItem("shoes_white", OutfitSlot.Shoes, OutfitStyle.ShoesSneakers, "#FFFFFF"),
            new OutfitItem("shoes_brown", OutfitSlot.Shoes, OutfitStyle.ShoesSneakers, "#8A6A55"),
            new OutfitItem("shoes_dark", OutfitSlot.Shoes, OutfitStyle.ShoesSneakers, "#4F5D75"),
            new OutfitItem("shoes_slippers_cyan", OutfitSlot.Shoes, OutfitStyle.ShoesSlippers, "#7FD8F0"),
            new OutfitItem("shoes_flats_navy", OutfitSlot.Shoes, OutfitStyle.ShoesFlats, "#5866B8", npc: false),

            // Hats / head
            new OutfitItem("hat_cap_red", OutfitSlot.Hat, OutfitStyle.HatCap, "#FF6B6B", "#FF8F8F"),
            new OutfitItem("hat_helmet_courier", OutfitSlot.Hat, OutfitStyle.HatHelmet, "#7DCB95", "#FFE27A", npc: false),
            new OutfitItem("hat_goggles", OutfitSlot.Hat, OutfitStyle.HatGoggles, "#BEE3FF", "#E8F5FF", npc: false),
            new OutfitItem("hat_bow_coral", OutfitSlot.Hat, OutfitStyle.HatHairClip, "#FF8A7A", "#FF6F61"),
            new OutfitItem("hat_headphones", OutfitSlot.Hat, OutfitStyle.HatHeadphones, "#9A86B4"),

            // Glasses
            new OutfitItem("glasses_round", OutfitSlot.Glasses, OutfitStyle.GlassesRound, "#5A5A6E"),
            new OutfitItem("glasses_halfmoon", OutfitSlot.Glasses, OutfitStyle.GlassesHalfMoon, "#8E7C9E", npc: false),
            new OutfitItem("glasses_goggles_neck", OutfitSlot.Glasses, OutfitStyle.GlassesGogglesNeck, "#BEE3FF", npc: false),

            // Hand-held
            new OutfitItem("hand_book", OutfitSlot.Hand, OutfitStyle.HandBook, "#FF8A7A", "#FFFFFF"),
            new OutfitItem("hand_rice_bowl", OutfitSlot.Hand, OutfitStyle.HandRiceBowl, "#FFFFFF", "#B5835A", npc: false),
            new OutfitItem("hand_pointer", OutfitSlot.Hand, OutfitStyle.HandPointer, "#B5835A", npc: false),
            new OutfitItem("hand_clipboard", OutfitSlot.Hand, OutfitStyle.HandClipboard, "#E2B97E", "#FFFFFF", npc: false),
            new OutfitItem("hand_keys", OutfitSlot.Hand, OutfitStyle.HandKeys, "#E8C15A", npc: false),
            new OutfitItem("hand_sheet_music", OutfitSlot.Hand, OutfitStyle.HandSheetMusic, "#FFFFFF", "#7B8CE0", npc: false),
            new OutfitItem("hand_flask", OutfitSlot.Hand, OutfitStyle.HandFlask, "#FFFFFF", "#9BE3D0", npc: false),
            new OutfitItem("hand_milk_tea", OutfitSlot.Hand, OutfitStyle.HandMilkTea, "#F3D9B8", "#FF8A7A"),

            // Back
            new OutfitItem("backpack_orange", OutfitSlot.Back, OutfitStyle.BackBackpack, "#FF8A7A"),
            new OutfitItem("backpack_navy", OutfitSlot.Back, OutfitStyle.BackBackpack, "#8FA9C9"),
            new OutfitItem("back_delivery_box", OutfitSlot.Back, OutfitStyle.BackDeliveryBox, "#7DCB95", "#FFFFFF", npc: false),
        };

        public CharacterPreset[] presets =
        {
            P("player_m", FaceStyle.Smile, StandardSkin, 1f, "hair_short_brown", "top_hoodie_teal", "bottom_trousers_navy", "shoes_white", back: "backpack_orange"),
            P("player_f", FaceStyle.Cheerful, StandardSkin, 1f, "hair_long_brown", "top_hoodie_teal", "bottom_trousers_navy", "shoes_white", hat: "hat_bow_coral", back: "backpack_orange"),
            P("roommate_grinder", FaceStyle.Studious, StandardSkin, 1f, "hair_buzz_black", "top_shirt_blue", "bottom_trousers_slate", "shoes_brown", glasses: "glasses_round", hand: "hand_book"),
            P("roommate_foodie", FaceStyle.Happy, StandardSkin, 1.28f, "hair_short_black", "top_sweater_orange", "bottom_trousers_grey", "shoes_white", hat: "hat_cap_red", hand: "hand_rice_bowl"),
            P("roommate_slacker", FaceStyle.Sleepy, StandardSkin, 1.1f, "hair_messy_brown", "top_bigtee_grey", "bottom_shorts_blue", "shoes_slippers_cyan"),
            P("teacher_pharma", FaceStyle.Strict, ElderSkin, 1f, "hair_bun_grey", "top_cardigan_wine", "bottom_longskirt_slate", "shoes_dark", glasses: "glasses_halfmoon", hand: "hand_pointer"),
            P("teacher_lab", FaceStyle.Neutral, StandardSkin, 1f, "hair_short_black", "top_labcoat", "bottom_trousers_dark", "shoes_dark", hat: "hat_goggles", hand: "hand_clipboard"),
            P("dorm_auntie", FaceStyle.Stern, ElderSkin, 1.12f, "hair_curly_dark", "top_apron_pink", "bottom_trousers_slate", "shoes_dark", hand: "hand_keys"),
            P("courier", FaceStyle.Cheerful, "#F7CFAE", 1f, "hair_short_black", "top_jacket_courier", "bottom_trousers_dark", "shoes_dark", hat: "hat_helmet_courier", back: "back_delivery_box"),
            P("senpai_piano", FaceStyle.Calm, StandardSkin, 0.95f, "hair_straight_black", "top_dress_navy", "bottom_skirt_navy", "shoes_flats_navy", hand: "hand_sheet_music"),
            P("student_sample", FaceStyle.Smile, StandardSkin, 1f, "hair_long_black", "top_tee_teal", "bottom_trousers_light", "shoes_white", hat: "hat_headphones", hand: "hand_milk_tea"),
            P("lab_partner", FaceStyle.Cheerful, StandardSkin, 1f, "hair_bob_brown", "top_sweater_yellow", "bottom_trousers_purple", "shoes_white", glasses: "glasses_goggles_neck", hand: "hand_flask"),
        };

        static CharacterPreset P(string id, FaceStyle face, string skin, float build, string hair, string top, string bottom, string shoes,
            string hat = "", string glasses = "", string hand = "", string back = "") =>
            new CharacterPreset(id, new CharacterAppearance
            {
                face = face, skin = OutfitItem.Hex(skin), build = build, hair = hair, top = top, bottom = bottom, shoes = shoes,
                hat = hat, glasses = glasses, hand = hand, back = back,
            });

        Dictionary<string, OutfitItem> byId;

        public OutfitItem Find(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (byId == null || byId.Count != items.Length)
            {
                byId = new Dictionary<string, OutfitItem>();
                foreach (var item in items)
                    if (item != null && !string.IsNullOrEmpty(item.id)) byId[item.id] = item;
            }
            return byId.TryGetValue(id, out var found) ? found : null;
        }

        public CharacterAppearance Preset(string id)
        {
            foreach (var p in presets)
                if (p != null && p.id == id) return p.look.Clone();
            return null;
        }

        public List<OutfitItem> InSlot(OutfitSlot slot, bool startersOnly = false, bool npcOnly = false)
        {
            var list = new List<OutfitItem>();
            foreach (var item in items)
                if (item != null && item.slot == slot && (!startersOnly || item.starter) && (!npcOnly || item.npc)) list.Add(item);
            return list;
        }

        /// <summary>A random student outfit (for NPCs): same body, varied hair, campus-teal top shades, accessories.</summary>
        public CharacterAppearance Random(System.Random rng)
        {
            T Pick<T>(IList<T> list) => list[rng.Next(list.Count)];
            string Maybe(OutfitSlot slot, double chance)
            {
                var list = InSlot(slot, true, true);
                return list.Count > 0 && rng.NextDouble() < chance ? Pick(list).id : "";
            }
            var topTint = studentTopShades.Length > 0 && rng.NextDouble() < 0.7 ? Pick(studentTopShades) : Color.clear;
            return new CharacterAppearance
            {
                skin = skinTones.Length > 0 ? Pick(skinTones) : OutfitItem.Hex(StandardSkin),
                face = Pick(new[] { FaceStyle.Smile, FaceStyle.Happy, FaceStyle.Cheerful, FaceStyle.Calm, FaceStyle.Sleepy, FaceStyle.Studious }),
                build = 0.92f + (float)rng.NextDouble() * 0.18f,
                hair = Pick(InSlot(OutfitSlot.Hair, true, true)).id,
                top = Pick(InSlot(OutfitSlot.Top, true, true)).id,
                bottom = Pick(InSlot(OutfitSlot.Bottom, true, true)).id,
                shoes = Pick(InSlot(OutfitSlot.Shoes, true, true)).id,
                hat = Maybe(OutfitSlot.Hat, 0.15),
                glasses = Maybe(OutfitSlot.Glasses, 0.25),
                hand = Maybe(OutfitSlot.Hand, 0.25),
                back = Maybe(OutfitSlot.Back, 0.55),
                topTint = topTint,
            };
        }
    }
}
