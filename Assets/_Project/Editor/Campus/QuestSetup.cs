using CampusRx.Core;
using CampusRx.Phone;
using CampusRx.Quests;
using UnityEditor;
using UnityEngine;

namespace CampusRx.Editor.Campus
{
    /// <summary>
    /// Adds the side-quest system to the campus scene: QuestService on the systems object, the phone's 任务 app,
    /// and the first four quests as assets in Data/Quests/ (created once; edit them in the Inspector afterwards —
    /// rebuilding the campus never overwrites an existing quest asset).
    /// </summary>
    internal static class QuestSetup
    {
        const string Dir = GreyboxKit.Root + "/Data/Quests";
        const string ConfigPath = Dir + "/QuestConfig.asset";

        public static void Build(CampusGameplayBuilder.Context ctx, CampusGameplayBuilder.Result systems)
        {
            var phone = systems.systems.GetComponent<PhoneService>();
            var save = systems.systems.GetComponent<SaveService>();
            if (phone == null)
            {
                Debug.LogWarning("[Campus Rx] QuestSetup: no PhoneService in the scene; quests skipped.");
                return;
            }

            var config = GreyboxKit.LoadOrCreate<QuestConfig>(ConfigPath);
            config.markerMaterial = GreyboxKit.LoadOrCreateMaterial("M_Quest_Marker", new Color(1f, 0.78f, 0.2f));
            config.mainMarkerMaterial = GreyboxKit.LoadOrCreateMaterial("M_Quest_MarkerMain", new Color(0.86f, 0.24f, 0.18f));
            foreach (var (m, glow) in new[] { (config.markerMaterial, new Color(0.9f, 0.6f, 0.1f)), (config.mainMarkerMaterial, new Color(0.9f, 0.18f, 0.1f)) })
            {
                // A soft glow so the markers read from across the campus and at night.
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", glow);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                EditorUtility.SetDirty(m);
            }
            config.quests = new[]
            {
                Seed("Quest_Meal", q =>
                {
                    q.id = "meal"; Text(q, "meal");
                    q.phoneThread = PhoneThreads.Dorm; q.senderKey = "phone.sender.roommate2";
                    q.offerDay = 0; q.offerAt = new ClockTime(11, 40);
                    q.steps = new[]
                    {
                        Place("quest.meal.step1", "canteen_1", "quest.prompt.buy_meal", "quest.meal.got"),
                        Place("quest.meal.step2", "dorm_a", "quest.prompt.hand_meal", null),
                    };
                    q.reward = new QuestReward { money = 15, mood = 3, favor = 3 };
                }),
                Seed("Quest_Cats", q =>
                {
                    q.id = "cats"; Text(q, "cats");
                    q.phoneThread = PhoneThreads.Class; q.senderKey = "quest.sender.photo_club";
                    q.offerDay = 0; q.offerAt = new ClockTime(9, 30);
                    q.steps = new[] { new QuestStep { kind = QuestStepKind.Event, objectiveKey = "quest.cats.step1", eventId = "cat.pet", count = 3 } };
                    q.reward = new QuestReward { money = 20, mood = 5 };
                }),
                Seed("Quest_Book", q =>
                {
                    q.id = "book"; Text(q, "book");
                    q.phoneThread = PhoneThreads.Class; q.senderKey = "phone.sender.monitor";
                    q.offerDay = 0; q.offerAt = new ClockTime(15, 0);
                    q.steps = new[]
                    {
                        Place("quest.book.step1", "library", "quest.prompt.find_book", "quest.book.got"),
                        Place("quest.book.step2", "teaching", "quest.prompt.give_book", null),
                    };
                    q.reward = new QuestReward { mood = 2, favor = 2 };
                }),
                Seed("Quest_Senior", q =>
                {
                    q.id = "senior"; Text(q, "senior");
                    q.phoneThread = PhoneThreads.Class; q.senderKey = "quest.sender.senior";
                    q.offerDay = 1; q.offerAt = new ClockTime(10, 0);
                    q.steps = new[]
                    {
                        Place("quest.senior.step1", "lab", "quest.prompt.get_kit", "quest.senior.got"),
                        Place("quest.senior.step2", "library", "quest.prompt.give_kit", null),
                    };
                    q.reward = new QuestReward { money = 15, mood = 3, favor = 3 };
                }),
                Seed("Quest_Club", q =>
                {
                    q.id = "club"; Text(q, "club");
                    q.phoneThread = PhoneThreads.Class; q.senderKey = "quest.sender.band";
                    q.offerDay = 0; q.offerAt = new ClockTime(17, 30);
                    q.steps = new[] { new QuestStep { kind = QuestStepKind.Event, objectiveKey = "quest.club.step1", eventId = "club.band.perform", count = 1 } };
                    q.reward = new QuestReward { mood = 6, favor = 2 };
                }),
                Seed("Quest_Run", q =>
                {
                    q.id = "run"; Text(q, "run");
                    q.phoneThread = PhoneThreads.Dorm; q.senderKey = "phone.sender.roommate3";
                    q.offerDay = 1; q.offerAt = new ClockTime(17, 0);
                    q.steps = new[]
                    {
                        Place("quest.run.step1", "sports_ground", "quest.prompt.run", "quest.run.done"),
                        Place("quest.run.step2", "dorm_a", "quest.prompt.back_from_run", null),
                    };
                    q.reward = new QuestReward { energy = -10, mood = 8, favor = 3 };
                }),
                Seed("Quest_Thief", q =>
                {
                    q.id = "thief"; Text(q, "thief");
                    q.phoneThread = PhoneThreads.Dorm; q.senderKey = "phone.sender.roommate1";
                    q.offerDay = 1; q.offerAt = new ClockTime(13, 0);
                    q.steps = new[]
                    {
                        Place("quest.thief.step1", "gate", "quest.prompt.cctv", "quest.thief.clue"),
                        new QuestStep { kind = QuestStepKind.Event, objectiveKey = "quest.thief.step2", eventId = "thief.photo", count = 1 },
                        Place("quest.thief.step3", "gate", "quest.prompt.give_photo", null),
                    };
                    q.reward = new QuestReward { money = 30, mood = 5, favor = 5 };
                }),
                Seed("Quest_English", q =>
                {
                    q.id = "english"; Text(q, "english");
                    q.phoneThread = PhoneThreads.Dorm; q.senderKey = "phone.sender.roommate1";
                    q.offerDay = 1; q.offerAt = new ClockTime(21, 0);
                    q.steps = new[]
                    {
                        new QuestStep { kind = QuestStepKind.Event, objectiveKey = "quest.english.step1", eventId = "class.course.english", count = 1 },
                        Place("quest.english.step2", "dorm_a", "quest.prompt.teach_english", null),
                    };
                    q.reward = new QuestReward { mood = 3, favor = 4 };
                }),
                Seed("Quest_Movie", q =>
                {
                    q.id = "movie"; Text(q, "movie");
                    q.phoneThread = PhoneThreads.Dorm; q.senderKey = "phone.sender.roommate2";
                    q.offerDay = 3; q.offerAt = new ClockTime(20, 0);
                    q.steps = new[] { new QuestStep { kind = QuestStepKind.Event, objectiveKey = "quest.movie.step1", eventId = "weekend.movie", count = 1 } };
                    q.reward = new QuestReward { mood = 5, favor = 3 };
                }),
                Seed("Quest_Market", q =>
                {
                    q.id = "market"; Text(q, "market");
                    q.phoneThread = PhoneThreads.Class; q.senderKey = "phone.sender.monitor";
                    q.offerDay = 4; q.offerAt = new ClockTime(12, 0);
                    q.steps = new[]
                    {
                        new QuestStep { kind = QuestStepKind.Event, objectiveKey = "quest.market.step1", eventId = "weekend.market", count = 1 },
                        Place("quest.market.step2", "teaching", "quest.prompt.give_textbook", "quest.market.given"),
                    };
                    q.reward = new QuestReward { money = 20, mood = 2, favor = 3 };
                }),
                Seed("Quest_Milktea", q =>
                {
                    q.id = "milktea"; Text(q, "milktea");
                    q.phoneThread = PhoneThreads.Dorm; q.senderKey = "phone.sender.roommate2";
                    q.offerDay = 2; q.offerAt = new ClockTime(14, 30);
                    q.steps = new[]
                    {
                        new QuestStep { kind = QuestStepKind.Event, objectiveKey = "quest.milktea.step1", eventId = "shop.buy.snack_milktea", count = 1 },
                        Place("quest.milktea.step2", "dorm_a", "quest.prompt.hand_milktea", null),
                    };
                    q.reward = new QuestReward { money = 20, mood = 2, favor = 3 };
                }),
                Seed("Quest_Notes", q =>
                {
                    q.id = "notes"; Text(q, "notes");
                    q.phoneThread = PhoneThreads.Class; q.senderKey = "quest.sender.xueba";
                    q.offerDay = 2; q.offerAt = new ClockTime(19, 0);
                    q.steps = new[]
                    {
                        new QuestStep { kind = QuestStepKind.Event, objectiveKey = "quest.notes.step1", eventId = "library.study", count = 2 },
                        Place("quest.notes.step2", "teaching", "quest.prompt.swap_notes", "quest.notes.got"),
                    };
                    q.reward = new QuestReward { credits = 1, mood = 4, favor = 2 };
                }),
                Seed("Quest_Birthday", q =>
                {
                    q.id = "birthday"; Text(q, "birthday");
                    q.phoneThread = PhoneThreads.Dorm; q.senderKey = "phone.sender.roommate3";
                    q.offerDay = 4; q.offerAt = new ClockTime(18, 0);
                    q.steps = new[]
                    {
                        Place("quest.birthday.step1", "canteen_2", "quest.prompt.get_cake", "quest.birthday.got"),
                        Place("quest.birthday.step2", "dorm_a", "quest.prompt.sing", null),
                    };
                    q.reward = new QuestReward { mood = 8, favor = 5 };
                }),
                // ---- 主线「百草笺」(main story, auto-accepted; each chapter waits for the previous one) ----
                Seed("Quest_Main1", q =>
                {
                    q.id = "main_1"; Text(q, "main1"); q.mainStory = true;
                    q.phoneThread = PhoneThreads.Counselor; q.senderKey = "phone.sender.counselor";
                    q.offerDay = 0; q.offerAt = new ClockTime(7, 5);
                    q.steps = new[]
                    {
                        new QuestStep { kind = QuestStepKind.Event, objectiveKey = "quest.main1.step1", eventId = "roommate.chat", count = 1 },
                        new QuestStep { kind = QuestStepKind.Event, objectiveKey = "quest.main1.step2", eventId = "class.attend", count = 1 },
                        Place("quest.main1.step3", "museum", "quest.prompt.main1_visit", "quest.main1.visited"),
                    };
                    q.reward = new QuestReward { credits = 1, mood = 5 };
                }),
                Seed("Quest_Main2", q =>
                {
                    q.id = "main_2"; Text(q, "main2"); q.mainStory = true; q.requiresQuestId = "main_1";
                    q.phoneThread = PhoneThreads.Curator; q.senderKey = "phone.sender.curator";
                    q.offerDay = 1; q.offerAt = new ClockTime(9, 0);
                    q.steps = new[] { new QuestStep { kind = QuestStepKind.Collect, objectiveKey = "quest.main2.step1", eventId = "pages", count = 4 } };
                    q.reward = new QuestReward { money = 20, mood = 4 };
                }),
                Seed("Quest_Main3", q =>
                {
                    q.id = "main_3"; Text(q, "main3"); q.mainStory = true; q.requiresQuestId = "main_2";
                    q.phoneThread = PhoneThreads.Curator; q.senderKey = "phone.sender.curator";
                    q.offerDay = 2; q.offerAt = new ClockTime(9, 0);
                    q.steps = new[]
                    {
                        new QuestStep { kind = QuestStepKind.Event, objectiveKey = "quest.main3.step1", eventId = "library.study", count = 1 },
                        Place("quest.main3.step2", "library", "quest.prompt.main3_archive", "quest.main3.archive"),
                        new QuestStep { kind = QuestStepKind.Collect, objectiveKey = "quest.main3.step3", eventId = "pages", count = 8 },
                    };
                    q.reward = new QuestReward { credits = 1, money = 30, mood = 5 };
                }),
                Seed("Quest_Main4", q =>
                {
                    q.id = "main_4"; Text(q, "main4"); q.mainStory = true; q.requiresQuestId = "main_3";
                    q.phoneThread = PhoneThreads.Curator; q.senderKey = "phone.sender.curator";
                    q.offerDay = 3; q.offerAt = new ClockTime(8, 0);
                    q.steps = new[]
                    {
                        new QuestStep { kind = QuestStepKind.Event, objectiveKey = "quest.main4.step1", eventId = "class.attend.lab", count = 1 },
                        Place("quest.main4.step2", "museum", "quest.prompt.main4_hand", "quest.main4.handed"),
                    };
                    q.reward = new QuestReward { credits = 1, mood = 5, favor = 3 };
                }),
                Seed("Quest_Main5", q =>
                {
                    q.id = "main_5"; Text(q, "main5"); q.mainStory = true; q.requiresQuestId = "main_4";
                    q.phoneThread = PhoneThreads.Curator; q.senderKey = "phone.sender.curator";
                    q.offerDay = 4; q.offerAt = new ClockTime(9, 0);
                    q.steps = new[]
                    {
                        new QuestStep { kind = QuestStepKind.Event, objectiveKey = "quest.main5.step1", eventId = "club.perform", count = 1 },
                        Place("quest.main5.step2", "library", "quest.prompt.main5_party", "quest.main5.party"),
                    };
                    q.reward = new QuestReward { credits = 2, money = 100, mood = 15, favor = 5 };
                }),

            };
            EditorUtility.SetDirty(config);

            var service = systems.systems.AddComponent<QuestService>();
            service.Configure(systems.session, phone, save, config);
            var collectibles = systems.systems.GetComponent<CampusRx.Exploration.CollectibleService>();
            if (collectibles != null) service.SetCollectibles(collectibles);
            EditorUtility.SetDirty(service);

            // 抓偷外卖的人: the suspect loiters near the delivery rack during the quest's photo step.
            var rack = GameObject.Find("外卖架");
            if (rack != null)
            {
                var thiefConfig = GreyboxKit.LoadOrCreate<CampusRx.Errands.ThiefConfig>(GreyboxKit.Root + "/Data/Errands/ThiefConfig.asset");
                var thief = GreyboxKit.PlaceCharacter(rack.transform.parent, "Delivery_Thief", Vector3.zero, 0f, "delivery_thief");
                thief.transform.position = rack.transform.TransformPoint(new Vector3(-6f, 0f, 4f));
                var agent = thief.AddComponent<UnityEngine.AI.NavMeshAgent>();
                agent.radius = 0.3f; agent.height = 1.6f; agent.angularSpeed = 420f; agent.acceleration = 10f;
                agent.stoppingDistance = 0.3f; agent.avoidancePriority = 60;
                var dt = thief.AddComponent<CampusRx.Errands.DeliveryThief>();
                dt.Configure(systems.session, service, thiefConfig, rack.transform, thief.transform);
                EditorUtility.SetDirty(dt);
            }

            var view = Object.FindFirstObjectByType<PhoneView>(FindObjectsInactive.Include);
            if (view != null)
            {
                view.SetQuestService(service);
                EditorUtility.SetDirty(view);
            }
            AssetDatabase.SaveAssets();
        }

        static QuestDefinition Seed(string file, System.Action<QuestDefinition> fill)
        {
            string path = $"{Dir}/{file}.asset";
            var existing = AssetDatabase.LoadAssetAtPath<QuestDefinition>(path);
            if (existing != null) return existing;
            var q = ScriptableObject.CreateInstance<QuestDefinition>();
            fill(q);
            System.IO.Directory.CreateDirectory(Dir);
            AssetDatabase.CreateAsset(q, path);
            return q;
        }

        static void Text(QuestDefinition q, string key)
        {
            q.titleKey = $"quest.{key}.title";
            q.descriptionKey = $"quest.{key}.desc";
            q.offerTextKey = $"quest.{key}.offer";
            q.thanksTextKey = $"quest.{key}.thanks";
        }

        static QuestStep Place(string objective, string placeId, string prompt, string doneToast) => new QuestStep
        {
            kind = QuestStepKind.InteractAtPlace,
            objectiveKey = objective,
            placeId = placeId,
            promptKey = prompt,
            doneToastKey = doneToast,
        };
    }
}
