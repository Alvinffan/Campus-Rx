using CampusRx.Interactions;
using UnityEditor;
using UnityEngine;

namespace CampusRx.Editor.Campus
{
    /// <summary>
    /// 图书馆 activities inside the reading hall (LibraryInterior leaves the markers): 自习 at the reading table nearest
    /// the door, 勤工助学 at the returned-books cart (整理书籍 mini-game, Build Shelving Scene). Each gets a
    /// <see cref="LibraryDesk"/>. Config in Data/Interactions/LibraryConfig.asset.
    /// </summary>
    internal static class LibrarySetup
    {
        const string ConfigPath = GreyboxKit.Root + "/Data/Interactions/LibraryConfig.asset";

        public static void Build(CampusGameplayBuilder.Result systems)
        {
            if (!systems.places.TryGetValue("library", out var place)) return;
            var config = GreyboxKit.LoadOrCreate<LibraryConfig>(ConfigPath);
            var balance = GreyboxKit.LoadOrCreate<InteractionBalance>(GreyboxKit.Root + "/Data/Interactions/InteractionBalance.asset");
            var save = systems.systems.GetComponent<CampusRx.Core.SaveService>();
            var runner = systems.systems.GetComponent<CampusRx.MiniGames.MiniGameRunner>();
            var game = AssetDatabase.LoadAssetAtPath<CampusRx.MiniGames.MiniGameDefinition>(CampusRx.Editor.MiniGames.ShelvingSceneBuilder.DefinitionPath);
            if (game == null)
                Debug.LogWarning("[Campus Rx] Library: no shelving mini-game yet (Campus Rx > Mini Games > Build Shelving Scene); the job pays without it.");
            var host = place.transform;
            var props = host.Find("Props");
            var board = GreyboxKit.LoadOrCreateMaterial("M_Library_Board", new Color(0.20f, 0.30f, 0.40f));
            var post = GreyboxKit.LoadOrCreateMaterial("M_Prop_Metal", new Color(0.25f, 0.27f, 0.28f));
            foreach (var (mode, marker, key) in new[]
                     {
                         (LibraryDesk.Mode.Study, LibraryInterior.StudySeatName, "library.sign_study"),
                         (LibraryDesk.Mode.Job, LibraryInterior.ReturnCartName, "library.sign_job"),
                     })
            {
                var at = props != null ? props.Find(marker) : null;
                if (at == null)
                {
                    Debug.LogWarning($"[Campus Rx] Library: marker '{marker}' missing (is the library enterable?).");
                    continue;
                }
                var go = new GameObject(mode == LibraryDesk.Mode.Study ? "Library_Study" : "Library_Job");
                go.transform.SetParent(at, false);
                // A small desk sign so the spot is easy to find.
                GreyboxKit.LocalBlock(go.transform, "Post", new Vector3(0.7f, 0.55f, 0f), new Vector3(0.05f, 1.1f, 0.05f), post, collider: false);
                GreyboxKit.LocalBlock(go.transform, "Board", new Vector3(0.7f, 1.2f, 0f), new Vector3(0.7f, 0.32f, 0.04f), board, collider: false);
                CanteenExterior.Sign(go.transform, "Text", key, new Vector3(0.7f, 1.21f, -0.03f), 0f, 0.11f, Color.white, sans: true);
                CanteenExterior.Sign(go.transform, "Text_Back", key, new Vector3(0.7f, 1.21f, 0.03f), 180f, 0.11f, Color.white, sans: true);
                var desk = go.AddComponent<LibraryDesk>();
                GreyboxKit.SetRef(desk, "balance", balance);
                desk.Configure(mode, config, save);
                if (mode == LibraryDesk.Mode.Job) desk.ConfigureJobGame(runner, game);
                var point = new GameObject("Point").transform;
                point.SetParent(go.transform, false);
                point.localPosition = Vector3.zero;
                GreyboxKit.SetRef(desk, "interactionPoint", point);
                EditorUtility.SetDirty(desk);
            }
        }
    }
}
