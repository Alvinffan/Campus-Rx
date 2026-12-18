using CampusRx.Interactions;
using UnityEditor;
using UnityEngine;

namespace CampusRx.Editor.Campus
{
    /// <summary>
    /// 图书馆 activities at the door (the library itself is not enterable): a 自习 board on one side and a 勤工助学
    /// board on the other, each with a <see cref="LibraryDesk"/>. Config in Data/Interactions/LibraryConfig.asset.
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
            var host = place.transform;
            Vector3 entrance = place.Entrance;
            Vector3 fwd = host.forward; fwd.y = 0f; fwd.Normalize();          // out of the door
            Vector3 right = Vector3.Cross(Vector3.up, fwd);
            var board = GreyboxKit.LoadOrCreateMaterial("M_Library_Board", new Color(0.20f, 0.30f, 0.40f));
            var post = GreyboxKit.LoadOrCreateMaterial("M_Prop_Metal", new Color(0.25f, 0.27f, 0.28f));
            foreach (var (mode, side, key) in new[] { (LibraryDesk.Mode.Study, -1f, "library.sign_study"), (LibraryDesk.Mode.Job, 1f, "library.sign_job") })
            {
                var go = new GameObject(mode == LibraryDesk.Mode.Study ? "Library_Study" : "Library_Job");
                go.transform.SetParent(host, true);
                // Stand at the foot of the entrance steps: walk outwards until the ground is level again.
                Vector3 pos = entrance + right * (side * 3.2f) + fwd * 0.6f;
                Physics.SyncTransforms();
                for (float d = 0.6f; d < 14f; d += 0.5f)
                {
                    var probe = entrance + right * (side * 3.2f) + fwd * d;
                    if (Physics.Raycast(probe + Vector3.up * 20f, Vector3.down, out var hit, 40f) && hit.point.y < 0.15f)
                    {
                        pos = new Vector3(probe.x, hit.point.y, probe.z) + fwd * 0.4f;
                        break;
                    }
                }
                go.transform.position = pos;
                go.transform.rotation = Quaternion.LookRotation(fwd);
                // A standing notice board facing the path.
                GreyboxKit.LocalBlock(go.transform, "Post_L", new Vector3(-0.45f, 0.6f, 0f), new Vector3(0.06f, 1.2f, 0.06f), post, collider: false);
                GreyboxKit.LocalBlock(go.transform, "Post_R", new Vector3(0.45f, 0.6f, 0f), new Vector3(0.06f, 1.2f, 0.06f), post, collider: false);
                GreyboxKit.LocalBlock(go.transform, "Board", new Vector3(0f, 1.35f, 0f), new Vector3(1.1f, 0.6f, 0.05f), board);
                CanteenExterior.Sign(go.transform, "Text", key, new Vector3(0f, 1.36f, 0.035f), 180f, 0.16f, Color.white, sans: true);
                var desk = go.AddComponent<LibraryDesk>();
                GreyboxKit.SetRef(desk, "balance", balance);
                desk.Configure(mode, config, save);
                var point = new GameObject("Point").transform;
                point.SetParent(go.transform, false);
                point.localPosition = new Vector3(0f, 0f, 1.0f);
                GreyboxKit.SetRef(desk, "interactionPoint", point);
                EditorUtility.SetDirty(desk);
            }
        }
    }
}
