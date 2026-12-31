using CampusRx.Events;
using UnityEditor;
using UnityEngine;

namespace CampusRx.Editor.Campus
{
    /// <summary>宿舍断网 + 宿管查寝 + 食堂新菜试吃: one-card services on Game Systems (shares the HomeBreak card view).</summary>
    internal static class DormOutageSetup
    {
        const string ConfigPath = GreyboxKit.Root + "/Data/Events/DormOutageConfig.asset";

        public static void Build(CampusGameplayBuilder.Result systems)
        {
            var go = systems.systems;
            var view = go.GetComponent<HomeBreakView>();
            if (view == null) { Debug.LogWarning("[Campus Rx] Dorm outage: needs HomeBreakView."); return; }
            var o = go.GetComponent<DormOutage>() ?? go.AddComponent<DormOutage>();
            o.Configure(systems.session, GreyboxKit.LoadOrCreate<DormOutageConfig>(ConfigPath),
                Object.FindAnyObjectByType<CampusRx.Phone.PhoneService>(), view, go.GetComponent<CampusRx.Core.SaveService>());
            EditorUtility.SetDirty(o);

            var di = go.GetComponent<DormInspection>() ?? go.AddComponent<DormInspection>(); // 宿管查违章电器
            di.Configure(systems.session, GreyboxKit.LoadOrCreate<DormInspectionConfig>(GreyboxKit.Root + "/Data/Events/DormInspectionConfig.asset"),
                Object.FindAnyObjectByType<CampusRx.Phone.PhoneService>(), view, go.GetComponent<CampusRx.Core.SaveService>());
            EditorUtility.SetDirty(di);

            var t = go.GetComponent<CanteenTasting>() ?? go.AddComponent<CanteenTasting>(); // 食堂新菜试吃
            t.Configure(systems.session, GreyboxKit.LoadOrCreate<CanteenTastingConfig>(GreyboxKit.Root + "/Data/Events/CanteenTastingConfig.asset"),
                Object.FindAnyObjectByType<CampusRx.Phone.PhoneService>(), view, go.GetComponent<CampusRx.Core.SaveService>());
            EditorUtility.SetDirty(t);
        }
    }
}
