using CampusRx.Core;
using CampusRx.Interactions;
using CampusRx.MiniGames;
using CampusRx.NPC;
using CampusRx.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;

namespace CampusRx.Editor.Campus
{
    /// <summary>
    /// Places Stage 2 content into the campus: save service, HUD, and the props the daily loop needs
    /// (dorm beds, classroom desks, lab benches, canteen counter). Runs before the NavMesh bake so props carve it.
    /// </summary>
    internal static class CampusStage2Content
    {
        static MiniGameRunner miniGames;
        static MiniGameDefinition classQuiz;
        static MiniGameDefinition labExperiment;
        static MiniGameDefinition dispensary;
        static MiniGameDefinition vocab;
        static MiniGameDefinition organic;
        static MiniGameDefinition drugSort;

        const string DataDir = GreyboxKit.Root + "/Data";

        public static void Build(CampusGameplayBuilder.Context ctx, CampusGameplayBuilder.Result systems)
        {
            var balance = GreyboxKit.LoadOrCreate<InteractionBalance>($"{DataDir}/Interactions/InteractionBalance.asset");
            var saveConfig = GreyboxKit.LoadOrCreate<SaveConfig>($"{DataDir}/Save/SaveConfig.asset");
            var hudStyle = GreyboxKit.LoadOrCreate<HudStyle>($"{DataDir}/UI/HudStyle.asset");
            var reminderConfig = GreyboxKit.LoadOrCreate<ClassReminderConfig>($"{DataDir}/UI/ClassReminderConfig.asset");
            var matProp = GreyboxKit.LoadOrCreateMaterial("M_Grey_Prop", new Color(0.62f, 0.50f, 0.38f));
            var matCounter = GreyboxKit.LoadOrCreateMaterial("M_Grey_Counter", new Color(0.85f, 0.85f, 0.82f));

            // --- Save ---
            var save = systems.systems.AddComponent<SaveService>();
            GreyboxKit.SetRef(save, "session", systems.session);
            GreyboxKit.SetRef(save, "config", saveConfig);

            // --- Mini games (quiz scene is built by Campus Rx/Mini Games/Build Class Quiz Scene) ---
            var runner = systems.systems.AddComponent<MiniGameRunner>();
            GreyboxKit.SetRef(runner, "session", systems.session);
            GreyboxKit.SetRef(runner, "inputActions", ctx.inputActions);
            classQuiz = UnityEditor.AssetDatabase.LoadAssetAtPath<MiniGameDefinition>($"{DataDir}/MiniGames/ClassQuiz/ClassQuiz.asset");
            labExperiment = UnityEditor.AssetDatabase.LoadAssetAtPath<MiniGameDefinition>(CampusRx.Editor.MiniGames.LabSceneBuilder.DefinitionPath);
            dispensary = UnityEditor.AssetDatabase.LoadAssetAtPath<MiniGameDefinition>(CampusRx.Editor.MiniGames.DispensarySceneBuilder.DefinitionPath);
            vocab = UnityEditor.AssetDatabase.LoadAssetAtPath<MiniGameDefinition>(CampusRx.Editor.MiniGames.VocabSceneBuilder.DefinitionPath);
            organic = UnityEditor.AssetDatabase.LoadAssetAtPath<MiniGameDefinition>(CampusRx.Editor.MiniGames.OrganicSceneBuilder.DefinitionPath);
            drugSort = UnityEditor.AssetDatabase.LoadAssetAtPath<MiniGameDefinition>(CampusRx.Editor.MiniGames.DrugSortSceneBuilder.DefinitionPath);
            if (drugSort == null)
                Debug.LogWarning("[Campus Rx] DrugSort.asset not found: run Campus Rx/Mini Games/Build Drug Sort Scene. 药理学 classes will use the quiz.");
            if (organic == null)
                Debug.LogWarning("[Campus Rx] Organic.asset not found: run Campus Rx/Mini Games/Build Organic Scene. 有机化学 classes will use the quiz.");
            if (vocab == null)
                Debug.LogWarning("[Campus Rx] Vocab.asset not found: run Campus Rx/Mini Games/Build Vocab Scene. 药学英语 classes will use the quiz.");
            if (dispensary == null)
                Debug.LogWarning("[Campus Rx] Dispensary.asset not found: run Campus Rx/Mini Games/Build Dispensary Scene. 中药学基础 classes will use the quiz.");
            miniGames = runner;
            if (labExperiment == null)
                Debug.LogWarning("[Campus Rx] LabExperiment.asset not found: run Campus Rx/Mini Games/Build Lab Scene. Lab classes will use the quiz.");
            if (classQuiz == null)
                Debug.LogWarning("[Campus Rx] ClassQuiz.asset not found: run Campus Rx/Mini Games/Build Class Quiz Scene first. Classes will run without the quiz.");

            // --- HUD ---
            var hud = new GameObject("HUD");
            var hudView = hud.AddComponent<HudView>();
            GreyboxKit.SetRef(hudView, "session", systems.session);
            GreyboxKit.SetRef(hudView, "interactor", systems.interactor);
            GreyboxKit.SetRef(hudView, "style", hudStyle);
            var reminder = hud.AddComponent<ClassReminder>();
            GreyboxKit.SetRef(reminder, "session", systems.session);
            GreyboxKit.SetRef(reminder, "config", reminderConfig);

            // --- NPCs (spawned at runtime by NpcSpawner on the baked NavMesh) ---
            BuildNpcs(systems);

            // --- Props ---
            foreach (var spec in ctx.layout.buildings)
            {
                if (!spec.enterable || !ctx.buildingRoots.TryGetValue(spec.id, out var root))
                    continue;
                float w = spec.size.x, d = spec.size.y;
                var props = new GameObject("Props").transform;
                props.SetParent(root, false);
                var ictx = new InteriorContext
                {
                    props = props, spec = spec, w = w, d = d,
                    storeyHeight = ctx.layout.floorHeight, wallThickness = ctx.layout.wallThickness,
                    balance = balance, save = save, session = systems.session, matProp = matProp, matCounter = matCounter,
                    meshes = ctx.meshes, playerDormId = ctx.layout.spawnBuildingId,
                };
                BuildingStyles.Interior(ictx);
            }
        }

