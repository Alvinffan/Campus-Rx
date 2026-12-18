using CampusRx.Core;
using CampusRx.Interactions;
using UnityEngine;

namespace CampusRx.Editor.Campus
{
    /// <summary>Teaching building (教学楼 / 求知楼, Reference/教学楼*, 教室.jpeg).</summary>
    internal static class TeachingBuilding
    {
        /// <summary>Outside of the building. Return false to keep the default windowed facade shell.</summary>
        public static bool BuildExterior(ExteriorContext ctx) => false;

        /// <summary>EditorBridge: call CampusRx.Editor.Campus.TeachingBuilding.Preview → Temp/EditorBridge/preview/teaching_*.png</summary>
        public static void Preview() => CampusRx.Editor.Automation.PreviewKit.Orbit(CampusRx.Editor.Automation.PreviewKit.Begin("teaching", interior: true), "teaching");

        /// <summary>Inside of the building (props, interactions). Building-local: +Z = door wall, origin = ground-floor centre.</summary>
        public static void BuildInterior(InteriorContext ctx) =>
            BuildClassroom(ctx.props, ctx.spec.id, ctx.w, ctx.d, ctx.balance, ctx.save, ctx.matProp);

        static void BuildClassroom(Transform props, string placeId, float w, float d, InteractionBalance balance,
            SaveService save, Material matProp)
        {
            var wood = GreyboxKit.LoadOrCreateMaterial("M_Class_DeskTop", new Color(0.79f, 0.64f, 0.48f));
            var woodDark = GreyboxKit.LoadOrCreateMaterial("M_Class_DeskFront", new Color(0.66f, 0.51f, 0.37f));
            var chair = GreyboxKit.LoadOrCreateMaterial("M_Class_Chair", new Color(0.44f, 0.51f, 0.57f));
            var metal = GreyboxKit.LoadOrCreateMaterial("M_Prop_Metal", new Color(0.25f, 0.27f, 0.28f));
            var board = GreyboxKit.LoadOrCreateMaterial("M_Class_Blackboard", new Color(0.24f, 0.34f, 0.29f));
            var frame = GreyboxKit.LoadOrCreateMaterial("M_Class_BoardFrame", new Color(0.54f, 0.46f, 0.38f));
            GreyboxKit.LocalBlock(props, "Lectern", new Vector3(0f, 0.55f, -d * 0.5f + 2.2f), new Vector3(1.6f, 1.1f, 0.7f), matProp);
            GreyboxKit.LocalBlock(props, "Lectern_Top", new Vector3(0f, 1.12f, -d * 0.5f + 2.2f), new Vector3(1.7f, 0.05f, 0.78f), wood, collider: false);
            GreyboxKit.LocalBlock(props, "Blackboard_Frame", new Vector3(0f, 1.8f, -d * 0.5f + 0.33f), new Vector3(8.2f, 1.8f, 0.08f), frame, collider: false);
            GreyboxKit.LocalBlock(props, "Blackboard", new Vector3(0f, 1.8f, -d * 0.5f + 0.37f), new Vector3(8f, 1.6f, 0.04f), board, collider: false);
            GreyboxKit.PlaceCharacter(props, "Teacher_Pharma", new Vector3(0.4f, 0f, -d * 0.5f + 1.35f), 0f, "teacher_pharma");
            for (int row = 0; row < 2; row++)
                for (int col = 0; col < 4; col++)
                {
                    var c = new Vector3(-6f + col * 4f, 0f, -2f + row * 3.5f);
                    // Invisible interaction/collision volume; the visible desk is built from parts around it.
                    var desk = GreyboxKit.LocalBlock(props, $"Desk_{row}_{col}", c + Vector3.up * 0.38f, new Vector3(1.4f, 0.75f, 0.6f), wood);
                    desk.GetComponent<Renderer>().enabled = false;
                    CampusStage2Content.AddSeat(desk, placeId, balance, save);
                    GreyboxKit.LocalBlock(props, $"Desk_{row}_{col}_Top", c + new Vector3(0f, 0.74f, 0f), new Vector3(1.4f, 0.04f, 0.6f), wood, collider: false);
                    GreyboxKit.LocalBlock(props, $"Desk_{row}_{col}_Front", c + new Vector3(0f, 0.55f, -0.27f), new Vector3(1.4f, 0.34f, 0.04f), woodDark, collider: false);
                    GreyboxKit.LocalBlock(props, $"Desk_{row}_{col}_Shelf", c + new Vector3(0f, 0.5f, 0f), new Vector3(1.36f, 0.03f, 0.5f), woodDark, collider: false);
                    foreach (float x in new[] { -0.66f, 0.66f })
                        GreyboxKit.LocalBlock(props, $"Desk_{row}_{col}_Leg", c + new Vector3(x, 0.36f, 0f), new Vector3(0.05f, 0.72f, 0.55f), metal, collider: false);
                    // Bench seat with a blue-grey back, behind the desk (students face -z, the blackboard).
                    GreyboxKit.LocalBlock(props, $"Desk_{row}_{col}_Seat", c + new Vector3(0f, 0.44f, 0.6f), new Vector3(1.3f, 0.04f, 0.36f), chair, collider: false);
                    GreyboxKit.LocalBlock(props, $"Desk_{row}_{col}_Back", c + new Vector3(0f, 0.72f, 0.78f), new Vector3(1.3f, 0.4f, 0.04f), chair, collider: false);
                    foreach (float x in new[] { -0.6f, 0.6f })
                        GreyboxKit.LocalBlock(props, $"Desk_{row}_{col}_SeatLeg", c + new Vector3(x, 0.22f, 0.65f), new Vector3(0.04f, 0.44f, 0.3f), metal, collider: false);
                }
        }
    }
}
