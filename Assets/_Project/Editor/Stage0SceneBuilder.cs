using System.Linq;
using CampusRx.Player;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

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
        const string Root = "Assets/_Project";
        const string ScenePath = Root + "/Scenes/Stage0_Playground.unity";
        const string SettingsPath = Root + "/Data/Player/PlayerConfig.asset";
        const string VolumeProfilePath = Root + "/Art/Stage0_VolumeProfile.asset";
        const string MaterialsDir = Root + "/Art/Materials";
        const string InputActionsPath = "Assets/InputSystem_Actions.inputactions";

        [MenuItem("Campus Rx/Stage 0/Build Playground Scene")]
        public static void Build()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null &&
                !EditorUtility.DisplayDialog("Campus Rx", $"{ScenePath} already exists. Rebuild it?", "Rebuild", "Cancel"))
                return;

            // Create the scene BEFORE loading assets: NewScene(Single) unloads unused assets,
            // which would turn freshly loaded/created assets into null references.
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var inputActions = AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputActionsPath);
            if (inputActions == null)
            {
                EditorUtility.DisplayDialog("Campus Rx", $"Input actions not found at {InputActionsPath}.", "OK");
                return;
            }

            var settings = LoadOrCreate<PlayerConfig>(SettingsPath);
            var volumeProfile = CreateVolumeProfile();
            var matGround = LoadOrCreateMaterial("M_Grey_Ground", new Color(0.42f, 0.45f, 0.42f));
            var matBlock = LoadOrCreateMaterial("M_Grey_Block", new Color(0.78f, 0.78f, 0.80f));
            var matPath = LoadOrCreateMaterial("M_Grey_Path", new Color(0.62f, 0.58f, 0.52f));
            var matPlayer = LoadOrCreateMaterial("M_Player", new Color(0.20f, 0.55f, 0.95f));

            // --- Lighting ---
            var sun = new GameObject("Sun");
            var light = sun.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.6f;
            light.color = new Color(1f, 0.96f, 0.88f);
            light.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(45f, -35f, 0f);
            RenderSettings.sun = light;

            // --- Post processing ---
            var volumeGo = new GameObject("Global Volume");
            var volume = volumeGo.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = volumeProfile;

            // --- Greybox ground & scale references (1 unit = 1 metre) ---
            var env = new GameObject("Environment").transform;
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground_200m";
            ground.transform.SetParent(env);
            ground.transform.localScale = new Vector3(20f, 1f, 20f); // 200 x 200 m
            ground.GetComponent<Renderer>().sharedMaterial = matGround;
            ground.isStatic = true;

            // A 100 m path: at walk speed this is the "how long does a stroll feel" test.
            Block(env, "Path_100m", new Vector3(0f, 0.01f, 50f), new Vector3(4f, 0.02f, 100f), matPath);
            // A teaching-building-sized block (5 floors ~ 18 m) to judge camera framing and scale.
            Block(env, "Building_Reference_5F", new Vector3(14f, 9f, 60f), new Vector3(16f, 18f, 40f), matBlock);
            // Steps and a ramp to test the CharacterController.
            for (int i = 0; i < 6; i++)
                Block(env, $"Step_{i + 1}", new Vector3(-8f, 0.075f + i * 0.15f, 10f + i * 0.35f), new Vector3(3f, 0.15f + i * 0.3f, 0.35f), matBlock);
            var ramp = Block(env, "Ramp_15deg", new Vector3(-8f, 0.9f, 22f), new Vector3(3f, 0.2f, 8f), matBlock);
            ramp.transform.rotation = Quaternion.Euler(-15f, 0f, 0f);
            Block(env, "Crate_1m", new Vector3(5f, 0.5f, 6f), Vector3.one, matBlock);

            // --- Player ---
            var player = new GameObject("Player");
            player.tag = "Player";
            player.transform.position = new Vector3(0f, 0.05f, 0f);
            var cc = player.AddComponent<CharacterController>();
            cc.height = 1.75f;
            cc.radius = 0.3f;
            cc.center = new Vector3(0f, 0.875f, 0f);
            cc.slopeLimit = 45f;
            cc.stepOffset = 0.35f;

            var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.name = "Body_Placeholder";
            Object.DestroyImmediate(body.GetComponent<Collider>());
            body.transform.SetParent(player.transform, false);
            body.transform.localPosition = new Vector3(0f, 0.875f, 0f);
            body.transform.localScale = new Vector3(0.6f, 0.875f, 0.6f);
            body.GetComponent<Renderer>().sharedMaterial = matPlayer;

            // A "nose" so you can see which way the character faces.
            var nose = GameObject.CreatePrimitive(PrimitiveType.Cube);
            nose.name = "Facing_Marker";
            Object.DestroyImmediate(nose.GetComponent<Collider>());
            nose.transform.SetParent(player.transform, false);
            nose.transform.localPosition = new Vector3(0f, 1.45f, 0.3f);
            nose.transform.localScale = new Vector3(0.15f, 0.08f, 0.15f);
            nose.GetComponent<Renderer>().sharedMaterial = matBlock;

            var camTarget = new GameObject("CameraTarget").transform;
            camTarget.SetParent(player.transform, false);
            camTarget.localPosition = new Vector3(0f, 1.5f, 0f);

            // --- Main camera (renders) ---
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.allowHDR = true;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 1000f;
            camGo.AddComponent<AudioListener>();
            var urpCam = cam.GetUniversalAdditionalCameraData();
            urpCam.renderPostProcessing = true;
            urpCam.antialiasing = AntialiasingMode.TemporalAntiAliasing;
            camGo.AddComponent<CinemachineBrain>();
            camGo.transform.position = new Vector3(0f, 3f, -5f);

            // --- Cinemachine follow camera (decides where Main Camera goes) ---
            var vcamGo = new GameObject("CM Follow Camera");
            var vcam = vcamGo.AddComponent<CinemachineCamera>();
            vcam.Target.TrackingTarget = camTarget;
            vcam.Lens.FieldOfView = settings.cameraFieldOfView;
            var orbital = vcamGo.AddComponent<CinemachineOrbitalFollow>();
            orbital.OrbitStyle = CinemachineOrbitalFollow.OrbitStyles.Sphere;
            orbital.Radius = settings.cameraDistance;
            orbital.TrackerSettings.BindingMode = Unity.Cinemachine.TargetTracking.BindingMode.WorldSpace;
            orbital.VerticalAxis.Range = settings.cameraPitchRange;
            orbital.VerticalAxis.Value = 15f;
            orbital.VerticalAxis.Center = 15f;
            vcamGo.AddComponent<CinemachineRotationComposer>();
            var deoccluder = vcamGo.AddComponent<CinemachineDeoccluder>();
            deoccluder.CollideAgainst = ~(1 << 2); // everything except Ignore Raycast
            deoccluder.IgnoreTag = "Player";

            var camInput = vcamGo.AddComponent<ThirdPersonCameraInput>();
            SetRef(camInput, "settings", settings);
            SetRef(camInput, "inputActions", inputActions);

            var pc = player.AddComponent<PlayerController>();
            SetRef(pc, "settings", settings);
            SetRef(pc, "inputActions", inputActions);
            SetRef(pc, "cameraTransform", camGo.transform);

            EditorSceneManager.SaveScene(scene, ScenePath);
            AddSceneToBuildFirst(ScenePath);
            Selection.activeGameObject = player;
            Debug.Log($"[Campus Rx] Built {ScenePath}. Press Play: WASD / left stick to move, Shift to sprint, Space to jump, mouse / right stick to look, Esc to free the cursor.");
        }

        static GameObject Block(Transform parent, string name, Vector3 pos, Vector3 size, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent);
            go.transform.position = pos;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            go.isStatic = true;
            return go;
        }

        static void SetRef(Object target, string field, Object value)
        {
            var so = new SerializedObject(target);
            var prop = so.FindProperty(field);
            if (prop == null)
            {
                Debug.LogError($"[Campus Rx] Field '{field}' not found on {target.GetType().Name}.");
                return;
            }
            prop.objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static T LoadOrCreate<T>(string path) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null)
                return asset;
            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            AssetDatabase.SaveAssets();
            return asset;
        }

        static Material LoadOrCreateMaterial(string name, Color color)
        {
            string path = $"{MaterialsDir}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat != null)
                return mat;
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            mat = new Material(shader) { name = name };
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Smoothness", 0.2f);
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        static VolumeProfile CreateVolumeProfile()
        {
            var existing = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfilePath);
            if (existing != null)
                return existing;

            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, VolumeProfilePath);

            var tonemap = profile.Add<Tonemapping>(true);
            tonemap.mode.value = TonemappingMode.Neutral;

            var bloom = profile.Add<Bloom>(true);
            bloom.intensity.value = 0.3f;
            bloom.threshold.value = 1.1f;
            bloom.scatter.value = 0.6f;

            var color = profile.Add<ColorAdjustments>(true);
            color.postExposure.value = 0.1f;
            color.contrast.value = 8f;
            color.saturation.value = 8f;

            var vignette = profile.Add<Vignette>(true);
            vignette.intensity.value = 0.18f;

            foreach (var component in profile.components)
            {
                component.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
                AssetDatabase.AddObjectToAsset(component, profile);
            }
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            return profile;
        }

        static void AddSceneToBuildFirst(string path)
        {
            var scenes = EditorBuildSettings.scenes.Where(s => s.path != path).ToList();
            scenes.Insert(0, new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
