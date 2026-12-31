using System.Collections.Generic;
using CampusRx.Characters;
using CampusRx.Core;
using CampusRx.Quests;
using UnityEngine;

namespace CampusRx.Shop
{
    /// <summary>
    /// What the player owns from the 校园超市 (bike, outfits), saved as SaveData.flags "shop.&lt;id&gt;". Outfits bought
    /// here appear in the wardrobe (<see cref="OutfitUnlocks"/>). Some goods only go on sale after a quest.
    /// </summary>
    public sealed class ShopService : MonoBehaviour
    {
        public const string FlagPrefix = "shop.";

        [SerializeField] GameSession session;
        [SerializeField] ShopConfig config;
        [SerializeField] SaveService save;
        [SerializeField] QuestService quests;

        readonly HashSet<string> owned = new HashSet<string>();
        readonly Dictionary<string, int> stock = new Dictionary<string, int>();
        const string CountPrefix = FlagPrefix + "count.";

        public ShopConfig Config => config;
        public event System.Action Changed;

        void OnEnable()
        {
            if (save == null) return;
            save.Saving += OnSaving;
            save.Loaded += OnLoaded;
        }

        void OnDisable()
        {
            if (save == null) return;
            save.Saving -= OnSaving;
            save.Loaded -= OnLoaded;
        }

        public bool Owns(string id) => id != null && owned.Contains(id);

        /// <summary>How many of a consumable the player has.</summary>
        public int Count(string id) => id != null && stock.TryGetValue(id, out int n) ? n : 0;

        /// <summary>Use up one of a consumable; false if there is none.</summary>
        public bool Use(string id)
        {
            int n = Count(id);
            if (n <= 0) return false;
            stock[id] = n - 1;
            Changed?.Invoke();
            return true;
        }
        public bool OwnsBike => Owns(BikeId());

        string BikeId()
        {
            if (config == null) return null;
            foreach (var i in config.items) if (i != null && i.kind == ShopItemKind.Bike) return i.id;
            return null;
        }

        /// <summary>On sale now? <paramref name="lockQuestKey"/> names the quest to finish when it isn't.</summary>
        public bool IsOnSale(ShopItem item, out string lockQuestKey)
        {
            lockQuestKey = null;
            if (item == null || string.IsNullOrEmpty(item.unlockQuest) || quests == null) return item != null;
            var p = quests.Get(item.unlockQuest);
            if (p != null && p.status == QuestStatus.Completed) return true;
            var def = quests.Definition(item.unlockQuest);
            lockQuestKey = def != null ? def.titleKey : null;
            return false;
        }

        public enum BuyResult { Bought, AlreadyOwned, Locked, NoMoney, Closed }

        public BuyResult Buy(ShopItem item)
        {
            if (item == null || session == null) return BuyResult.Locked;
            if (session.Clock != null && config != null && !config.IsOpenAt(session.Clock.Now.MinuteOfDay)) return BuyResult.Closed;
            if (!IsOnSale(item, out _)) return BuyResult.Locked;
            if (item.kind != ShopItemKind.Snack && item.kind != ShopItemKind.Consumable && Owns(item.id)) return BuyResult.AlreadyOwned;
            if (session.Stats.money < item.price) return BuyResult.NoMoney;
            switch (item.kind)
            {
                case ShopItemKind.Snack:
                    session.ModifyStats(money: -item.price, energy: item.energy, mood: item.mood);
                    session.Toast("shop.ate", Loc.Get(item.nameKey), item.price);
                    break;
                case ShopItemKind.Outfit:
                    session.ModifyStats(money: -item.price);
                    Own(item);
                    session.Toast("shop.bought_outfit", Loc.Get(item.nameKey));
                    break;
                case ShopItemKind.Bike:
                    session.ModifyStats(money: -item.price);
                    Own(item);
                    session.Toast("shop.bought_bike");
                    break;
                case ShopItemKind.Gear:
                    session.ModifyStats(money: -item.price);
                    Own(item);
                    session.Toast("shop.bought_gear", Loc.Get(item.nameKey));
                    break;
                case ShopItemKind.Consumable:
                    session.ModifyStats(money: -item.price);
                    stock[item.id] = Count(item.id) + 1;
                    session.Toast("shop.bought_consumable", Loc.Get(item.nameKey), Count(item.id));
                    break;
            }
            QuestEvents.Raise("shop.buy");
            QuestEvents.Raise("shop.buy." + item.id); // e.g. quests that need one particular thing
            Changed?.Invoke();
            return BuyResult.Bought;
        }

        void Own(ShopItem item)
        {
            owned.Add(item.id);
            if (item.kind == ShopItemKind.Outfit && !string.IsNullOrEmpty(item.outfitId))
                foreach (var id in item.outfitId.Split(',')) OutfitUnlocks.Add(id.Trim()); // a whole set can be one purchase
        }

        void OnSaving(SaveData data)
        {
            data.flags.RemoveAll(f => f.StartsWith(FlagPrefix));
            foreach (var id in owned) data.flags.Add(FlagPrefix + id);
            foreach (var kv in stock) if (kv.Value > 0) data.flags.Add(CountPrefix + kv.Key + "=" + kv.Value);
        }

        void OnLoaded(SaveData data)
        {
            owned.Clear();
            stock.Clear();
            OutfitUnlocks.Clear();
            if (data.flags == null || config == null) { Changed?.Invoke(); return; }
            foreach (var f in data.flags)
            {
                if (!f.StartsWith(CountPrefix)) continue;
                int eq = f.IndexOf('=');
                if (eq > CountPrefix.Length && int.TryParse(f.Substring(eq + 1), out int n))
                    stock[f.Substring(CountPrefix.Length, eq - CountPrefix.Length)] = n;
            }
            foreach (var item in config.items)
                if (item != null && data.flags.Contains(FlagPrefix + item.id)) Own(item);
            Changed?.Invoke();
        }

#if UNITY_EDITOR
        public void Configure(GameSession owner, ShopConfig settings, SaveService saveService, QuestService questService)
        {
            session = owner; config = settings; save = saveService; quests = questService;
        }

        /// <summary>Playtest hook: forget everything bought.</summary>
        public void DebugReset() { owned.Clear(); stock.Clear(); OutfitUnlocks.Clear(); Changed?.Invoke(); }
#endif
    }
}
