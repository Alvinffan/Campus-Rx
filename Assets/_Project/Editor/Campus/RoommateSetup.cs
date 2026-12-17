using System.Collections.Generic;
using CampusRx.Core;
using CampusRx.Interactions;
using UnityEditor;
using UnityEngine;

namespace CampusRx.Editor.Campus
{
    /// <summary>Places the three roommates (placeholder capsules) in the dorm room's other units.</summary>
    internal static class RoommateSetup
    {
        static readonly (string nameKey, string lines, Color color)[] Roommates =
        {
            ("phone.sender.roommate1", "roommate.boss", new Color(0.85f, 0.45f, 0.30f)),
            ("phone.sender.roommate2", "roommate.jay", new Color(0.35f, 0.70f, 0.45f)),
            ("phone.sender.roommate3", "roommate.lin", new Color(0.70f, 0.55f, 0.85f)),
        };

        public static void Build(Transform props, List<(Transform seat, Transform bed)> spots, InteractionBalance balance, GameSession session)
        {
            for (int i = 0; i < Roommates.Length && i < spots.Count; i++)
            {
                var (seat, bed) = spots[i];
                if (seat == null || bed == null) continue;
                var (nameKey, lines, color) = Roommates[i];
                var root = new GameObject($"Roommate_{i + 1}");
                root.transform.SetParent(props, false);
                root.transform.SetPositionAndRotation(seat.position, seat.rotation);

                var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                body.name = "Body_Placeholder";
                Object.DestroyImmediate(body.GetComponent<Collider>());
                body.transform.SetParent(root.transform, false);
                body.transform.localScale = new Vector3(0.5f, 0.65f, 0.5f);
                body.transform.SetPositionAndRotation(seat.position + Vector3.up * 0.65f, seat.rotation);
                body.GetComponent<Renderer>().sharedMaterial = GreyboxKit.LoadOrCreateMaterial($"M_Roommate_{i + 1}", color);

                var roommate = root.AddComponent<Roommate>();
                roommate.Configure(session, balance, nameKey, lines, seat, bed, body.transform);
                EditorUtility.SetDirty(roommate);
            }
        }
    }
}
