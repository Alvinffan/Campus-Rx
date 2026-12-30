using CampusRx.Events;
using CampusRx.Exams;
using UnityEditor;
using UnityEngine;

namespace CampusRx.Editor.Campus
{
    /// <summary>大三大四 · 考研 / 找工作: the career service on Game Systems, wired to the home break (大三暑假) and the graduation roll.</summary>
    internal static class CareerPathSetup
    {
        const string ConfigPath = GreyboxKit.Root + "/Data/Exams/CareerPathConfig.asset";

        public static void Build(CampusGameplayBuilder.Result systems)
        {
            var config = GreyboxKit.LoadOrCreate<CareerPathConfig>(ConfigPath);
            var go = systems.systems;
            var exam = go.GetComponent<FinalExamService>();
            var view = go.GetComponent<HomeBreakView>();
            if (exam == null || view == null) { Debug.LogWarning("[Campus Rx] CareerPath: needs FinalExamService and HomeBreakView (run after HomeBreakSetup)."); return; }
            var career = go.GetComponent<CareerPath>() ?? go.AddComponent<CareerPath>();
            career.Configure(systems.session, config, Object.FindAnyObjectByType<CampusRx.Phone.PhoneService>(), go.GetComponent<CampusRx.Core.SaveService>(), exam, view);
            EditorUtility.SetDirty(career);
            var home = go.GetComponent<HomeBreak>();
            if (home != null) { home.SetCareer(career); EditorUtility.SetDirty(home); }
            var grad = go.GetComponent<GraduationService>();
            if (grad != null) { grad.SetCareer(career); EditorUtility.SetDirty(grad); }
        }
    }
}
