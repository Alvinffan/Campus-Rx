using System.Linq;
using CampusRx.Editor.Automation;
using UnityEditor;
using UnityEngine;

namespace CampusRx.Editor.Campus
{
    /// <summary>Canteen (食堂, Reference/2食堂*, 食堂内部.jpeg). Exterior: CanteenExterior; dining hall: CanteenInterior.</summary>
    internal static class CanteenBuilding
    {
        /// <summary>Outside of the building (both canteens share it; only canteen_1 is enterable).</summary>
        public static bool BuildExterior(ExteriorContext ctx)
        {
            CanteenExterior.Build(ctx);
            return true;
        }

        /// <summary>EditorBridge: call CampusRx.Editor.Campus.CanteenBuilding.Preview → Temp/EditorBridge/preview/canteen_1_*.png</summary>
        public static void Preview()
        {
            var root = PreviewKit.Begin("canteen_1", interior: true);
            if (root == null) return;
            // Load every CSV (the saved LocalizationConfig only lists tables known at the last campus build).
            var config = ScriptableObject.CreateInstance<CampusRx.Core.LocalizationConfig>();
            config.tables = AssetDatabase.FindAssets("t:TextAsset", new[] { GreyboxKit.Root + "/Localization" })
                .Select(AssetDatabase.GUIDToAssetPath).Where(p => p.EndsWith(".csv"))
                .Select(AssetDatabase.LoadAssetAtPath<TextAsset>).ToArray();
            CampusRx.Core.Loc.Init(config);
            PreviewKit.InitSigns();
            PreviewKit.Orbit(root, "canteen_1");
            var layout = AssetDatabase.LoadAssetAtPath<CampusLayout>(OsmCampusBuilder.LayoutPath);
            var spec = layout.buildings.First(b => b.id == "canteen_1");
            float w = spec.size.x, d = spec.size.y;
            PreviewKit.Shoot(new Vector3(0f, 1.7f, d * 0.5f + 9f), new Vector3(0f, 5f, 0f), "canteen_1_entrance", 65f);
            PreviewKit.Shoot(new Vector3(0f, 2.2f, d * 0.5f - 1f), new Vector3(0f, 1.2f, -d * 0.5f), "canteen_1_hall", 70f);
            PreviewKit.Shoot(new Vector3(w * 0.5f - 2f, 2.6f, d * 0.5f - 2f), new Vector3(-w * 0.2f, 1f, -d * 0.3f), "canteen_1_hall_corner", 70f);
            PreviewKit.Shoot(new Vector3(1.5f, 1.8f, -d * 0.5f + 6f), new Vector3(0f, 1.5f, -d * 0.5f + 2f), "canteen_1_counter", 60f);
        }

        /// <summary>Inside of the building (props, interactions). Building-local: +Z = door wall, origin = ground-floor centre.</summary>
        public static void BuildInterior(InteriorContext ctx) => CanteenInterior.Build(ctx);
    }
}
