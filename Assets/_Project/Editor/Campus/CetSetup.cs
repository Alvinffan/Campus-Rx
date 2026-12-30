using CampusRx.Events;
using CampusRx.Exams;
using UnityEditor;
using UnityEngine;

namespace CampusRx.Editor.Campus
{
    /// <summary>大学英语四六级: the CET service on Game Systems, sharing the story-card view with the home break.</summary>
    internal static class CetSetup
    {
        const string ConfigPath = GreyboxKit.Root + "/Data/Exams/CetConfig.asset";

        public static void Build(CampusGameplayBuilder.Result systems)
        {
            var config = GreyboxKit.LoadOrCreate<CetConfig>(ConfigPath);
            var go = systems.systems;
            var exam = go.GetComponent<FinalExamService>();
            var view = go.GetComponent<HomeBreakView>();
            if (exam == null || view == null) { Debug.LogWarning("[Campus Rx] CET: needs FinalExamService and HomeBreakView (run after HomeBreakSetup)."); return; }
            var cet = go.GetComponent<CetExam>() ?? go.AddComponent<CetExam>();
            cet.Configure(systems.session, config, Object.FindAnyObjectByType<CampusRx.Phone.PhoneService>(), go.GetComponent<CampusRx.Core.SaveService>(), exam, view);
            EditorUtility.SetDirty(cet);
            var grad = go.GetComponent<GraduationService>();
            if (grad != null) { grad.SetCet(cet); EditorUtility.SetDirty(grad); }
            var topics = Object.FindAnyObjectByType<CampusRx.NPC.NpcTopics>();
            if (topics != null) { topics.SetCet(cet); EditorUtility.SetDirty(topics); }
        }
    }
}
