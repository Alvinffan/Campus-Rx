using System.Collections.Generic;
using CampusRx.MiniGames.DrugSort;
using UnityEditor;
using UnityEngine;

namespace CampusRx.Editor.MiniGames
{
    /// <summary>
    /// Menu: Campus Rx > Mini Games > Build Drug Sort Scene. Generates Scenes/MiniGames/DrugSort.unity with the
    /// <see cref="DrugSortController"/> (药理学 · 药物归类), Data/MiniGames/DrugSort/DrugSortConfig.asset (classes and
    /// drugs seeded only when empty) and the definition. Text: drugsort.csv.
    /// </summary>
    public static class DrugSortSceneBuilder
    {
        public const string GameId = "drugsort";
        public const string ScenePath = GreyboxKit.Root + "/Scenes/MiniGames/DrugSort.unity";
        public const string DataDir = GreyboxKit.Root + "/Data/MiniGames/DrugSort";
        public const string DefinitionPath = DataDir + "/DrugSort.asset";
        public const string ConfigPath = DataDir + "/DrugSortConfig.asset";

        [MenuItem("Campus Rx/Mini Games/Build Drug Sort Scene")]
        public static void Build()
        {
            var config = GreyboxKit.LoadOrCreate<DrugSortConfig>(ConfigPath);
            if (config.drugs == null || config.drugs.Length == 0)
            {
                Seed(config);
                EditorUtility.SetDirty(config);
                AssetDatabase.SaveAssets();
            }
            MiniGameSceneKit.Build<DrugSortController>(ScenePath, "DrugSort", DefinitionPath, GameId, "minigame.drugsort.name",
                c => GreyboxKit.SetRef(c, "config", GreyboxKit.LoadOrCreate<DrugSortConfig>(ConfigPath))); // reload: NewScene unloads assets
            Debug.Log("[Campus Rx] Drug sort scene built.");
        }

        [MenuItem("Campus Rx/Mini Games/Reset Drug Sort Cards To Defaults")]
        public static void ResetCards()
        {
            var config = GreyboxKit.LoadOrCreate<DrugSortConfig>(ConfigPath);
            Seed(config);
            EditorUtility.SetDirty(config);
            AssetDatabase.SaveAssets();
        }

        // Class id → drug ids (text: drugsort.class.<class>, drugsort.drug.<drug> / .note).
        static readonly (string cls, string[] drugs)[] Defaults =
        {
            ("antibacterial", new[] { "amoxicillin", "cefalexin", "azithromycin", "levofloxacin" }),
            ("analgesic", new[] { "aspirin", "ibuprofen", "paracetamol", "diclofenac" }),
            ("antihypertensive", new[] { "nifedipine", "captopril", "losartan", "metoprolol" }),
            ("antidiabetic", new[] { "metformin", "glibenclamide", "acarbose", "insulin" }),
            ("antihistamine", new[] { "loratadine", "cetirizine", "diphenhydramine", "chlorphenamine" }),
            ("antacid", new[] { "omeprazole", "famotidine", "lansoprazole", "pantoprazole" }),
        };

        static void Seed(DrugSortConfig config)
        {
            var classes = new List<DrugClass>();
            var drugs = new List<DrugCard>();
            foreach (var (cls, ids) in Defaults)
            {
                classes.Add(new DrugClass { id = cls, nameKey = "drugsort.class." + cls });
                foreach (var id in ids)
                    drugs.Add(new DrugCard { id = id, classId = cls, nameKey = "drugsort.drug." + id, noteKey = "drugsort.drug." + id + ".note" });
            }
            config.classes = classes.ToArray();
            config.drugs = drugs.ToArray();
        }
    }
}
