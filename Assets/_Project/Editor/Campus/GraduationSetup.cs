using CampusRx.Exams;
using CampusRx.MiniGames;
using UnityEditor;
using UnityEngine;

namespace CampusRx.Editor.Campus
{
    /// <summary>毕业: the graduation service and ceremony view on Game Systems, wired to the final exam and its lectern.</summary>
    internal static class GraduationSetup
    {
        const string ConfigPath = GreyboxKit.Root + "/Data/Exams/GraduationConfig.asset";

        public static void Build(CampusGameplayBuilder.Result systems)
        {
            var config = GreyboxKit.LoadOrCreate<GraduationConfig>(ConfigPath);
            var go = systems.systems;
            var exam = go.GetComponent<FinalExamService>();
            if (exam == null) { Debug.LogWarning("[Campus Rx] Graduation: no FinalExamService."); return; }
            var view = go.GetComponent<GraduationView>() ?? go.AddComponent<GraduationView>();
            var grad = go.GetComponent<GraduationService>() ?? go.AddComponent<GraduationService>();
            grad.Configure(systems.session, config, Object.FindAnyObjectByType<CampusRx.Phone.PhoneService>(), go.GetComponent<CampusRx.Core.SaveService>(),
                exam, view, go.GetComponent<CampusRx.Achievements.AchievementService>(), go.GetComponent<CampusRx.Social.ReputationService>());
            EditorUtility.SetDirty(grad);
            exam.SetGraduation(grad);
            EditorUtility.SetDirty(exam);

            var def = AssetDatabase.LoadAssetAtPath<MiniGameDefinition>(CampusRx.Editor.MiniGames.DefenseSceneBuilder.DefinitionPath);
            if (def == null) Debug.LogWarning("[Campus Rx] Defense.asset not found: run Campus Rx/Mini Games/Build Defense Scene.");
            var desk = Object.FindAnyObjectByType<FinalExamDesk>();
            if (desk != null) { desk.ConfigureDefence(grad, def); EditorUtility.SetDirty(desk); }
        }
    }
}
