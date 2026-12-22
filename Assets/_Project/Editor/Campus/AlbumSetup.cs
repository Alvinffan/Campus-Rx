using CampusRx.Album;
using UnityEditor;
using UnityEngine;

namespace CampusRx.Editor.Campus
{
    /// <summary>四年相册: the service on Game Systems and the phone's 相册 app.</summary>
    internal static class AlbumSetup
    {
        const string ConfigPath = GreyboxKit.Root + "/Data/Album/AlbumConfig.asset";

        public static void Build(CampusGameplayBuilder.Result systems)
        {
            var config = GreyboxKit.LoadOrCreate<AlbumConfig>(ConfigPath);
            var go = systems.systems;
            var service = go.GetComponent<AlbumService>() ?? go.AddComponent<AlbumService>();
            service.Configure(systems.session, config,
                go.GetComponent<CampusRx.Core.SaveService>(),
                Object.FindAnyObjectByType<CampusRx.Exams.FinalExamService>(),
                Object.FindAnyObjectByType<CampusRx.MiniGames.MiniGameRunner>());
            EditorUtility.SetDirty(service);

            var phone = Object.FindAnyObjectByType<CampusRx.Phone.PhoneView>();
            if (phone == null) { Debug.LogWarning("AlbumSetup: PhoneView missing"); return; }
            GreyboxKit.SetRef(phone, "album", service);
            EditorUtility.SetDirty(phone);
        }
    }
}
