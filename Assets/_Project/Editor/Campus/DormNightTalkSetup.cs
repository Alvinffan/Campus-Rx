using CampusRx.Events;
using CampusRx.Interactions;
using UnityEditor;
using UnityEngine;

namespace CampusRx.Editor.Campus
{
    /// <summary>卧谈会: the night-talk service on Game Systems (shares the HomeBreak card view), hooked to every bed.</summary>
    internal static class DormNightTalkSetup
    {
        const string ConfigPath = GreyboxKit.Root + "/Data/Events/DormNightTalkConfig.asset";

        public static void Build(CampusGameplayBuilder.Result systems)
        {
            var go = systems.systems;
            var view = go.GetComponent<HomeBreakView>();
            if (view == null) { Debug.LogWarning("[Campus Rx] Night talk: no HomeBreakView (run after HomeBreakSetup)."); return; }
            var talk = go.GetComponent<DormNightTalk>() ?? go.AddComponent<DormNightTalk>();
            talk.Configure(systems.session, GreyboxKit.LoadOrCreate<DormNightTalkConfig>(ConfigPath), view, go.GetComponent<CampusRx.Core.SaveService>());
            EditorUtility.SetDirty(talk);
            int beds = 0;
            foreach (var bed in Object.FindObjectsByType<Bed>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                bed.SetNightTalk(talk);
                EditorUtility.SetDirty(bed);
                beds++;
            }
            Debug.Log($"[Campus Rx] Night talk hooked to {beds} bed(s).");
        }
    }
}
