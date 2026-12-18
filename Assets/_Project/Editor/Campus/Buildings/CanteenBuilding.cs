using CampusRx.Core;
using CampusRx.Interactions;
using UnityEngine;

namespace CampusRx.Editor.Campus
{
    /// <summary>Canteen (食堂, Reference/2食堂*, 食堂内部.jpeg).</summary>
    internal static class CanteenBuilding
    {
        /// <summary>Outside of the building. Return false to keep the default windowed facade shell.</summary>
        public static bool BuildExterior(ExteriorContext ctx) => false;

        /// <summary>EditorBridge: call CampusRx.Editor.Campus.CanteenBuilding.Preview → Temp/EditorBridge/preview/canteen_1_*.png</summary>
        public static void Preview() => CampusRx.Editor.Automation.PreviewKit.Orbit(CampusRx.Editor.Automation.PreviewKit.Begin("canteen_1", interior: true), "canteen_1");

        /// <summary>Inside of the building (props, interactions). Building-local: +Z = door wall, origin = ground-floor centre.</summary>
        public static void BuildInterior(InteriorContext ctx) =>
            BuildCanteen(ctx.props, ctx.w, ctx.d, ctx.balance, ctx.matCounter, ctx.matProp);

        static void BuildCanteen(Transform props, float w, float d, InteractionBalance balance, Material matCounter, Material matProp)
        {
            var counter = GreyboxKit.LocalBlock(props, "Counter", new Vector3(0f, 0.5f, -d * 0.5f + 2.5f), new Vector3(10f, 1f, 1f), matCounter);
            var point = new GameObject("OrderPoint").transform;
            point.SetParent(props, false);
            point.localPosition = new Vector3(0f, 0f, -d * 0.5f + 3.4f);
            var component = counter.AddComponent<CanteenCounter>();
            GreyboxKit.SetRef(component, "balance", balance);
            GreyboxKit.SetRef(component, "interactionPoint", point);
            for (int i = 0; i < 3; i++)
                GreyboxKit.LocalBlock(props, $"Table_{i}", new Vector3(-8f + i * 8f, 0.38f, 3f), new Vector3(3f, 0.75f, 1.2f), matProp);
        }
    }
}
