using System.Collections.Generic;
using System.Linq;
using CampusRx.Core;
using CampusRx.Player;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;

namespace CampusRx.Editor.Campus
{
    /// <summary>
    /// Stage 2 part of the campus build: config assets, game systems (clock, session), campus places,
    /// player interaction and the NavMesh. Called by <see cref="CampusGreyboxBuilder"/> after the geometry exists.
    /// </summary>
    internal static class CampusGameplayBuilder
    {
        const string CoreDataDir = GreyboxKit.Root + "/Data/Core";
        const string LocalizationDir = GreyboxKit.Root + "/Localization";
        const string NavMeshPath = GreyboxKit.Root + "/Scenes/Campus_NavMesh.asset";

        public sealed class Context
        {
            public Transform campusRoot;
            public GameObject player;
            public PlayerConfig settings;
            public InputActionAsset inputActions;
            public CampusLayout layout;
            public readonly Dictionary<string, Transform> buildingRoots = new Dictionary<string, Transform>();
            public Transform gateRoot;
            /// <summary>Generated meshes to save with the scene (OSM builder); null = meshes stay in the scene.</summary>
            public List<Mesh> meshes;
        }

        /// <summary>Everything later build steps (HUD, interactables, NPCs) need.</summary>
        public sealed class Result
        {
            public GameObject systems;
            public GameSession session;
            public GameClock clock;
            public CampusDirectory directory;
            public PlayerInteractor interactor;
            public readonly Dictionary<string, CampusPlace> places = new Dictionary<string, CampusPlace>();
        }

