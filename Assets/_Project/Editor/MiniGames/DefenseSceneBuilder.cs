using CampusRx.MiniGames.Defense;
using UnityEditor;

namespace CampusRx.Editor.MiniGames
{
    /// <summary>
    /// Menu: Campus Rx > Mini Games > Build Defense Scene. Generates Scenes/MiniGames/Defense.unity with the
    /// <see cref="DefenseController"/> (毕业答辩) and DefenseConfig (questions seeded only when empty). Text: thesis.csv.
    /// </summary>
    public static class DefenseSceneBuilder
    {
        public const string GameId = "defense";
        public const string ScenePath = GreyboxKit.Root + "/Scenes/MiniGames/Defense.unity";
        public const string DataDir = GreyboxKit.Root + "/Data/MiniGames/Defense";
        public const string DefinitionPath = DataDir + "/Defense.asset";
        public const string ConfigPath = DataDir + "/DefenseConfig.asset";

        [MenuItem("Campus Rx/Mini Games/Build Defense Scene")]
        public static void Build()
        {
            var config = GreyboxKit.LoadOrCreate<DefenseConfig>(ConfigPath);
            if (config.questions == null || config.questions.Length == 0)
            {
                Seed(config);
                EditorUtility.SetDirty(config);
                AssetDatabase.SaveAssets();
            }
            MiniGameSceneKit.Build<DefenseController>(ScenePath, "Defense", DefinitionPath, GameId, "minigame.defense.name",
                c => GreyboxKit.SetRef(c, "config", GreyboxKit.LoadOrCreate<DefenseConfig>(ConfigPath))); // reload: NewScene unloads assets
            UnityEngine.Debug.Log("[Campus Rx] Defense scene built.");
        }

        [MenuItem("Campus Rx/Mini Games/Reset Defense Questions To Defaults")]
        public static void ResetQuestions()
        {
            var config = GreyboxKit.LoadOrCreate<DefenseConfig>(ConfigPath);
            Seed(config);
            EditorUtility.SetDirty(config);
            AssetDatabase.SaveAssets();
        }

        static DefenseQuestion Q(int n, int a, int b, int c) => new DefenseQuestion { id = n.ToString(), points = new[] { a, b, c } };

        static void Seed(DefenseConfig config)
        {
            config.questions = new[]
            {
                Q(1, 2, 1, 0), Q(2, 0, 2, 1), Q(3, 2, 0, 1), Q(4, 0, 2, 1), Q(5, 2, 1, 0),
                Q(6, 2, 0, 1), Q(7, 2, 0, 1), Q(8, 1, 2, 0), Q(9, 0, 2, 1), Q(10, 2, 1, 0),
            };
        }
    }
}
