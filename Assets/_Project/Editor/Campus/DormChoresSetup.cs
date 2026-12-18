using System.Collections.Generic;
using CampusRx.Interactions;
using UnityEditor;
using UnityEngine;

namespace CampusRx.Editor.Campus
{
    /// <summary>
    /// 值日: trash pieces (hidden until a round starts) on the floor of the player's dorm room, in the aisle between
    /// the door and the roommates' desks, plus the <see cref="DormChores"/> manager. The dorm chat is wired by
    /// <see cref="WirePhone"/> once the phone exists.
    /// </summary>
    internal static class DormChoresSetup
    {
        const string ConfigPath = GreyboxKit.Root + "/Data/Interactions/DormChoresConfig.asset";

        public static void Build(InteriorContext ctx, DormRoomBuilder.Result room)
        {
            if (room.wakePoint == null || room.roommateSpots == null || room.roommateSpots.Count == 0)
                return;
            var config = GreyboxKit.LoadOrCreate<DormChoresConfig>(ConfigPath);
            var root = new GameObject("DormChores");
            root.transform.SetParent(ctx.props, false);
            var chores = root.AddComponent<DormChores>();

            // Spots: along the line from the wake point (by the player's ladder) to each roommate's chair.
            Vector3 wake = room.wakePoint.position;
            var spots = new List<Vector3>();
            foreach (var (seat, _) in room.roommateSpots)
            {
                if (seat == null) continue;
                Vector3 s = seat.position;
                s.y = wake.y;
                spots.Add(Vector3.Lerp(wake, s, 0.28f));
                spots.Add(Vector3.Lerp(wake, s, 0.52f));
            }

            var paper = GreyboxKit.LoadOrCreateMaterial("M_Trash_Paper", new Color(0.92f, 0.91f, 0.88f));
            var box = GreyboxKit.LoadOrCreateMaterial("M_Trash_Box", new Color(0.95f, 0.95f, 0.93f));
            var bag = GreyboxKit.LoadOrCreateMaterial("M_Trash_Bag", new Color(0.30f, 0.33f, 0.36f));
            var can = GreyboxKit.LoadOrCreateMaterial("M_Trash_Can", new Color(0.75f, 0.16f, 0.14f));
            var peel = GreyboxKit.LoadOrCreateMaterial("M_Trash_Peel", new Color(0.93f, 0.80f, 0.25f));
            var rng = new System.Random(309);
            var pieces = new List<DormTrash>();
            for (int i = 0; i < spots.Count; i++)
            {
                var go = new GameObject($"Trash_{i}");
                go.transform.SetParent(root.transform, false);
                go.transform.position = spots[i] + new Vector3((float)rng.NextDouble() * 0.3f - 0.15f, 0f, (float)rng.NextDouble() * 0.3f - 0.15f);
                go.transform.rotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
                switch (i % 5)
                {
                    case 0: // crumpled paper
                        GreyboxKit.LocalBlock(go.transform, "Paper", new Vector3(0f, 0.06f, 0f), new Vector3(0.12f, 0.11f, 0.13f), paper, collider: false);
                        GreyboxKit.LocalBlock(go.transform, "Paper2", new Vector3(0.16f, 0.05f, 0.05f), new Vector3(0.1f, 0.09f, 0.1f), paper, collider: false);
                        break;
                    case 1: // takeaway box
                        GreyboxKit.LocalBlock(go.transform, "Box", new Vector3(0f, 0.04f, 0f), new Vector3(0.22f, 0.08f, 0.16f), box, collider: false);
                        GreyboxKit.LocalBlock(go.transform, "Lid", new Vector3(0f, 0.09f, -0.06f), new Vector3(0.22f, 0.02f, 0.12f), box, collider: false);
                        break;
                    case 2: // tied rubbish bag
                        GreyboxKit.LocalBlock(go.transform, "Bag", new Vector3(0f, 0.15f, 0f), new Vector3(0.32f, 0.3f, 0.28f), bag, collider: false);
                        GreyboxKit.LocalBlock(go.transform, "Knot", new Vector3(0f, 0.33f, 0f), new Vector3(0.08f, 0.07f, 0.08f), bag, collider: false);
                        break;
                    case 3: // drink can
                        GreyboxKit.LocalBlock(go.transform, "Can", new Vector3(0f, 0.033f, 0f), new Vector3(0.066f, 0.066f, 0.12f), can, collider: false);
                        break;
                    default: // banana peel
                        GreyboxKit.LocalBlock(go.transform, "Peel", new Vector3(0f, 0.015f, 0f), new Vector3(0.18f, 0.03f, 0.05f), peel, collider: false);
                        GreyboxKit.LocalBlock(go.transform, "Peel2", new Vector3(0.05f, 0.015f, 0.06f), new Vector3(0.12f, 0.03f, 0.04f), peel, collider: false);
                        break;
                }
                var piece = go.AddComponent<DormTrash>();
                piece.Configure(chores, i);
                EditorUtility.SetDirty(piece);
                pieces.Add(piece);
            }
            chores.Configure(ctx.session, config, ctx.save, pieces.ToArray());
            EditorUtility.SetDirty(chores);
        }

        /// <summary>After PhoneSetup: give the chores the dorm group chat.</summary>
        public static void WirePhone()
        {
            var chores = Object.FindAnyObjectByType<DormChores>();
            var phone = Object.FindAnyObjectByType<CampusRx.Phone.PhoneService>();
            if (chores == null || phone == null)
                return;
            chores.SetPhone(phone);
            EditorUtility.SetDirty(chores);
        }
    }
}
