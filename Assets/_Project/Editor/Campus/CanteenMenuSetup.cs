using CampusRx.Interactions;
using UnityEditor;
using UnityEngine;

namespace CampusRx.Editor.Campus
{
    /// <summary>Canteen menus: default dishes (written only when the asset is empty), the menu view, counter wiring.</summary>
    internal static class CanteenMenuSetup
    {
        const string MenuPath = GreyboxKit.Root + "/Data/Interactions/CanteenMenu.asset";

        public static void Build(CampusGameplayBuilder.Result systems, UnityEngine.InputSystem.InputActionAsset inputActions)
        {
            var menu = GreyboxKit.LoadOrCreate<CanteenMenu>(MenuPath);
            if (menu.dishes == null || menu.dishes.Length == 0)
            {
                FillDefaults(menu);
                EditorUtility.SetDirty(menu);
                AssetDatabase.SaveAssets();
            }
            var view = systems.systems.AddComponent<CampusRx.UI.CanteenMenuView>();
            view.Configure(systems.session, menu,
                GreyboxKit.LoadOrCreate<CampusRx.UI.HudStyle>(GreyboxKit.Root + "/Data/UI/HudStyle.asset"), inputActions);
            EditorUtility.SetDirty(view);
            var save = systems.systems.GetComponent<CampusRx.Core.SaveService>();
            foreach (var counter in Object.FindObjectsByType<CanteenCounter>(FindObjectsInactive.Include))
            {
                var so = new SerializedObject(counter);
                so.FindProperty("menu").objectReferenceValue = menu;
                so.FindProperty("menuView").objectReferenceValue = view;
                so.FindProperty("save").objectReferenceValue = save;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        [MenuItem("Campus Rx/Interactions/Reset Canteen Menu To Defaults")]
        static void ResetMenu()
        {
            var menu = GreyboxKit.LoadOrCreate<CanteenMenu>(MenuPath);
            FillDefaults(menu);
            EditorUtility.SetDirty(menu);
            AssetDatabase.SaveAssets();
        }

        static readonly string[] Breakfast = { "meal.breakfast" };
        static readonly string[] Main = { "meal.lunch", "meal.dinner" };
        static readonly string[] C1 = { "canteen_1" };
        static readonly string[] C2 = { "canteen_2" };

        static Dish D(string id, int price, float energy, float mood, string[] meals, string[] canteens, bool hidden = false) => new Dish
        {
            nameKey = "dish." + id, noteKey = "dish." + id + ".note", price = price, energy = energy, mood = mood,
            meals = meals, canteens = canteens ?? System.Array.Empty<string>(), hidden = hidden,
        };

        static void FillDefaults(CanteenMenu m)
        {
            m.dishes = new[]
            {
                // 早饭 (both canteens)
                D("soymilk_youtiao", 4, 22f, 2f, Breakfast, null),
                D("xiaolongbao", 6, 26f, 4f, Breakfast, null),
                D("egg_pancake", 5, 25f, 3f, Breakfast, null),
                D("congee", 3, 18f, 1f, Breakfast, null),
                // 一食堂: 家常
                D("tomato_egg_rice", 10, 38f, 3f, Main, C1),
                D("braised_pork", 15, 45f, 6f, Main, C1),
                D("spicy_pot", 18, 42f, 8f, Main, C1),
                D("plain_noodles", 8, 32f, 1f, Main, C1),
                D("malatang", 14, 40f, 6f, Main, C1),
                // 二食堂: 南京风味
                D("duck_blood_soup", 12, 38f, 7f, Main, C2),
                D("salted_duck_rice", 16, 45f, 8f, Main, C2),
                D("pidu_noodles", 13, 40f, 6f, Main, C2),
                D("beef_potstickers", 10, 34f, 5f, Main, C2),
                D("duck_oil_shaobing", 5, 18f, 4f, Main, C2),
                // 二食堂隐藏菜单
                D("auntie_special", 9, 50f, 12f, Main, C2, hidden: true),
            };
            m.hiddenUnlockMeals = 5;
            m.darkChance = 0.06f;
            m.darkDishKeys = new[] { "dish.dark.watermelon_pork", "dish.dark.mooncake_pepper", "dish.dark.strawberry_egg", "dish.dark.sweet_tofu_pudding_chili", "dish.dark.banana_rice" };
            m.darkMood = -6f;
            m.darkEnergyFactor = 0.6f;
        }
    }
}