        public static Result Build(Context ctx)
        {
            var result = new Result();

            // --- Config assets (created once, then edited in the Inspector) ---
            var timeConfig = GreyboxKit.LoadOrCreate<TimeConfig>($"{CoreDataDir}/TimeConfig.asset");
            var schedule = GreyboxKit.LoadOrCreate<ClassSchedule>($"{CoreDataDir}/ClassSchedule.asset");
            // Courses added after the asset was made (药理学实验, Fri afternoon) are appended once.
            if (schedule.sessions != null && System.Array.FindIndex(schedule.sessions, x => x.courseId == "pharmacology_lab") < 0)
            {
                var list = new List<ClassSession>(schedule.sessions)
                {
                    new ClassSession("pharmacology_lab", "course.pharmacology_lab", "lab", WeekdayMask.Friday, new ClockTime(14, 0), new ClockTime(16, 30)),
                };
                schedule.sessions = list.ToArray();
                EditorUtility.SetDirty(schedule);
            }
            var statsConfig = GreyboxKit.LoadOrCreate<StatsConfig>($"{CoreDataDir}/StatsConfig.asset");
            var localization = GreyboxKit.LoadOrCreate<LocalizationConfig>($"{CoreDataDir}/LocalizationConfig.asset");
            localization.tables = FindCsvTables();
            EditorUtility.SetDirty(localization);

            // --- Campus places ---
            var placesRoot = ctx.campusRoot;
            foreach (var spec in ctx.layout.buildings)
            {
                if (!ctx.buildingRoots.TryGetValue(spec.id, out var root))
                    continue;
                var entrance = new GameObject("Entrance").transform;
                entrance.SetParent(root, false);
                entrance.localPosition = new Vector3(0f, 0f, spec.size.y * 0.5f + 2f);
                Transform inside = null;
                var half = Vector2.zero;
                if (spec.enterable)
                {
                    inside = new GameObject("Inside").transform;
                    inside.SetParent(root, false);
                    inside.localPosition = Vector3.zero;
                    half = new Vector2(Mathf.Max(0.5f, spec.size.x * 0.5f - 2f), Mathf.Max(0.5f, spec.size.y * 0.5f - 2f));
                }
                var place = root.gameObject.AddComponent<CampusPlace>();
                place.Configure(spec.id, entrance, inside, spec.enterable, half);
                result.places[spec.id] = place;
            }
            if (ctx.gateRoot != null)
            {
                var gatePlace = ctx.gateRoot.gameObject.AddComponent<CampusPlace>();
                gatePlace.Configure("gate", ctx.gateRoot, null, false, Vector2.zero);
                result.places["gate"] = gatePlace;
            }
            result.directory = placesRoot.gameObject.AddComponent<CampusDirectory>();
            result.directory.Configure(result.places.Values.ToArray());

            // --- Game systems ---
            result.systems = new GameObject("Game Systems");
            result.clock = result.systems.AddComponent<GameClock>();
            GreyboxKit.SetRef(result.clock, "config", timeConfig);
            result.session = result.systems.AddComponent<GameSession>();
            GreyboxKit.SetRef(result.session, "clock", result.clock);
            GreyboxKit.SetRef(result.session, "schedule", schedule);
            GreyboxKit.SetRef(result.session, "statsConfig", statsConfig);
            GreyboxKit.SetRef(result.session, "localization", localization);
            GreyboxKit.SetRef(result.session, "campus", result.directory);
            GreyboxKit.SetRef(result.session, "player", ctx.player.transform);
            if (RenderSettings.sun != null)
            {
                var lighting = RenderSettings.sun.gameObject.AddComponent<DayLighting>();
                GreyboxKit.SetRef(lighting, "clock", result.clock);
                GreyboxKit.SetRef(lighting, "sun", RenderSettings.sun);
                var dayConfig = GreyboxKit.LoadOrCreate<DayLightingConfig>(GreyboxKit.Root + "/Data/Core/DayLightingConfig.asset");
                GreyboxKit.SetRef(lighting, "config", dayConfig);
                // Edit-mode ambient = the game's mid-morning trilight, so scene-view and screenshots match play mode
                // (the scene default was dim skybox ambient, which turned every shadow black in shots).
                const float previewT = 10f / 24f;
                TrilightProbe.Apply(dayConfig.ambientSky.Evaluate(previewT), dayConfig.ambientEquator.Evaluate(previewT), dayConfig.ambientGround.Evaluate(previewT));
                CampusRx.Editor.Art.SkyReflection.Build();
                CampusRx.Editor.Art.CloudShadowSetup.Setup();
                var lamps = ctx.campusRoot.GetComponentsInChildren<MeshRenderer>(true)
                    .Where(r => r.sharedMaterial != null && r.sharedMaterial.name == "M_Prop_LampGlow").ToArray();
                var so = new SerializedObject(lighting);
                var prop = so.FindProperty("lampRenderers");
                prop.arraySize = lamps.Length;
                for (int i = 0; i < lamps.Length; i++) prop.GetArrayElementAtIndex(i).objectReferenceValue = lamps[i];
                so.ApplyModifiedPropertiesWithoutUndo();
                // A few real point lights that follow the lamps nearest the player at night.
                var lampCols = ctx.campusRoot.GetComponentsInChildren<BoxCollider>(true).Where(c => c.name == "Lamp").ToArray();
                var pool = RenderSettings.sun.gameObject.AddComponent<LampLightPool>();
                GreyboxKit.SetRef(pool, "session", result.session);
                GreyboxKit.SetRef(pool, "lighting", lighting);
                var pso = new SerializedObject(pool);
                var lp = pso.FindProperty("lamps");
                lp.arraySize = lampCols.Length;
                for (int i = 0; i < lampCols.Length; i++)
                {
                    var c = lampCols[i].transform.position;
                    lp.GetArrayElementAtIndex(i).vector3Value = new Vector3(c.x, 3.1f, c.z);
                }
                pso.ApplyModifiedPropertiesWithoutUndo();
            }
            var dev = result.systems.AddComponent<DevHotkeys>();
            GreyboxKit.SetRef(dev, "session", result.session);

            // --- Player interaction ---
            result.interactor = ctx.player.AddComponent<PlayerInteractor>();
            GreyboxKit.SetRef(result.interactor, "settings", ctx.settings);
            GreyboxKit.SetRef(result.interactor, "inputActions", ctx.inputActions);
            GreyboxKit.SetRef(result.interactor, "session", result.session);
            GreyboxKit.SetRef(ctx.player.GetComponent<PlayerController>(), "session", result.session);

            AssetDatabase.SaveAssets();
            return result;
        }

        /// <summary>Bake the walkable NavMesh from physics colliders under the campus root (after all props are placed).</summary>
        public static void BakeNavMesh(Transform campusRoot)
        {
            var surface = campusRoot.gameObject.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Children;
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            surface.BuildNavMesh();
            if (surface.navMeshData == null)
            {
                Debug.LogError("[Campus Rx] NavMesh bake produced no data.");
                return;
            }
            AssetDatabase.DeleteAsset(NavMeshPath);
            AssetDatabase.CreateAsset(surface.navMeshData, NavMeshPath);
            EditorUtility.SetDirty(surface);
            var tri = NavMesh.CalculateTriangulation();
            Debug.Log($"[Campus Rx] NavMesh baked: {tri.vertices.Length} vertices, {tri.indices.Length / 3} triangles.");
        }

        static TextAsset[] FindCsvTables()
        {
            return AssetDatabase.FindAssets("t:TextAsset", new[] { LocalizationDir })
                .Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => p.EndsWith(".csv"))
                .OrderBy(p => p == $"{LocalizationDir}/core.csv" ? 0 : 1).ThenBy(p => p)
                .Select(AssetDatabase.LoadAssetAtPath<TextAsset>)
                .Where(t => t != null)
                .ToArray();
        }
    }
}
