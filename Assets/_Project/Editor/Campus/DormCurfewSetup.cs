using CampusRx.Interactions;
using UnityEditor;

namespace CampusRx.Editor.Campus
{
    /// <summary>宿舍门禁: config (created when missing) and the service on Game Systems.</summary>
    internal static class DormCurfewSetup
    {
        const string ConfigPath = GreyboxKit.Root + "/Data/Interactions/DormCurfewConfig.asset";

        public static void Build(CampusGameplayBuilder.Result systems)
        {
            var config = GreyboxKit.LoadOrCreate<DormCurfewConfig>(ConfigPath);
            var curfew = systems.systems.AddComponent<DormCurfew>();
            curfew.Configure(systems.session, config, systems.systems.GetComponent<CampusRx.Core.SaveService>(),
                systems.systems.GetComponent<CampusRx.Phone.PhoneService>());
            EditorUtility.SetDirty(curfew);
        }
    }
}
