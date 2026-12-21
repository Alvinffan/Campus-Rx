using CampusRx.MiniGames.March;
using UnityEditor;

namespace CampusRx.Editor.MiniGames
{
    /// <summary>
    /// Menu: Campus Rx > Mini Games > Build March Scene. Generates Scenes/MiniGames/March.unity with the
    /// <see cref="MarchController"/> (军训 · 踢正步) and its MarchConfig. Text: drill.csv.
    /// </summary>
    public static class MarchSceneBuilder
    {
        public const string GameId = "march";
        public const string ScenePath = GreyboxKit.Root + "/Scenes/MiniGames/March.unity";
        public const string DataDir = GreyboxKit.Root + "/Data/MiniGames/March";
        public const string DefinitionPath = DataDir + "/March.asset";
        public const string ConfigPath = DataDir + "/MarchConfig.asset";

        [MenuItem("Campus Rx/Mini Games/Build March Scene")]
        public static void Build()
        {
            GreyboxKit.LoadOrCreate<MarchConfig>(ConfigPath);
            AssetDatabase.SaveAssets();
            MiniGameSceneKit.Build<MarchController>(ScenePath, "March", DefinitionPath, GameId, "minigame.march.name",
                c => GreyboxKit.SetRef(c, "config", GreyboxKit.LoadOrCreate<MarchConfig>(ConfigPath))); // reload: NewScene unloads assets
            UnityEngine.Debug.Log("[Campus Rx] March scene built.");
        }
    }
}
