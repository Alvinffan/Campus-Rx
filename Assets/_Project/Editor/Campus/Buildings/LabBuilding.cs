using CampusRx.Core;
using CampusRx.Interactions;
using UnityEngine;

namespace CampusRx.Editor.Campus
{
    /// <summary>Lab building (实验楼, Reference/实验楼*, 实验室.jpeg).</summary>
    internal static class LabBuilding
    {
        /// <summary>Outside of the building. Return false to keep the default windowed facade shell.</summary>
        public static bool BuildExterior(ExteriorContext ctx) => false;

        /// <summary>EditorBridge: call CampusRx.Editor.Campus.LabBuilding.Preview → Temp/EditorBridge/preview/lab_*.png</summary>
        public static void Preview() => CampusRx.Editor.Automation.PreviewKit.Orbit(CampusRx.Editor.Automation.PreviewKit.Begin("lab", interior: true), "lab");

        /// <summary>Inside of the building (props, interactions). Building-local: +Z = door wall, origin = ground-floor centre.</summary>
        public static void BuildInterior(InteriorContext ctx) =>
            BuildLab(ctx.props, ctx.spec.id, ctx.w, ctx.d, ctx.balance, ctx.save, ctx.matCounter);

        static void BuildLab(Transform props, string placeId, float w, float d, InteractionBalance balance,
            SaveService save, Material matCounter)
        {
            for (int i = 0; i < 2; i++)
            {
                var bench = GreyboxKit.LocalBlock(props, $"LabBench_{i}", new Vector3(-4f + i * 8f, 0.45f, 0f), new Vector3(3.5f, 0.9f, 1.2f), matCounter);
                CampusStage2Content.AddSeat(bench, placeId, balance, save);
            }
            GreyboxKit.LocalBlock(props, "FumeHood", new Vector3(0f, 1.1f, -d * 0.5f + 1.2f), new Vector3(3f, 2.2f, 1.2f), matCounter);
            GreyboxKit.PlaceCharacter(props, "Teacher_Lab", new Vector3(2.4f, 0f, -d * 0.5f + 2.2f), 0f, "teacher_lab");
            GreyboxKit.PlaceCharacter(props, "Lab_Partner", new Vector3(4f, 0f, 1.1f), 180f, "lab_partner");
        }
    }
}
