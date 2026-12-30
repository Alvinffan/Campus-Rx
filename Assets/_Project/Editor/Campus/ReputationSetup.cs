using System.Collections.Generic;
using CampusRx.Social;
using UnityEditor;
using UnityEngine;

namespace CampusRx.Editor.Campus
{
    /// <summary>校园人缘: default circles and event rules (new ids from code are appended), the service, its phone app and perks.</summary>
    internal static class ReputationSetup
    {
        const string ConfigPath = GreyboxKit.Root + "/Data/Social/ReputationConfig.asset";

        public static void Build(CampusGameplayBuilder.Result systems)
        {
            var config = GreyboxKit.LoadOrCreate<ReputationConfig>(ConfigPath);
            bool dirty = false;

            var groups = new List<RepGroup>(config.groups ?? new RepGroup[0]);
            foreach (var id in new[] { "scholars", "athletes", "artists", "dorm", "staff" })
                if (groups.TrueForAll(g => g == null || g.id != id))
                {
                    groups.Add(new RepGroup { id = id, nameKey = "rep.group." + id, likesKey = "rep.likes." + id, perkKey = "rep.perk." + id, start = 50 });
                    dirty = true;
                }

            var rules = new List<RepRule>(config.rules ?? new RepRule[0]);
            foreach (var r in DefaultRules())
                if (rules.TrueForAll(x => x == null || x.eventId != r.eventId || x.groupId != r.groupId)) { rules.Add(r); dirty = true; }

            if (dirty)
            {
                config.groups = groups.ToArray();
                config.rules = rules.ToArray();
                EditorUtility.SetDirty(config);
                AssetDatabase.SaveAssets();
            }

            var save = systems.systems.GetComponent<CampusRx.Core.SaveService>();
            var service = systems.systems.GetComponent<ReputationService>() ?? systems.systems.AddComponent<ReputationService>();
            service.Configure(systems.session, config, save);
            EditorUtility.SetDirty(service);

            Wire(Object.FindAnyObjectByType<CampusRx.Phone.PhoneView>(), service);
            Wire(Object.FindAnyObjectByType<CampusRx.Exams.WeeklyTest>(), service);
            Wire(Object.FindAnyObjectByType<CampusRx.Interactions.RollCallService>(), service);
            Wire(Object.FindAnyObjectByType<CampusRx.NPC.NpcSpawner>(), service);
        }

        static void Wire(Object target, ReputationService service)
        {
            if (target == null) { Debug.LogWarning("ReputationSetup: a target is missing"); return; }
            GreyboxKit.SetRef(target, "reputation", service);
            EditorUtility.SetDirty(target);
        }

        static RepRule R(string e, string g, int d, int max = 0) => new RepRule { eventId = e, groupId = g, delta = d, maxPerDay = max };

        static IEnumerable<RepRule> DefaultRules() => new[]
        {
            R("library.study", "scholars", 3, 2),
            R("class.attend", "scholars", 1, 3),
            R("class.attend", "staff", 2, 3),
            R("exam.taken", "scholars", 1),
            R("exam.ace", "scholars", 6),
            R("exam.ace", "staff", 4),
            R("exam.final.a", "scholars", 10),
            R("exam.final.a", "staff", 6),
            R("exam.final.b", "scholars", 5),
            R("exam.final.f", "staff", -6),
            R("exam.cheat_caught", "staff", -20),
            R("exam.cheat_caught", "scholars", -8),
            R("final.cheat_refused", "scholars", 2),
            R("final.cheat_taken", "dorm", 2),
            R("final.missed", "staff", -8),
            R("gala.perform", "artists", 8),
            R("gala.first_prize", "artists", 6),
            R("gala.watch", "artists", 3),
            R("museum.visit", "scholars", 1, 2),
            R("collect.herbs", "scholars", 1, 3),
            R("class.skip", "staff", -6),
            R("rollcall.caught", "staff", -4),
            R("library.job", "staff", 2),
            R("thief.photo", "staff", 8),
            R("dorm.curfew", "staff", -5),
            R("dorm.curfew", "dorm", -3),
            R("quest.completed.run", "athletes", 8),
            R("bike.ride", "athletes", 1, 2),
            R("club.perform", "artists", 4, 2),
            R("club.band.join", "artists", 5),
            R("club.dub.join", "artists", 5),
            R("swan.watch", "artists", 1, 1),
            R("collect.spots", "artists", 2),
            R("collect.aerial", "artists", 2),
            R("drill.attend", "athletes", 2),
            R("drill.attend", "staff", 1),
            R("drill.skip", "staff", -4),
            R("drill.honor", "athletes", 6),
            R("exam.midterm.a", "scholars", 6),
            R("exam.midterm.a", "staff", 3),
            R("midterm.allnighter", "dorm", -1),
            R("fee.material.paid", "staff", 1),
            R("sports.race", "athletes", 4),
            R("sports.medal", "athletes", 5),
            R("sports.gold", "athletes", 5),
            R("sports.gold", "staff", 2),
            R("sports.watch", "athletes", 2, 2),
            R("club.photo.activity", "artists", 2),
            R("club.anime.activity", "artists", 2),
            R("club.tcm.activity", "scholars", 2),
            R("club.debate.activity", "scholars", 2),
            R("club.volunteer.activity", "staff", 2),
            R("club.skate.activity", "athletes", 2),
            R("recruit.join", "artists", 1, 2),
            R("career.admit", "scholars", 6),
            R("career.adjust", "scholars", 3),
            R("career.offer", "staff", 3),
            R("career.intern", "staff", 2),
            R("sunrun.km", "athletes", 1, 2),
            R("cet.pass4", "scholars", 4),
            R("night.talk", "dorm", 3, 3),
            R("confession.watch", "dorm", 2, 2),
            R("snow.play", "dorm", 3, 3),
            R("cet.pass6", "scholars", 6),
            R("cet.missed", "staff", -2),
            R("sunrun.pass", "athletes", 4),
            R("sunrun.fail", "athletes", -2),
            R("fee.material.late", "staff", -2),
            R("fee.power.paid", "dorm", 2),
            R("fee.power.cut", "dorm", -4),
            R("cherry.photo", "artists", 2),
            R("cherry.stroll", "artists", 1, 1),
            R("roommate.chat", "dorm", 1, 3),
            R("dorm.trash", "dorm", 2, 5),
            R("canteen.cut_caught", "dorm", -4),
            R("canteen.cut_caught", "staff", -2),
            R("quest.completed", "dorm", 2, 2),
            R("npc.chat.scholars", "scholars", 1, 2),
            R("npc.chat.athletes", "athletes", 1, 2),
            R("npc.chat.artists", "artists", 1, 2),
            R("npc.chat.dorm", "dorm", 1, 2),
            R("weekend.movie", "artists", 4),
            R("weekend.market", "dorm", 2),
        };
    }
}
