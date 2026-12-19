using CampusRx.Events;
using UnityEditor;
using UnityEngine;

namespace CampusRx.Editor.Campus
{
    /// <summary>家里来信: Mum's weekly letter in the family chat (config created once, then edited in the Inspector).</summary>
    internal static class WeeklyLetterSetup
    {
        const string ConfigPath = GreyboxKit.Root + "/Data/Events/WeeklyLetterConfig.asset";

        public static void Build(CampusGameplayBuilder.Result systems)
        {
            var config = GreyboxKit.LoadOrCreate<WeeklyLetterConfig>(ConfigPath);
            var letter = systems.systems.GetComponent<WeeklyLetter>() ?? systems.systems.AddComponent<WeeklyLetter>();
            letter.Configure(systems.session, config, Object.FindAnyObjectByType<CampusRx.Phone.PhoneService>(),
                systems.systems.GetComponent<CampusRx.Core.SaveService>());
            EditorUtility.SetDirty(letter);
        }
    }
}
