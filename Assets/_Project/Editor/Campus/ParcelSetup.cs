using System.Collections.Generic;
using CampusRx.Errands;
using UnityEditor;
using UnityEngine;

namespace CampusRx.Editor.Campus
{
    /// <summary>校园驿站: parcel contents (new ids from code are appended), the service and the pickup shelf by the shop.</summary>
    internal static class ParcelSetup
    {
        const string ConfigPath = GreyboxKit.Root + "/Data/Errands/ParcelConfig.asset";

        public static void Build(ShopBuilder.Placed shop, CampusGameplayBuilder.Result systems)
        {
            if (shop == null || shop.parcelShelf == null) return;
            var config = GreyboxKit.LoadOrCreate<ParcelConfig>(ConfigPath);
            var defaults = new[]
            {
                C("home_snacks", "parcel.opened.home_snacks", 3f, energy: 15f, mood: 5f),
                C("letter", "parcel.opened.letter", 2f, mood: 10f),
                C("revision_book", "parcel.opened.revision_book", 2f, mood: 1f, hints: 1),
                C("desk_lamp", "parcel.opened.desk_lamp", 1.5f, mood: 4f),
                C("tea", "parcel.opened.tea", 1.5f, energy: 10f, mood: 3f),
                C("red_packet", "parcel.opened.red_packet", 1f, mood: 4f, money: 50),
            };
            var list = new List<ParcelContent>(config.contents ?? new ParcelContent[0]);
            foreach (var d in defaults)
                if (list.TrueForAll(x => x == null || x.id != d.id)) list.Add(d);
            if (config.contents == null || list.Count != config.contents.Length)
            {
                config.contents = list.ToArray();
                EditorUtility.SetDirty(config);
                AssetDatabase.SaveAssets();
            }
            var service = systems.systems.AddComponent<ParcelService>();
            service.Configure(systems.session, config, systems.systems.GetComponent<CampusRx.Core.SaveService>(),
                systems.systems.GetComponent<CampusRx.Phone.PhoneService>(), systems.systems.GetComponent<CampusRx.Exams.WeeklyTest>());
            EditorUtility.SetDirty(service);
            shop.parcelShelf.Configure(service);
            EditorUtility.SetDirty(shop.parcelShelf);
            MapPlaces.Add(systems, "parcel", shop.parcelPoint);
        }

        static ParcelContent C(string id, string openedKey, float weight, float energy = 0f, float mood = 0f, int money = 0, int hints = 0) => new ParcelContent
        {
            id = id, openedKey = openedKey, weight = weight, energy = energy, mood = mood, money = money, testHints = hints,
        };
    }
}
