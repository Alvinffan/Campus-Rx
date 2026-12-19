using CampusRx.MiniGames.Shelving;
using UnityEditor;
using UnityEngine;

namespace CampusRx.Editor.MiniGames
{
    /// <summary>
    /// Menu: Campus Rx > Mini Games > Build Shelving Scene. Generates Scenes/MiniGames/Shelving.unity with the
    /// <see cref="ShelvingController"/> (整理书籍, the library job), Data/MiniGames/Shelving/ShelvingConfig.asset
    /// (sections and books seeded only when empty) and the definition. Text: Localization/shelving.csv.
    /// </summary>
    public static class ShelvingSceneBuilder
    {
        public const string GameId = "shelving";
        public const string ScenePath = GreyboxKit.Root + "/Scenes/MiniGames/Shelving.unity";
        public const string DataDir = GreyboxKit.Root + "/Data/MiniGames/Shelving";
        public const string DefinitionPath = DataDir + "/Shelving.asset";
        public const string ConfigPath = DataDir + "/ShelvingConfig.asset";

        [MenuItem("Campus Rx/Mini Games/Build Shelving Scene")]
        public static void Build()
        {
            var config = GreyboxKit.LoadOrCreate<ShelvingConfig>(ConfigPath);
            if (config.sections == null || config.sections.Length == 0 || config.books == null || config.books.Length == 0)
            {
                Seed(config);
                EditorUtility.SetDirty(config);
                AssetDatabase.SaveAssets();
            }
            MiniGameSceneKit.Build<ShelvingController>(ScenePath, "Shelving", DefinitionPath, GameId, "minigame.shelving.name",
                c => GreyboxKit.SetRef(c, "config", GreyboxKit.LoadOrCreate<ShelvingConfig>(ConfigPath))); // reload: NewScene unloads assets
            Debug.Log("[Campus Rx] Shelving scene built.");
        }

        [MenuItem("Campus Rx/Mini Games/Reset Shelving Books To Defaults")]
        public static void ResetBooks()
        {
            var config = GreyboxKit.LoadOrCreate<ShelvingConfig>(ConfigPath);
            Seed(config);
            EditorUtility.SetDirty(config);
            AssetDatabase.SaveAssets();
        }

        static Color Hex(string h) => ColorUtility.TryParseHtmlString(h, out var c) ? c : Color.grey;

        static void Seed(ShelvingConfig config)
        {
            config.sections = new[]
            {
                new ShelfSection { letter = "R", nameKey = "shelving.section.r", color = Hex("#B04A3F") },
                new ShelfSection { letter = "Q", nameKey = "shelving.section.q", color = Hex("#3F7D4E") },
                new ShelfSection { letter = "O", nameKey = "shelving.section.o", color = Hex("#3B6A8F") },
                new ShelfSection { letter = "H", nameKey = "shelving.section.h", color = Hex("#B08A3A") },
                new ShelfSection { letter = "I", nameKey = "shelving.section.i", color = Hex("#7A5296") },
                new ShelfSection { letter = "K", nameKey = "shelving.section.k", color = Hex("#7A6250") },
            };
            config.books = new[]
            {
                B("shelving.book.pharmacology", "R"), B("shelving.book.pharmaceutics", "R"), B("shelving.book.tcm", "R"),
                B("shelving.book.anatomy", "R"), B("shelving.book.natural_products", "R"), B("shelving.book.bencao", "R"),
                B("shelving.book.biochem", "Q"), B("shelving.book.cell", "Q"), B("shelving.book.micro", "Q"), B("shelving.book.botany", "Q"),
                B("shelving.book.organic", "O"), B("shelving.book.analytical", "O"), B("shelving.book.calculus", "O"), B("shelving.book.physchem", "O"),
                B("shelving.book.english", "H"), B("shelving.book.grammar", "H"), B("shelving.book.classical_chinese", "H"),
                B("shelving.book.honglou", "I"), B("shelving.book.tang_poems", "I"), B("shelving.book.fortress", "I"), B("shelving.book.ordinary_world", "I"),
                B("shelving.book.shiji", "K"), B("shelving.book.world_geo", "K"), B("shelving.book.china_history", "K"),
            };
        }

        static ShelvingBook B(string key, string letter) => new ShelvingBook { titleKey = key, letter = letter };
    }
}
