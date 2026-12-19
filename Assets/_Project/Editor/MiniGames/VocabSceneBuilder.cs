using CampusRx.MiniGames.Vocab;
using UnityEditor;
using UnityEngine;

namespace CampusRx.Editor.MiniGames
{
    /// <summary>
    /// Menu: Campus Rx > Mini Games > Build Vocab Scene. Generates Scenes/MiniGames/Vocab.unity with the
    /// <see cref="VocabController"/> (药学英语 · 词卡配对, the english class), Data/MiniGames/Vocab/VocabConfig.asset
    /// (pairs seeded only when empty) and the definition. Text: vocab.csv.
    /// </summary>
    public static class VocabSceneBuilder
    {
        public const string GameId = "vocab";
        public const string ScenePath = GreyboxKit.Root + "/Scenes/MiniGames/Vocab.unity";
        public const string DataDir = GreyboxKit.Root + "/Data/MiniGames/Vocab";
        public const string DefinitionPath = DataDir + "/Vocab.asset";
        public const string ConfigPath = DataDir + "/VocabConfig.asset";

        public static readonly string[] PairIds =
        {
            "tablet", "capsule", "injection", "dosage", "side_effect", "prescription", "placebo", "antibiotic",
            "analgesic", "vaccine", "ointment", "syrup", "half_life", "bioavailability", "contraindication", "pharmacist",
            "clinical_trial", "excipient", "overdose", "generic", "active_ingredient", "sustained_release", "receptor", "metabolism",
        };

        [MenuItem("Campus Rx/Mini Games/Build Vocab Scene")]
        public static void Build()
        {
            var config = GreyboxKit.LoadOrCreate<VocabConfig>(ConfigPath);
            if (config.pairs == null || config.pairs.Length == 0)
            {
                Seed(config);
                EditorUtility.SetDirty(config);
                AssetDatabase.SaveAssets();
            }
            MiniGameSceneKit.Build<VocabController>(ScenePath, "Vocab", DefinitionPath, GameId, "minigame.vocab.name",
                c => GreyboxKit.SetRef(c, "config", GreyboxKit.LoadOrCreate<VocabConfig>(ConfigPath))); // reload: NewScene unloads assets
            Debug.Log("[Campus Rx] Vocab scene built.");
        }

        [MenuItem("Campus Rx/Mini Games/Reset Vocab Pairs To Defaults")]
        public static void ResetPairs()
        {
            var config = GreyboxKit.LoadOrCreate<VocabConfig>(ConfigPath);
            Seed(config);
            EditorUtility.SetDirty(config);
            AssetDatabase.SaveAssets();
        }

        static void Seed(VocabConfig config)
        {
            config.pairs = new VocabPair[PairIds.Length];
            for (int i = 0; i < PairIds.Length; i++)
                config.pairs[i] = new VocabPair { id = PairIds[i], termKey = $"vocab.term.{PairIds[i]}", meaningKey = $"vocab.meaning.{PairIds[i]}" };
        }
    }
}
