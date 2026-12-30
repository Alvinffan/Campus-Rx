using CampusRx.Events;
using CampusRx.Exams;
using UnityEditor;
using UnityEngine;

namespace CampusRx.Editor.Campus
{
    /// <summary>寒假 / 暑假回家: the story-card service and view on Game Systems; back on the player's dorm bed afterwards.</summary>
    internal static class HomeBreakSetup
    {
        const string ConfigPath = GreyboxKit.Root + "/Data/Events/HomeBreakConfig.asset";

        public static void Build(CampusGameplayBuilder.Result systems)
        {
            var config = GreyboxKit.LoadOrCreate<HomeBreakConfig>(ConfigPath);
            var go = systems.systems;
            var exam = go.GetComponent<FinalExamService>();
            if (exam == null) { Debug.LogWarning("[Campus Rx] HomeBreak: no FinalExamService."); return; }
            var view = go.GetComponent<HomeBreakView>() ?? go.AddComponent<HomeBreakView>();
            var service = go.GetComponent<HomeBreak>() ?? go.AddComponent<HomeBreak>();
            Transform back = null;
            float yaw = 0f;
            var bed = Object.FindAnyObjectByType<CampusRx.Interactions.Bed>();
            if (bed != null)
            {
                var so = new SerializedObject(bed);
                back = so.FindProperty("wakePoint").objectReferenceValue as Transform;
                yaw = so.FindProperty("wakeYaw").floatValue;
            }
            else Debug.LogWarning("[Campus Rx] HomeBreak: no player bed; the player stays where they were after the break.");
            service.Configure(systems.session, config, Object.FindAnyObjectByType<CampusRx.Phone.PhoneService>(),
                go.GetComponent<CampusRx.Core.SaveService>(), exam, view, back, yaw);
            EditorUtility.SetDirty(service);
            EditorUtility.SetDirty(view);
        }
    }
}
