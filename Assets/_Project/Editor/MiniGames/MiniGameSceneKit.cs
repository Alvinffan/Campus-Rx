using System;
using System.IO;
using CampusRx.Core;
using CampusRx.MiniGames;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CampusRx.Editor.MiniGames
{
    /// <summary>
    /// Shared steps of the mini-game scene builders: a fresh scene with a standalone-only camera (with an
    /// AudioListener), one root object carrying the <see cref="MiniGameController"/>, the definition asset, the
    /// standalone string tables, and the Build Settings entry. Returns to the previously open scene.
    /// </summary>
    internal static class MiniGameSceneKit
    {
        public static void Build<T>(string scenePath, string rootName, string definitionPath, string gameId, string nameKey,
            Action<T> configure) where T : MiniGameController
        {
            string previousScene = SceneManager.GetActiveScene().path;
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var definition = GreyboxKit.LoadOrCreate<MiniGameDefinition>(definitionPath);
            definition.id = gameId;
            definition.nameKey = nameKey;
            definition.scenePath = scenePath;
            EditorUtility.SetDirty(definition);

            var localization = GreyboxKit.LoadOrCreate<LocalizationConfig>(ClassQuizSceneBuilder.StandaloneLocalizationPath);
            localization.tables = ClassQuizSceneBuilder.FindCsvTables();
            EditorUtility.SetDirty(localization);
            AssetDatabase.SaveAssets();

            var cameraGo = new GameObject("Standalone Camera");
            var camera = cameraGo.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.08f, 0.09f, 0.11f);
            camera.cullingMask = 0;
            cameraGo.AddComponent<AudioListener>();

            var root = new GameObject(rootName);
            var controller = root.AddComponent<T>();
            GreyboxKit.SetRef(controller, "standaloneLocalization", localization);
            var so = new SerializedObject(controller);
            var standaloneOnly = so.FindProperty("standaloneOnly");
            standaloneOnly.arraySize = 1;
            standaloneOnly.GetArrayElementAtIndex(0).objectReferenceValue = cameraGo;
            so.ApplyModifiedPropertiesWithoutUndo();
            configure?.Invoke(controller);

            GreyboxKit.EnsureFolder(Path.GetDirectoryName(scenePath)?.Replace('\\', '/'));
            EditorSceneManager.SaveScene(scene, scenePath);
            ClassQuizSceneBuilder.AddSceneToBuild(scenePath);

            if (!string.IsNullOrEmpty(previousScene) && previousScene != scenePath &&
                AssetDatabase.LoadAssetAtPath<SceneAsset>(previousScene) != null)
                EditorSceneManager.OpenScene(previousScene, OpenSceneMode.Single);

        }
    }
}
