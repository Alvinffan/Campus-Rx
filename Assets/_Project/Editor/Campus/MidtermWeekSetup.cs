using CampusRx.Events;
using CampusRx.Interactions;
using UnityEditor;
using UnityEngine;

namespace CampusRx.Editor.Campus
{
    /// <summary>
    /// 期中周: the service on Game Systems, wired into the library study desks (seat rush) and the weekly test
    /// (期中考试), plus the 通宵复习 spot at the player's own desk in room 309. Text: midterm.csv.
    /// </summary>
    internal static class MidtermWeekSetup
    {
        const string ConfigPath = GreyboxKit.Root + "/Data/Events/MidtermWeekConfig.asset";

        public static void Build(CampusGameplayBuilder.Result systems)
        {
            var config = GreyboxKit.LoadOrCreate<MidtermWeekConfig>(ConfigPath);
            var phone = Object.FindAnyObjectByType<CampusRx.Phone.PhoneService>();
            var service = systems.systems.GetComponent<MidtermWeek>() ?? systems.systems.AddComponent<MidtermWeek>();
            service.Configure(systems.session, config, phone, systems.systems.GetComponent<CampusRx.Core.SaveService>(),
                systems.systems.GetComponent<CampusRx.Exams.FinalExamService>());
            EditorUtility.SetDirty(service);

            foreach (var desk in Object.FindObjectsByType<LibraryDesk>(FindObjectsInactive.Include))
                if (desk.DeskMode == LibraryDesk.Mode.Study) { desk.ConfigureMidterm(service); EditorUtility.SetDirty(desk); }
            var test = Object.FindAnyObjectByType<CampusRx.Exams.WeeklyTest>();
            if (test != null) { test.SetMidterm(service); EditorUtility.SetDirty(test); }
            else Debug.LogWarning("[Campus Rx] Midterm week: no WeeklyTest; 期中考试 not wired.");

            GameObject ladder = null;
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include))
                if (t.name == "Ladder_Player") { ladder = t.gameObject; break; }
            var seat = ladder != null ? ladder.transform.parent.Find("SeatPoint") : null;
            if (seat == null) { Debug.LogWarning("[Campus Rx] Midterm week: no player desk (Ladder_Player/SeatPoint); 通宵复习 not placed."); return; }
            var go = new GameObject("AllNighterDesk");
            go.transform.SetParent(seat.parent, false);
            go.transform.position = seat.position;
            var allNighter = go.AddComponent<AllNighterDesk>();
            allNighter.Configure(service, phone);
            GreyboxKit.SetRef(allNighter, "balance", GreyboxKit.LoadOrCreate<InteractionBalance>(GreyboxKit.Root + "/Data/Interactions/InteractionBalance.asset"));
            EditorUtility.SetDirty(allNighter);
        }
    }
}
