using System.Collections.Generic;
using CampusRx.Achievements;
using UnityEditor;
using UnityEngine;

namespace CampusRx.Editor.Campus
{
    /// <summary>成就: default list (new ids from code are appended), the service, and the phone's 成就 app.</summary>
    internal static class AchievementSetup
    {
        const string ConfigPath = GreyboxKit.Root + "/Data/Achievements/AchievementConfig.asset";

        public static void Build(CampusGameplayBuilder.Result systems)
        {
            var config = GreyboxKit.LoadOrCreate<AchievementConfig>(ConfigPath);
            var defaults = new[]
            {
                A("first_class", "class.attend", 1, 0, 2f),
                A("class_10", "class.attend", 10, 30, 5f),
                A("cat_lover", "cat.pet", 5, 0, 4f),
                A("canteen_regular", "canteen.eat", 15, 20, 3f),
                A("dark_survivor", "canteen.dark", 1, 0, 3f),
                A("caught_cutting", "canteen.cut_caught", 1, 0, 0f, secret: true),
                A("bookworm", "library.study", 5, 0, 5f),
                A("work_study", "library.job", 3, 20, 2f),
                A("shopaholic", "shop.buy", 8, 0, 3f),
                A("rider", "bike.ride", 1, 0, 2f),
                A("on_stage", "club.band.perform", 1, 0, 5f),
                A("voice_actor", "club.dub.perform", 1, 0, 5f),
                A("helpful", "quest.completed", 3, 30, 4f),
                A("detective", "thief.photo", 1, 0, 3f, secret: true),
                A("tidy", "dorm.trash", 10, 0, 3f),
                A("exam_ace", "exam.ace", 1, 20, 5f),
                A("exam_regular", "exam.taken", 4, 0, 4f),
                A("parcel_regular", "parcel.pickup", 5, 0, 4f),
                A("night_owl", "dorm.curfew", 1, 0, 0f, secret: true),
                A("swan_friend", "swan.feed", 5, 0, 5f),
                A("museum_buff", "museum.visit", 8, 0, 4f),
                A("bookworm_job", "library.job", 3, 20, 3f),
                A("herbalist", "collect.herbs.complete", 1, 0, 5f),
                A("explorer", "collect.spots.complete", 1, 0, 5f),
                A("aerial", "collect.aerial.complete", 1, 0, 5f),
                A("drill_done", "drill.graduate", 1, 0, 3f),
                A("drill_honor", "drill.honor", 1, 50, 5f),
                A("midterm_a", "exam.midterm.a", 1, 40, 5f),
                A("all_nighter", "midterm.allnighter", 3, 0, 2f, secret: true),
                A("cherry", "collect.cherry.complete", 1, 0, 5f),
                A("recipe_home", "quest.completed.main_5", 1, 0, 8f),
                A("popular", "rep.friendly", 3, 30, 6f),
                A("movie_night", "weekend.movie", 1, 0, 3f),
                A("bargain_hunter", "weekend.market", 3, 0, 4f),
                A("final_a", "exam.final.a", 1, 0, 5f),
                A("gala_star", "gala.first_prize", 1, 0, 6f),
                A("graduate", "graduated", 1, 0, 10f),
                A("semester_done", "exam.final", 1, 30, 4f),
                A("caught_cheating", "exam.cheat_caught", 1, 0, 0f, secret: true),
                A("sprinter", "sports.gold", 1, 50, 8f),
                A("medalist", "sports.medal", 1, 0, 5f),
                A("club_fair", "recruit.flyer", 8, 30, 5f),
                A("club_regular", "club.activity", 6, 0, 6f),
                A("home_for_new_year", "break.winter", 1, 0, 5f),
                A("grad_school", "career.admit", 1, 100, 10f),
                A("dream_job", "career.offer_good", 1, 100, 8f),
                A("sunrunner", "sunrun.pass", 1, 0, 5f),
                A("cet4", "cet.pass4", 1, 0, 8f),
                A("cet6", "cet.pass6", 1, 100, 8f),
                A("night_talk", "night.talk", 5, 0, 6f),
                A("melon_eater", "confession.watch", 3, 0, 5f),
                A("first_snow", "snow.play", 1, 0, 5f),
                A("auntie_fav", "canteen.extra", 3, 0, 4f),
                A("course_rush", "course.rush.good", 1, 0, 4f),
                A("fitness_good", "fitness.good", 1, 0, 4f),
                A("outage_hero", "outage.good", 3, 0, 4f),
                A("tasting_brave", "tasting.good", 3, 0, 4f),
                A("inspect_escape", "inspect.good", 3, 0, 4f),
                A("kitten_names", "kitten.named", 1, 0, 4f),
            };
            var list = new List<Achievement>(config.achievements ?? new Achievement[0]);
            foreach (var d in defaults)
                if (list.TrueForAll(x => x == null || x.id != d.id)) list.Add(d);
            if (config.achievements == null || list.Count != config.achievements.Length)
            {
                config.achievements = list.ToArray();
                EditorUtility.SetDirty(config);
                AssetDatabase.SaveAssets();
            }
            var service = systems.systems.AddComponent<AchievementService>();
            service.Configure(systems.session, config, systems.systems.GetComponent<CampusRx.Core.SaveService>());
            EditorUtility.SetDirty(service);
            var phoneView = Object.FindAnyObjectByType<CampusRx.Phone.PhoneView>();
            if (phoneView != null) { GreyboxKit.SetRef(phoneView, "achievements", service); EditorUtility.SetDirty(phoneView); }
        }

        static Achievement A(string id, string eventId, int count, int money, float mood, bool secret = false) => new Achievement
        {
            id = id, titleKey = "achievement." + id, descriptionKey = "achievement." + id + ".desc", eventId = eventId,
            count = count, rewardMoney = money, rewardMood = mood, secret = secret,
        };
    }
}
