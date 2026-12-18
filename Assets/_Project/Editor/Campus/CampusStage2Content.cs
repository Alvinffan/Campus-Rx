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
            miniGames = runner;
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
                switch (spec.kind)
                {
                    case BuildingKind.Dorm:
                        BuildDormRoom(props, spec, w, d, ctx.layout.floorHeight, ctx.layout.wallThickness, balance, save, systems.session);
                        break;
                    case BuildingKind.Teaching:
                        BuildClassroom(props, spec.id, w, d, balance, save, matProp);
                        break;
                    case BuildingKind.Lab:
                        BuildLab(props, spec.id, w, d, balance, save, matCounter);
                        break;
                    case BuildingKind.Canteen:
                        BuildCanteen(props, w, d, balance, matCounter, matProp);
                        break;
                }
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

        static void BuildDormRoom(Transform props, BuildingSpec spec, float w, float d, float storeyHeight, float wallThickness,
            InteractionBalance balance, SaveService save, GameSession session)
        {
            var room = DormRoomBuilder.Build(props, w, d, storeyHeight, wallThickness, DormRoomBuilder.LoadMats());
            var ladder = room.ladder;
            var wake = room.wakePoint;
            RoommateSetup.Build(props, room.roommateSpots, balance, session);
            if (room.wardrobe != null)
            {
                // The view is attached later by WardrobeSetup (it needs the player and input actions).
                var wardrobe = room.wardrobe.AddComponent<CampusRx.Characters.Wardrobe>();
                GreyboxKit.SetRef(wardrobe, "interactionPoint", room.wardrobePoint);
            }
            var component = ladder.AddComponent<Bed>();
            GreyboxKit.SetRef(component, "balance", balance);
            GreyboxKit.SetRef(component, "saveService", save);
            GreyboxKit.SetRef(component, "wakePoint", wake);
            SetString(component, "placeId", spec.id);
            SetFloat(component, "wakeYaw", spec.yaw); // wake up facing the door
        }

        static void BuildClassroom(Transform props, string placeId, float w, float d, InteractionBalance balance,
            SaveService save, Material matProp)
        {
            var wood = GreyboxKit.LoadOrCreateMaterial("M_Class_DeskTop", new Color(0.79f, 0.64f, 0.48f));
            var woodDark = GreyboxKit.LoadOrCreateMaterial("M_Class_DeskFront", new Color(0.66f, 0.51f, 0.37f));
            var chair = GreyboxKit.LoadOrCreateMaterial("M_Class_Chair", new Color(0.44f, 0.51f, 0.57f));
            var metal = GreyboxKit.LoadOrCreateMaterial("M_Prop_Metal", new Color(0.25f, 0.27f, 0.28f));
            var board = GreyboxKit.LoadOrCreateMaterial("M_Class_Blackboard", new Color(0.24f, 0.34f, 0.29f));
            var frame = GreyboxKit.LoadOrCreateMaterial("M_Class_BoardFrame", new Color(0.54f, 0.46f, 0.38f));
            GreyboxKit.LocalBlock(props, "Lectern", new Vector3(0f, 0.55f, -d * 0.5f + 2.2f), new Vector3(1.6f, 1.1f, 0.7f), matProp);
            GreyboxKit.LocalBlock(props, "Lectern_Top", new Vector3(0f, 1.12f, -d * 0.5f + 2.2f), new Vector3(1.7f, 0.05f, 0.78f), wood, collider: false);
            GreyboxKit.LocalBlock(props, "Blackboard_Frame", new Vector3(0f, 1.8f, -d * 0.5f + 0.33f), new Vector3(8.2f, 1.8f, 0.08f), frame, collider: false);
            GreyboxKit.LocalBlock(props, "Blackboard", new Vector3(0f, 1.8f, -d * 0.5f + 0.37f), new Vector3(8f, 1.6f, 0.04f), board, collider: false);
            GreyboxKit.PlaceCharacter(props, "Teacher_Pharma", new Vector3(0.4f, 0f, -d * 0.5f + 1.35f), 0f, "teacher_pharma");
            for (int row = 0; row < 2; row++)
                for (int col = 0; col < 4; col++)
                {
                    var c = new Vector3(-6f + col * 4f, 0f, -2f + row * 3.5f);
                    // Invisible interaction/collision volume; the visible desk is built from parts around it.
                    var desk = GreyboxKit.LocalBlock(props, $"Desk_{row}_{col}", c + Vector3.up * 0.38f, new Vector3(1.4f, 0.75f, 0.6f), wood);
                    desk.GetComponent<Renderer>().enabled = false;
                    AddSeat(desk, placeId, balance, save);
                    GreyboxKit.LocalBlock(props, $"Desk_{row}_{col}_Top", c + new Vector3(0f, 0.74f, 0f), new Vector3(1.4f, 0.04f, 0.6f), wood, collider: false);
                    GreyboxKit.LocalBlock(props, $"Desk_{row}_{col}_Front", c + new Vector3(0f, 0.55f, -0.27f), new Vector3(1.4f, 0.34f, 0.04f), woodDark, collider: false);
                    GreyboxKit.LocalBlock(props, $"Desk_{row}_{col}_Shelf", c + new Vector3(0f, 0.5f, 0f), new Vector3(1.36f, 0.03f, 0.5f), woodDark, collider: false);
                    foreach (float x in new[] { -0.66f, 0.66f })
                        GreyboxKit.LocalBlock(props, $"Desk_{row}_{col}_Leg", c + new Vector3(x, 0.36f, 0f), new Vector3(0.05f, 0.72f, 0.55f), metal, collider: false);
                    // Bench seat with a blue-grey back, behind the desk (students face -z, the blackboard).
                    GreyboxKit.LocalBlock(props, $"Desk_{row}_{col}_Seat", c + new Vector3(0f, 0.44f, 0.6f), new Vector3(1.3f, 0.04f, 0.36f), chair, collider: false);
                    GreyboxKit.LocalBlock(props, $"Desk_{row}_{col}_Back", c + new Vector3(0f, 0.72f, 0.78f), new Vector3(1.3f, 0.4f, 0.04f), chair, collider: false);
                    foreach (float x in new[] { -0.6f, 0.6f })
                        GreyboxKit.LocalBlock(props, $"Desk_{row}_{col}_SeatLeg", c + new Vector3(x, 0.22f, 0.65f), new Vector3(0.04f, 0.44f, 0.3f), metal, collider: false);
                }
        }

        static void BuildLab(Transform props, string placeId, float w, float d, InteractionBalance balance,
            SaveService save, Material matCounter)
        {
            for (int i = 0; i < 2; i++)
            {
                var bench = GreyboxKit.LocalBlock(props, $"LabBench_{i}", new Vector3(-4f + i * 8f, 0.45f, 0f), new Vector3(3.5f, 0.9f, 1.2f), matCounter);
                AddSeat(bench, placeId, balance, save);
            }
            GreyboxKit.LocalBlock(props, "FumeHood", new Vector3(0f, 1.1f, -d * 0.5f + 1.2f), new Vector3(3f, 2.2f, 1.2f), matCounter);
            GreyboxKit.PlaceCharacter(props, "Teacher_Lab", new Vector3(2.4f, 0f, -d * 0.5f + 2.2f), 0f, "teacher_lab");
            GreyboxKit.PlaceCharacter(props, "Lab_Partner", new Vector3(4f, 0f, 1.1f), 180f, "lab_partner");
        }

        static void BuildCanteen(Transform props, float w, float d, InteractionBalance balance, Material matCounter, Material matProp)
        {
            var counter = GreyboxKit.LocalBlock(props, "Counter", new Vector3(0f, 0.5f, -d * 0.5f + 2.5f), new Vector3(10f, 1f, 1f), matCounter);
            var point = new GameObject("OrderPoint").transform;
            point.SetParent(props, false);
            point.localPosition = new Vector3(0f, 0f, -d * 0.5f + 3.4f);
            var component = counter.AddComponent<CanteenCounter>();
            GreyboxKit.SetRef(component, "balance", balance);
            GreyboxKit.SetRef(component, "interactionPoint", point);
            for (int i = 0; i < 3; i++)
                GreyboxKit.LocalBlock(props, $"Table_{i}", new Vector3(-8f + i * 8f, 0.38f, 3f), new Vector3(3f, 0.75f, 1.2f), matProp);
        }

        static void AddSeat(GameObject desk, string placeId, InteractionBalance balance, SaveService save)
        {
            var seat = desk.AddComponent<ClassroomSeat>();
            GreyboxKit.SetRef(seat, "balance", balance);
            GreyboxKit.SetRef(seat, "saveService", save);
            SetString(seat, "placeId", placeId);
            GreyboxKit.SetRef(seat, "miniGames", miniGames);
            if (classQuiz != null)
                GreyboxKit.SetRef(seat, "classQuiz", classQuiz);
        }

        static void SetString(Object target, string field, string value)
        {
            var so = new UnityEditor.SerializedObject(target);
            so.FindProperty(field).stringValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void SetFloat(Object target, string field, float value)
        {
            var so = new UnityEditor.SerializedObject(target);
            so.FindProperty(field).floatValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
