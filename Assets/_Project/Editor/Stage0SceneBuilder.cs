using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CampusRx.Editor
{
    /// <summary>
    /// Menu: Campus Rx > Stage 0 > Build Playground Scene.
    /// Builds a flat test scene with a controllable third-person character,
    /// a Cinemachine follow camera and a basic post-processing volume.
    /// Safe to run again: it asks before overwriting.
    /// </summary>
    public static class Stage0SceneBuilder
    {
        const string ScenePath = GreyboxKit.Root + "/Scenes/Stage0_Playground.unity";

        [MenuItem("Campus Rx/Stage 0/Build Playground Scene")]
        public static void Build()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null &&
                !EditorUtility.DisplayDialog("Campus Rx", $"{ScenePath} already exists. Rebuild it?", "Rebuild", "Cancel"))
                return;

            // New scene first, then load assets (see GreyboxKit.TryLoadCommon).
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            if (!GreyboxKit.TryLoadCommon(out var settings, out var inputActions))
                return;

            var matGround = GreyboxKit.LoadOrCreateMaterial("M_Grey_Ground", new Color(0.42f, 0.45f, 0.42f));
            var matBlock = GreyboxKit.LoadOrCreateMaterial("M_Grey_Block", new Color(0.78f, 0.78f, 0.80f));
            var matPath = GreyboxKit.LoadOrCreateMaterial("M_Grey_Path", new Color(0.62f, 0.58f, 0.52f));
            var matPlayer = GreyboxKit.LoadOrCreateMaterial("M_Player", new Color(0.20f, 0.55f, 0.95f));

            GreyboxKit.CreateSunAndVolume();

            // --- Greybox ground & scale references (1 unit = 1 metre) ---
            var env = new GameObject("Environment").transform;
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground_200m";
            ground.transform.SetParent(env);
            ground.transform.localScale = new Vector3(20f, 1f, 20f); // 200 x 200 m
            ground.GetComponent<Renderer>().sharedMaterial = matGround;
            ground.isStatic = true;

            // A 100 m path: at walk speed this is the "how long does a stroll feel" test.
            GreyboxKit.Block(env, "Path_100m", new Vector3(0f, 0.01f, 50f), new Vector3(4f, 0.02f, 100f), matPath);
            // A teaching-building-sized block (5 floors ~ 18 m) to judge camera framing and scale.
            GreyboxKit.Block(env, "Building_Reference_5F", new Vector3(14f, 9f, 60f), new Vector3(16f, 18f, 40f), matBlock);
            // Steps and a ramp to test the CharacterController.
            for (int i = 0; i < 6; i++)
                GreyboxKit.Block(env, $"Step_{i + 1}", new Vector3(-8f, 0.075f + i * 0.15f, 10f + i * 0.35f), new Vector3(3f, 0.15f + i * 0.3f, 0.35f), matBlock);
            var ramp = GreyboxKit.Block(env, "Ramp_15deg", new Vector3(-8f, 0.9f, 22f), new Vector3(3f, 0.2f, 8f), matBlock);
            ramp.transform.rotation = Quaternion.Euler(-15f, 0f, 0f);
            GreyboxKit.Block(env, "Crate_1m", new Vector3(5f, 0.5f, 6f), Vector3.one, matBlock);

            var player = GreyboxKit.CreatePlayerRig(new Vector3(0f, 0.05f, 0f), 0f, settings, inputActions, matPlayer, matBlock);

            EditorSceneManager.SaveScene(scene, ScenePath);
            GreyboxKit.AddSceneToBuildFirst(ScenePath);
            Selection.activeGameObject = player;
            Debug.Log($"[Campus Rx] Built {ScenePath}. Press Play: WASD / left stick to move, Shift to sprint, Space to jump, mouse / right stick to look, Esc to free the cursor.");
        }
    }
}
