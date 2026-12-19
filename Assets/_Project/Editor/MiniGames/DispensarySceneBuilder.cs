using CampusRx.MiniGames.Dispensary;
using UnityEditor;
using UnityEngine;

namespace CampusRx.Editor.MiniGames
{
    /// <summary>
    /// Menu: Campus Rx > Mini Games > Build Dispensary Scene. Generates Scenes/MiniGames/Dispensary.unity with the
    /// <see cref="DispensaryController"/> (中药调剂实训 · 抓药, the 中药学基础 class), Data/MiniGames/Dispensary/
    /// DispensaryConfig.asset (herbs and formulas seeded only when empty) and the definition. Text: dispensary.csv.
    /// </summary>
    public static class DispensarySceneBuilder
    {
        public const string GameId = "dispensary";
        public const string ScenePath = GreyboxKit.Root + "/Scenes/MiniGames/Dispensary.unity";
        public const string DataDir = GreyboxKit.Root + "/Data/MiniGames/Dispensary";
        public const string DefinitionPath = DataDir + "/Dispensary.asset";
        public const string ConfigPath = DataDir + "/DispensaryConfig.asset";

        [MenuItem("Campus Rx/Mini Games/Build Dispensary Scene")]
        public static void Build()
        {
            var config = GreyboxKit.LoadOrCreate<DispensaryConfig>(ConfigPath);
            if (config.herbs == null || config.herbs.Length == 0 || config.formulas == null || config.formulas.Length == 0)
            {
                Seed(config);
                EditorUtility.SetDirty(config);
                AssetDatabase.SaveAssets();
            }
            MiniGameSceneKit.Build<DispensaryController>(ScenePath, "Dispensary", DefinitionPath, GameId, "minigame.dispensary.name",
                c => GreyboxKit.SetRef(c, "config", GreyboxKit.LoadOrCreate<DispensaryConfig>(ConfigPath))); // reload: NewScene unloads assets
            Debug.Log("[Campus Rx] Dispensary scene built.");
        }

        [MenuItem("Campus Rx/Mini Games/Reset Dispensary Formulas To Defaults")]
        public static void ResetFormulas()
        {
            var config = GreyboxKit.LoadOrCreate<DispensaryConfig>(ConfigPath);
            Seed(config);
            EditorUtility.SetDirty(config);
            AssetDatabase.SaveAssets();
        }

        static readonly string[] HerbIds =
        {
            "renshen", "dangshen", "huangqi", "baizhu", "fuling", "gancao", "danggui", "chuanxiong", "baishao", "shudi",
            "chenpi", "banxia", "jiegeng", "jinyinhua", "lianqiao", "bohe", "juhua", "fangfeng", "jingjie", "gouqi",
        };

        static void Seed(DispensaryConfig config)
        {
            config.herbs = new DispensaryHerb[HerbIds.Length];
            for (int i = 0; i < HerbIds.Length; i++)
                config.herbs[i] = new DispensaryHerb { id = HerbIds[i], nameKey = "dispensary.herb." + HerbIds[i] };
            // Classical formulas, textbook teaching doses (simulation only).
            config.formulas = new[]
            {
                F("sijunzi", ("dangshen", 9), ("baizhu", 9), ("fuling", 9), ("gancao", 6)),
                F("siwu", ("shudi", 12), ("danggui", 9), ("baishao", 9), ("chuanxiong", 6)),
                F("erchen", ("banxia", 15), ("chenpi", 15), ("fuling", 9), ("gancao", 5)),
                F("yupingfeng", ("huangqi", 18), ("baizhu", 12), ("fangfeng", 6)),
                F("sangju", ("juhua", 9), ("lianqiao", 6), ("bohe", 3), ("jiegeng", 6), ("gancao", 3)),
                F("yinqiao", ("jinyinhua", 15), ("lianqiao", 15), ("jiegeng", 6), ("bohe", 6), ("jingjie", 5)),
            };
        }

        static DispensaryFormula F(string id, params (string herb, int grams)[] items)
        {
            var f = new DispensaryFormula { id = id, nameKey = $"dispensary.formula.{id}", noteKey = $"dispensary.formula.{id}.note" };
            f.items = new DispensaryItem[items.Length];
            for (int i = 0; i < items.Length; i++) f.items[i] = new DispensaryItem { herbId = items[i].herb, grams = items[i].grams };
            return f;
        }
    }
}
