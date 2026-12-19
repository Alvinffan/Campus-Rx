using CampusRx.MiniGames.FinalExam;
using UnityEditor;

namespace CampusRx.Editor.MiniGames
{
    /// <summary>
    /// Menu: Campus Rx > Mini Games > Build Final Exam Scene. Generates Scenes/MiniGames/FinalExam.unity with the
    /// <see cref="FinalExamController"/> (期末考试) and its config, which points at the other class games' data for
    /// questions (build those scenes first). Text: final.csv.
    /// </summary>
    public static class FinalExamSceneBuilder
    {
        public const string GameId = "final_exam";
        public const string ScenePath = GreyboxKit.Root + "/Scenes/MiniGames/FinalExam.unity";
        public const string DataDir = GreyboxKit.Root + "/Data/MiniGames/FinalExam";
        public const string DefinitionPath = DataDir + "/FinalExam.asset";
        public const string ConfigPath = DataDir + "/FinalExamGameConfig.asset";

        [MenuItem("Campus Rx/Mini Games/Build Final Exam Scene")]
        public static void Build()
        {
            WireSources();
            MiniGameSceneKit.Build<FinalExamController>(ScenePath, "FinalExam", DefinitionPath, GameId, "minigame.final_exam.name",
                c => GreyboxKit.SetRef(c, "config", GreyboxKit.LoadOrCreate<FinalExamGameConfig>(ConfigPath))); // reload: NewScene unloads assets
            UnityEngine.Debug.Log("[Campus Rx] Final exam scene built.");
        }

        /// <summary>Points the config at the question sources (fills only empty slots).</summary>
        public static void WireSources()
        {
            var config = GreyboxKit.LoadOrCreate<FinalExamGameConfig>(ConfigPath);
            if (config.questionBank == null)
                config.questionBank = AssetDatabase.LoadAssetAtPath<CampusRx.MiniGames.ClassQuiz.QuestionBank>(GreyboxKit.Root + "/Data/MiniGames/ClassQuiz/QuestionBank.asset");
            if (config.drugs == null)
                config.drugs = AssetDatabase.LoadAssetAtPath<CampusRx.MiniGames.DrugSort.DrugSortConfig>(DrugSortSceneBuilder.ConfigPath);
            if (config.vocab == null)
                config.vocab = AssetDatabase.LoadAssetAtPath<CampusRx.MiniGames.Vocab.VocabConfig>(VocabSceneBuilder.ConfigPath);
            if (config.dispensary == null)
                config.dispensary = AssetDatabase.LoadAssetAtPath<CampusRx.MiniGames.Dispensary.DispensaryConfig>(DispensarySceneBuilder.ConfigPath);
            EditorUtility.SetDirty(config);
            AssetDatabase.SaveAssets();
            if (config.questionBank == null || config.drugs == null || config.vocab == null || config.dispensary == null)
                UnityEngine.Debug.LogWarning("[Campus Rx] Final exam: some question sources are missing — build the class quiz / drug sort / vocab / dispensary scenes first.");
        }
    }
}
