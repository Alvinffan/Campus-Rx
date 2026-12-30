using CampusRx.Events;
using UnityEditor;
using UnityEngine;

namespace CampusRx.Editor.Campus
{
    /// <summary>体测: the fitness-test service on Game Systems (shares the HomeBreak card view).</summary>
    internal static class FitnessTestSetup
    {
        const string ConfigPath = GreyboxKit.Root + "/Data/Events/FitnessTestConfig.asset";

        public static void Build(CampusGameplayBuilder.Result systems)
        {
            var go = systems.systems;
            var view = go.GetComponent<HomeBreakView>();
            var exams = go.GetComponent<CampusRx.Exams.FinalExamService>();
            if (view == null || exams == null) { Debug.LogWarning("[Campus Rx] Fitness test: needs HomeBreakView and FinalExamService."); return; }
            var fit = go.GetComponent<FitnessTest>() ?? go.AddComponent<FitnessTest>();
            fit.Configure(systems.session, GreyboxKit.LoadOrCreate<FitnessTestConfig>(ConfigPath), exams,
                Object.FindAnyObjectByType<CampusRx.Phone.PhoneService>(), view, go.GetComponent<CampusRx.Core.SaveService>());
            EditorUtility.SetDirty(fit);
        }
    }
}
