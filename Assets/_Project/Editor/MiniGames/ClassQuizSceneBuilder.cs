using System.Collections.Generic;
using System.IO;
using System.Linq;
using CampusRx.Core;
using CampusRx.MiniGames;
using CampusRx.MiniGames.ClassQuiz;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CampusRx.Editor.MiniGames
{
    /// <summary>
    /// Menu: Campus Rx > Mini Games > Build Class Quiz Scene.
    /// Generates Scenes/MiniGames/ClassQuiz.unity (a root "ClassQuiz" object with <see cref="QuizController"/>
    /// plus a standalone-only camera), the config assets under Data/MiniGames/, and adds the scene to Build Settings.
    /// The question bank asset is rewritten from <see cref="ClassQuizQuestionSeed"/> every time; QuizConfig keeps
    /// Inspector edits. The campus wires <see cref="MiniGameRunner"/> + the ClassQuiz definition onto classroom seats.
    /// </summary>
    public static class ClassQuizSceneBuilder
    {
        public const string GameId = "class_quiz";
        public const string ScenePath = GreyboxKit.Root + "/Scenes/MiniGames/ClassQuiz.unity";
        public const string DataDir = GreyboxKit.Root + "/Data/MiniGames/ClassQuiz";
        public const string DefinitionPath = DataDir + "/ClassQuiz.asset";
        public const string BankPath = DataDir + "/QuestionBank.asset";
        public const string ConfigPath = DataDir + "/QuizConfig.asset";
        /// <summary>String tables for playing a mini-game scene on its own (the campus uses its own LocalizationConfig).</summary>
        public const string StandaloneLocalizationPath = GreyboxKit.Root + "/Data/MiniGames/MiniGameLocalization.asset";
        const string LocalizationDir = GreyboxKit.Root + "/Localization";
        const string QuestionTablePath = LocalizationDir + "/quiz_questions.csv";
        const string NameKey = "minigame.class_quiz.name";

        [MenuItem("Campus Rx/Mini Games/Build Class Quiz Scene")]
        public static void Build()
        {
            if (!GreyboxKit.Unattended && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null &&
                !GreyboxKit.Confirm($"{ScenePath} already exists. Rebuild it?", "Rebuild"))
                return;

            string previousScene = SceneManager.GetActiveScene().path;

            // New scene first, then load assets (NewScene unloads unused assets).
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var bank = GreyboxKit.LoadOrCreate<QuestionBank>(BankPath);
            bank.questions = ClassQuizQuestionSeed.Create();
            EditorUtility.SetDirty(bank);

            var config = GreyboxKit.LoadOrCreate<QuizConfig>(ConfigPath);

            var definition = GreyboxKit.LoadOrCreate<MiniGameDefinition>(DefinitionPath);
            definition.id = GameId;
            definition.nameKey = NameKey;
            definition.scenePath = ScenePath;
            EditorUtility.SetDirty(definition);

            var localization = GreyboxKit.LoadOrCreate<LocalizationConfig>(StandaloneLocalizationPath);
            localization.tables = FindCsvTables();
            EditorUtility.SetDirty(localization);
            AssetDatabase.SaveAssets();

            // Standalone-only camera so the scene shows something when played on its own.
            var cameraGo = new GameObject("Standalone Camera");
            var camera = cameraGo.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;
            camera.cullingMask = 0;

            var root = new GameObject("ClassQuiz");
            var controller = root.AddComponent<QuizController>();
            GreyboxKit.SetRef(controller, "config", config);
            GreyboxKit.SetRef(controller, "bank", bank);
            GreyboxKit.SetRef(controller, "standaloneLocalization", localization);
            var so = new SerializedObject(controller);
            var standaloneOnly = so.FindProperty("standaloneOnly");
            standaloneOnly.arraySize = 1;
            standaloneOnly.GetArrayElementAtIndex(0).objectReferenceValue = cameraGo;
            so.ApplyModifiedPropertiesWithoutUndo();

            GreyboxKit.EnsureFolder(Path.GetDirectoryName(ScenePath)?.Replace('\\', '/'));
            EditorSceneManager.SaveScene(scene, ScenePath);
            AddSceneToBuild(ScenePath);

            string report = Report(bank);
            Debug.Log("[Campus Rx] Class quiz scene built. " + report);

            if (!string.IsNullOrEmpty(previousScene) && previousScene != ScenePath &&
                AssetDatabase.LoadAssetAtPath<SceneAsset>(previousScene) != null)
                EditorSceneManager.OpenScene(previousScene, OpenSceneMode.Single);

            GreyboxKit.Notify("Campus Rx", $"Built {ScenePath}.\n{report}\n\n" +
                                           "Rebuild the campus so classroom seats get the MiniGameRunner and the quiz.");
        }

        /// <summary>Appends the scene to Build Settings (keeps the existing order, so the campus stays first).</summary>
        internal static void AddSceneToBuild(string path)
        {
            var scenes = EditorBuildSettings.scenes.ToList();
            int index = scenes.FindIndex(s => s.path == path);
            if (index >= 0)
            {
                if (scenes[index].enabled)
                    return;
                scenes[index] = new EditorBuildSettingsScene(path, true);
            }
            else
            {
                scenes.Add(new EditorBuildSettingsScene(path, true));
            }
            EditorBuildSettings.scenes = scenes.ToArray();
            if (scenes.Count == 1)
                Debug.LogWarning("[Campus Rx] ClassQuiz is the only scene in Build Settings; build the campus so it becomes scene 0.");
        }

        internal static TextAsset[] FindCsvTables()
        {
            return AssetDatabase.FindAssets("t:TextAsset", new[] { LocalizationDir })
                .Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => p.EndsWith(".csv"))
                .OrderBy(p => p == $"{LocalizationDir}/core.csv" ? 0 : 1).ThenBy(p => p)
                .Select(AssetDatabase.LoadAssetAtPath<TextAsset>)
                .Where(t => t != null)
                .ToArray();
        }

        /// <summary>Question count per course, plus any question whose text keys are missing from quiz_questions.csv.</summary>
        static string Report(QuestionBank bank)
        {
            var keys = new HashSet<string>();
            if (File.Exists(QuestionTablePath))
            {
                foreach (var line in File.ReadAllLines(QuestionTablePath))
                {
                    int comma = line.IndexOf(',');
                    if (comma > 0 && !line.StartsWith("#"))
                        keys.Add(line.Substring(0, comma).Trim());
                }
            }

            var missing = new List<string>();
            foreach (var q in bank.questions)
            {
                if (!keys.Contains(q.QuestionTextKey()) || !keys.Contains(q.ExplanationTextKey()))
                    missing.Add(q.id);
                else
                    for (int i = 0; i < QuizQuestion.OptionCount; i++)
                        if (!keys.Contains(q.OptionTextKey(i)))
                        {
                            missing.Add(q.id);
                            break;
                        }
            }
            foreach (var id in missing)
                Debug.LogError($"[Campus Rx] Class quiz question '{id}' has missing text in {QuestionTablePath}.");

            var perCourse = bank.questions.GroupBy(q => q.courseId).Select(g => $"{g.Key}: {g.Count()}");
            return $"{bank.questions.Length} questions ({string.Join(", ", perCourse)})" +
                   (missing.Count > 0 ? $", {missing.Count} with missing text" : "");
        }
    }
}
