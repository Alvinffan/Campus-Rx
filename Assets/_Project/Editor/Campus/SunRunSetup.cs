using CampusRx.Events;
using UnityEditor;
using UnityEngine;

namespace CampusRx.Editor.Campus
{
    /// <summary>阳光长跑 (乐跑): the running tracker on Game Systems, reading the player's controller and bike.</summary>
    internal static class SunRunSetup
    {
        const string ConfigPath = GreyboxKit.Root + "/Data/Events/SunRunConfig.asset";

        public static void Build(CampusGameplayBuilder.Result systems)
        {
            var config = GreyboxKit.LoadOrCreate<SunRunConfig>(ConfigPath);
            var go = systems.systems;
            var run = go.GetComponent<SunRun>() ?? go.AddComponent<SunRun>();
            run.Configure(systems.session, config, Object.FindAnyObjectByType<CampusRx.Phone.PhoneService>(), go.GetComponent<CampusRx.Core.SaveService>(),
                go.GetComponent<CampusRx.Exams.FinalExamService>(), Object.FindAnyObjectByType<CampusRx.Player.PlayerController>(),
                Object.FindAnyObjectByType<CampusRx.Player.BikeRider>());
            EditorUtility.SetDirty(run);
        }
    }
}
