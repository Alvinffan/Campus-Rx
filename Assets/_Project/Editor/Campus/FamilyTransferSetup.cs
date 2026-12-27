using CampusRx.Events;
using UnityEditor;
using UnityEngine;

namespace CampusRx.Editor.Campus
{
    /// <summary>家里转账: Mum's monthly allowance and payday treats in the family chat (config created once, then edited in the Inspector).</summary>
    internal static class FamilyTransferSetup
    {
        const string ConfigPath = GreyboxKit.Root + "/Data/Events/FamilyTransferConfig.asset";

        public static void Build(CampusGameplayBuilder.Result systems)
        {
            var config = GreyboxKit.LoadOrCreate<FamilyTransferConfig>(ConfigPath);
            var transfers = systems.systems.GetComponent<FamilyTransfers>() ?? systems.systems.AddComponent<FamilyTransfers>();
            transfers.Configure(systems.session, config, Object.FindAnyObjectByType<CampusRx.Phone.PhoneService>(),
                systems.systems.GetComponent<CampusRx.Core.SaveService>());
            EditorUtility.SetDirty(transfers);
        }
    }
}
