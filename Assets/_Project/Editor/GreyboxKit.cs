using System.Linq;
using CampusRx.Player;
using Unity.Cinemachine;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace CampusRx.Editor
{
    /// <summary>
    /// Shared helpers for the greybox scene builders (Stage 0 playground, Stage 1 campus):
    /// asset loading, primitive blocks, lighting, and the player + camera rig.
    /// </summary>
    internal static class GreyboxKit
    {
        public const string Root = "Assets/_Project";
        public const string PlayerConfigPath = Root + "/Data/Player/PlayerConfig.asset";
        public const string VolumeProfilePath = Root + "/Art/Stage0_VolumeProfile.asset";
        public const string MaterialsDir = Root + "/Art/Materials";
        public const string InputActionsPath = "Assets/InputSystem_Actions.inputactions";

        /// <summary>Set by EditorBridge while it runs a menu item: dialogs auto-accept instead of blocking.</summary>
        public static bool Unattended;

        public static bool Confirm(string message, string ok = "OK", string cancel = "Cancel") =>
            Unattended || EditorUtility.DisplayDialog("Campus Rx", message, ok, cancel);

        public static void Notify(string title, string message)
        {
            if (!Unattended)
                EditorUtility.DisplayDialog(title, message, "OK");
        }

        /// <summary>
        /// Loads the assets every greybox scene needs. Call this AFTER EditorSceneManager.NewScene:
        /// NewScene(Single) unloads unused assets, which turns earlier references into nulls.
        /// </summary>
        public static bool TryLoadCommon(out PlayerConfig settings, out InputActionAsset inputActions)
        {
            settings = LoadOrCreate<PlayerConfig>(PlayerConfigPath);
            inputActions = AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputActionsPath);
            if (inputActions != null)
                return true;
            Notify("Campus Rx", $"Input actions not found at {InputActionsPath}.");
            Debug.LogError($"[Campus Rx] Input actions not found at {InputActionsPath}.");
            return false;
        }

        public static T LoadOrCreate<T>(string path) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null)
                return asset;
            EnsureFolder(System.IO.Path.GetDirectoryName(path)?.Replace('\\', '/'));
            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            AssetDatabase.SaveAssets();
            return AssetDatabase.LoadAssetAtPath<T>(path);
        }

        public static void EnsureFolder(string folder)
        {
            if (string.IsNullOrEmpty(folder) || AssetDatabase.IsValidFolder(folder))
                return;
            string parent = System.IO.Path.GetDirectoryName(folder)?.Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(folder));
        }

        public static Material LoadOrCreateMaterial(string name, Color color)
        {
            string path = $"{MaterialsDir}/{name}.mat";
            color = Campus.ScenePalette.Resolve(name, color);
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat != null)
            {
                if (mat.HasProperty("_BaseColor") && mat.GetColor("_BaseColor") != color)
                {
                    mat.SetColor("_BaseColor", color);
                    EditorUtility.SetDirty(mat);
                }
                Campus.ScenePalette.ApplySurface(mat);
                return mat;
            }
            EnsureFolder(MaterialsDir);
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            mat = new Material(shader) { name = name };
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Smoothness", 0.2f);
            AssetDatabase.CreateAsset(mat, path);
            Campus.ScenePalette.ApplySurface(mat);
            return mat;
        }

        /// <summary>World-space cube. Pass collider:false for purely visual pieces (road paint, water).</summary>
        public static GameObject Block(Transform parent, string name, Vector3 pos, Vector3 size, Material mat, bool collider = true)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent);
            go.transform.position = pos;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            if (!collider)
                Object.DestroyImmediate(go.GetComponent<Collider>());
            go.isStatic = true;
            return go;
        }

        /// <summary>Cube positioned in the parent's local space (for rotated buildings).</summary>
        public static GameObject LocalBlock(Transform parent, string name, Vector3 localPos, Vector3 size, Material mat, bool collider = true)
        {
            var go = Block(parent, name, Vector3.zero, size, mat, collider);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.identity;
            return go;
        }

        public static void SetRef(Object target, string field, Object value)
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
            if (value != null && prop.objectReferenceValue == null)
                Debug.LogError($"[Campus Rx] Failed to assign '{field}' on {target.GetType().Name}.");
        }

        /// <summary>Directional sun + global post-processing volume.</summary>
        public static void CreateSunAndVolume()
        {
            var sun = new GameObject("Sun");
            var light = sun.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.6f;
            light.color = new Color(1f, 0.96f, 0.88f);
            light.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(45f, -35f, 0f);
            RenderSettings.sun = light;
            Campus.ScenePalette.ApplyAtmosphere();

            var volumeGo = new GameObject("Global Volume");
            var volume = volumeGo.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = LoadOrCreateVolumeProfile();
        }

        /// <summary>
        /// Player (CharacterController + placeholder capsule), main camera and Cinemachine follow camera.
        /// The camera starts behind the player, looking the way the player faces.
        /// </summary>
        public static GameObject CreatePlayerRig(Vector3 position, float yaw, PlayerConfig settings,
            InputActionAsset inputActions, Material bodyMat, Material markerMat)
        {
            var player = new GameObject("Player");
            player.tag = "Player";
            player.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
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
            body.GetComponent<Renderer>().sharedMaterial = bodyMat;

            // A "nose" so you can see which way the character faces.
            var nose = GameObject.CreatePrimitive(PrimitiveType.Cube);
            nose.name = "Facing_Marker";
            Object.DestroyImmediate(nose.GetComponent<Collider>());
            nose.transform.SetParent(player.transform, false);
            nose.transform.localPosition = new Vector3(0f, 1.45f, 0.3f);
            nose.transform.localScale = new Vector3(0.15f, 0.08f, 0.15f);
            nose.GetComponent<Renderer>().sharedMaterial = markerMat;

            var camTarget = new GameObject("CameraTarget").transform;
            camTarget.SetParent(player.transform, false);
            camTarget.localPosition = new Vector3(0f, 1.15f, 0f); // chibi characters are ~1.3 m tall

            // Main camera (renders).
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
            camGo.transform.position = position + Quaternion.Euler(0f, yaw, 0f) * new Vector3(0f, 3f, -5f);

            // Cinemachine follow camera (decides where Main Camera goes).
            var vcamGo = new GameObject("CM Follow Camera");
            var vcam = vcamGo.AddComponent<CinemachineCamera>();
            vcam.Target.TrackingTarget = camTarget;
            vcam.Lens.FieldOfView = settings.cameraFieldOfView;
            var orbital = vcamGo.AddComponent<CinemachineOrbitalFollow>();
            orbital.OrbitStyle = CinemachineOrbitalFollow.OrbitStyles.Sphere;
            orbital.Radius = settings.cameraDistance;
            orbital.TrackerSettings.BindingMode = Unity.Cinemachine.TargetTracking.BindingMode.WorldSpace;
            orbital.HorizontalAxis.Value = Mathf.Repeat(yaw + 180f, 360f) - 180f;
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
            // Low-poly student look (wardrobe-ready); the capsule stays as the edit-time placeholder.
            var rig = player.AddComponent<CampusRx.Characters.CharacterRig>();
            var catalog = OutfitCatalog();
            rig.Setup(catalog, CharacterMaterial(), catalog.Preset("player_m") ?? new CampusRx.Characters.CharacterAppearance(), true);
            rig.ConfigurePlaceholders(new[] { body.GetComponent<Renderer>(), nose.GetComponent<Renderer>() });
            player.AddComponent<CampusRx.Characters.CharacterAnimator>();

            var hider = player.AddComponent<HideWhenCameraClose>();
            SetRef(hider, "settings", settings);
            SetRef(hider, "cameraTransform", camGo.transform);
            SetRef(hider, "target", camTarget);
            var so = new SerializedObject(hider);
            var list = so.FindProperty("renderers");
            list.arraySize = 2;
            list.GetArrayElementAtIndex(0).objectReferenceValue = body.GetComponent<Renderer>();
            list.GetArrayElementAtIndex(1).objectReferenceValue = nose.GetComponent<Renderer>();
            so.ApplyModifiedPropertiesWithoutUndo();
            return player;
        }

        /// <summary>Shared base material for character parts (tinted per colour at runtime).</summary>
        /// <summary>Shared CampusRx/Toon material for every character (colours are in the generated meshes).</summary>
        public static Material CharacterMaterial()
        {
            string path = $"{MaterialsDir}/M_Character_Toon.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat != null) return mat;
            EnsureFolder(MaterialsDir);
            mat = new Material(Shader.Find("CampusRx/Toon")) { name = "M_Character_Toon", enableInstancing = true };
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        /// <summary>A standing story character (preset from the outfit catalog) with idle animation.</summary>
        public static GameObject PlaceCharacter(Transform parent, string name, Vector3 localPos, float localYaw, string presetId)
        {
            var catalog = OutfitCatalog();
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(0f, localYaw, 0f);
            var rig = go.AddComponent<CampusRx.Characters.CharacterRig>();
            rig.Setup(catalog, CharacterMaterial(), catalog.Preset(presetId) ?? new CampusRx.Characters.CharacterAppearance(), true);
            go.AddComponent<CampusRx.Characters.CharacterAnimator>();
            return go;
        }

        /// <summary>The outfit catalog asset, refreshed from the code defaults (OutfitCatalog.cs is the source of truth).</summary>
        public static CampusRx.Characters.OutfitCatalog OutfitCatalog()
        {
            var asset = LoadOrCreate<CampusRx.Characters.OutfitCatalog>(Root + "/Data/Characters/OutfitCatalog.asset");
            var fresh = ScriptableObject.CreateInstance<CampusRx.Characters.OutfitCatalog>();
            EditorUtility.CopySerialized(fresh, asset);
            Object.DestroyImmediate(fresh);
            asset.name = "OutfitCatalog";
            EditorUtility.SetDirty(asset);
            return asset;
        }

        public static void AddSceneToBuildFirst(string path)
        {
            var scenes = EditorBuildSettings.scenes.Where(s => s.path != path).ToList();
            scenes.Insert(0, new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        static VolumeProfile LoadOrCreateVolumeProfile()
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
    }
}
