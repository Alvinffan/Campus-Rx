using System.Collections.Generic;
using CampusRx.Core;
using CampusRx.Interactions;
using UnityEditor;
using UnityEngine;

namespace CampusRx.Editor.Campus
{
    /// <summary>Places the three roommates (chibi characters from the style sheet) in the dorm room's other units.</summary>
    internal static class RoommateSetup
    {
        // Looks from the character sheet: 卷王 / 干饭人 / 摆烂大师.
        static readonly (string nameKey, string lines, string preset, string girlPreset)[] Roommates =
        {
            ("phone.sender.roommate1", "roommate.boss", "roommate_grinder", "roommate_f_grinder"),
            ("phone.sender.roommate2", "roommate.jay", "roommate_foodie", "roommate_f_foodie"),
            ("phone.sender.roommate3", "roommate.lin", "roommate_slacker", "roommate_f_slacker"),
        };

        public static void Build(Transform props, List<(Transform seat, Transform bed)> spots, InteractionBalance balance, GameSession session)
        {
            for (int i = 0; i < Roommates.Length && i < spots.Count; i++)
            {
                var (seat, bed) = spots[i];
                if (seat == null || bed == null) continue;
                var (nameKey, lines, preset, girlPreset) = Roommates[i];
                var root = new GameObject($"Roommate_{i + 1}");
                root.transform.SetParent(props, false);
                root.transform.SetPositionAndRotation(seat.position, seat.rotation);

                // "Body" is the pose pivot the Roommate moves (0.65 m above the feet); the rig hangs below it.
                var body = new GameObject("Body").transform;
                body.SetParent(root.transform, false);
                body.SetPositionAndRotation(seat.position + Vector3.up * 0.65f, seat.rotation);
                var look = new GameObject("Character");
                look.transform.SetParent(body, false);
                look.transform.localPosition = new Vector3(0f, -0.65f, 0f);
                var rig = look.AddComponent<CampusRx.Characters.CharacterRig>();
                var catalog = GreyboxKit.OutfitCatalog();
                rig.Setup(catalog, GreyboxKit.CharacterMaterial(), catalog.Preset(preset), true);

                var roommate = root.AddComponent<Roommate>();
                roommate.Configure(session, balance, nameKey, lines, seat, bed, body, catalog.Preset(preset), catalog.Preset(girlPreset));
                EditorUtility.SetDirty(roommate);
            }
        }
    }
}