        static void BuildNpcs(CampusGameplayBuilder.Result systems)
        {
            string typicalPath = $"{DataDir}/NPC/NpcRoutine_Typical.asset";
            string lazyPath = $"{DataDir}/NPC/NpcRoutine_Lazy.asset";
            bool lazyIsNew = AssetDatabase.LoadAssetAtPath<NpcRoutine>(lazyPath) == null;
            var typical = GreyboxKit.LoadOrCreate<NpcRoutine>(typicalPath);
            var lazy = GreyboxKit.LoadOrCreate<NpcRoutine>(lazyPath);
            if (lazyIsNew)
            {
                lazy.ApplyLazyPreset();
                EditorUtility.SetDirty(lazy);
            }
            string populationPath = $"{DataDir}/NPC/NpcPopulation.asset";
            bool populationIsNew = AssetDatabase.LoadAssetAtPath<NpcPopulation>(populationPath) == null;
            var population = GreyboxKit.LoadOrCreate<NpcPopulation>(populationPath);
            if (populationIsNew || population.routines == null || population.routines.Length == 0)
            {
                population.routines = new[]
                {
                    new NpcRoutineWeight { routine = typical, weight = 3f },
                    new NpcRoutineWeight { routine = lazy, weight = 1f },
                };
                EditorUtility.SetDirty(population);
            }
            AssetDatabase.SaveAssets();

            var npcs = new GameObject("NPCs");
            var spawner = npcs.AddComponent<NpcSpawner>();
            GreyboxKit.SetRef(spawner, "session", systems.session);
            GreyboxKit.SetRef(spawner, "population", population);
            GreyboxKit.SetRef(spawner, "bodyMaterial", GreyboxKit.LoadOrCreateMaterial("M_Grey_Npc", new Color(0.85f, 0.85f, 0.85f)));
            GreyboxKit.SetRef(spawner, "outfits", GreyboxKit.OutfitCatalog());
            GreyboxKit.SetRef(spawner, "characterMaterial", GreyboxKit.CharacterMaterial());
            GreyboxKit.SetRef(spawner, "talkConfig", GreyboxKit.LoadOrCreate<NpcTalkConfig>($"{DataDir}/NPC/NpcTalkConfig.asset"));

            // Let NPCs steer around the player (no carving: the player moves constantly).
            var obstacle = systems.session.Player.gameObject.AddComponent<NavMeshObstacle>();
            obstacle.shape = NavMeshObstacleShape.Capsule;
            obstacle.center = new Vector3(0f, 0.875f, 0f);
            obstacle.radius = 0.35f;
            obstacle.height = 1.75f;
            obstacle.carving = false;
        }

        // Building-local space: +Z is the door wall, origin is the ground-floor centre.

        internal static void AddSeat(GameObject desk, string placeId, InteractionBalance balance, SaveService save)
        {
            var seat = desk.AddComponent<ClassroomSeat>();
            GreyboxKit.SetRef(seat, "balance", balance);
            GreyboxKit.SetRef(seat, "saveService", save);
            SetString(seat, "placeId", placeId);
            GreyboxKit.SetRef(seat, "miniGames", miniGames);
            if (placeId == "lab" && labExperiment != null)
            {
                GreyboxKit.SetRef(seat, "classQuiz", labExperiment);
                var so = new UnityEditor.SerializedObject(seat);
                so.FindProperty("alwaysRunMiniGame").boolValue = true;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            else if (classQuiz != null)
            {
                GreyboxKit.SetRef(seat, "classQuiz", classQuiz);
                // 中药学基础 is the dispensing practice (抓药) every class; 药学英语 is the card match.
                var courseGames = new System.Collections.Generic.List<(string course, MiniGameDefinition game)>();
                if (dispensary != null) courseGames.Add(("tcm_basics", dispensary));
                if (vocab != null) courseGames.Add(("english", vocab));
                if (organic != null) courseGames.Add(("organic_chem", organic));
                if (drugSort != null) courseGames.Add(("pharmacology", drugSort)); // Fridays from week 2 are still the weekly test
                {
                    var so = new UnityEditor.SerializedObject(seat);
                    var games = so.FindProperty("courseGames");
                    games.arraySize = courseGames.Count;
                    for (int g = 0; g < courseGames.Count; g++)
                    {
                        var e = games.GetArrayElementAtIndex(g);
                        e.FindPropertyRelative("courseId").stringValue = courseGames[g].course;
                        e.FindPropertyRelative("game").objectReferenceValue = courseGames[g].game;
                        e.FindPropertyRelative("everyClass").boolValue = true;
                    }
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
            }
        }

        internal static void SetString(Object target, string field, string value)
        {
            var so = new UnityEditor.SerializedObject(target);
            so.FindProperty(field).stringValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        internal static void SetFloat(Object target, string field, float value)
        {
            var so = new UnityEditor.SerializedObject(target);
            so.FindProperty(field).floatValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
