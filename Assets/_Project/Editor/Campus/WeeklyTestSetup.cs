using CampusRx.Exams;
using CampusRx.Interactions;
using UnityEditor;
using UnityEngine;

namespace CampusRx.Editor.Campus
{
    /// <summary>周测: the config (created only when missing), the service on Game Systems, and every teaching seat.</summary>
    internal static class WeeklyTestSetup
    {
        const string ConfigPath = GreyboxKit.Root + "/Data/Exams/WeeklyTestConfig.asset";

        public static void Build(CampusGameplayBuilder.Result systems)
        {
            var config = GreyboxKit.LoadOrCreate<WeeklyTestConfig>(ConfigPath);
            var test = systems.systems.AddComponent<WeeklyTest>();
            test.Configure(systems.session, config, systems.systems.GetComponent<CampusRx.Core.SaveService>(),
                Object.FindAnyObjectByType<CampusRx.Phone.PhoneService>());
            EditorUtility.SetDirty(test);
            int seats = 0;
            foreach (var seat in Object.FindObjectsByType<ClassroomSeat>(FindObjectsInactive.Include))
            {
                if (seat.PlaceId != "teaching") continue;
                GreyboxKit.SetRef(seat, "weeklyTest", test);
                seats++;
            }
            if (seats == 0) Debug.LogWarning("[Campus Rx] WeeklyTestSetup: no teaching seats found.");
        }
    }
}
