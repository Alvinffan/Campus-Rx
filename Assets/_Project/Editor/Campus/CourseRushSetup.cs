using CampusRx.Events;
using UnityEditor;
using UnityEngine;

namespace CampusRx.Editor.Campus
{
    /// <summary>抢课: the course-rush service on Game Systems (shares the HomeBreak card view).</summary>
    internal static class CourseRushSetup
    {
        const string ConfigPath = GreyboxKit.Root + "/Data/Events/CourseRushConfig.asset";

        public static void Build(CampusGameplayBuilder.Result systems)
        {
            var go = systems.systems;
            var view = go.GetComponent<HomeBreakView>();
            var exams = go.GetComponent<CampusRx.Exams.FinalExamService>();
            if (view == null || exams == null) { Debug.LogWarning("[Campus Rx] Course rush: needs HomeBreakView and FinalExamService."); return; }
            var rush = go.GetComponent<CourseRush>() ?? go.AddComponent<CourseRush>();
            rush.Configure(systems.session, GreyboxKit.LoadOrCreate<CourseRushConfig>(ConfigPath), exams,
                Object.FindAnyObjectByType<CampusRx.Phone.PhoneService>(), view, go.GetComponent<CampusRx.Core.SaveService>());
            EditorUtility.SetDirty(rush);
        }
    }
}
