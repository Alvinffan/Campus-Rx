using CampusRx.Core;
using CampusRx.Interactions;
using UnityEngine;

namespace CampusRx.Editor.Campus
{
    /// <summary>The player's dorm building (宿舍楼, Reference/宿舍1-3): shell, facade, corridor and rooms.</summary>
    internal static class DormBuilding
    {
        /// <summary>Outside of the building. Return false to keep the default windowed facade shell.</summary>
        public static bool BuildExterior(ExteriorContext ctx) => false;

        /// <summary>EditorBridge: call CampusRx.Editor.Campus.DormBuilding.Preview → Temp/EditorBridge/preview/dorm_a_*.png</summary>
        public static void Preview() => CampusRx.Editor.Automation.PreviewKit.Orbit(CampusRx.Editor.Automation.PreviewKit.Begin("dorm_a", interior: true), "dorm_a");

        /// <summary>Inside of the building (props, interactions). Building-local: +Z = door wall, origin = ground-floor centre.</summary>
        public static void BuildInterior(InteriorContext ctx) =>
            BuildDormRoom(ctx.props, ctx.spec, ctx.w, ctx.d, ctx.storeyHeight, ctx.wallThickness, ctx.balance, ctx.save, ctx.session);

        static void BuildDormRoom(Transform props, BuildingSpec spec, float w, float d, float storeyHeight, float wallThickness,
            InteractionBalance balance, SaveService save, GameSession session)
        {
            var room = DormRoomBuilder.Build(props, w, d, storeyHeight, wallThickness, DormRoomBuilder.LoadMats());
            var ladder = room.ladder;
            var wake = room.wakePoint;
            RoommateSetup.Build(props, room.roommateSpots, balance, session);
            if (room.wardrobe != null)
            {
                // The view is attached later by WardrobeSetup (it needs the player and input actions).
                var wardrobe = room.wardrobe.AddComponent<CampusRx.Characters.Wardrobe>();
                GreyboxKit.SetRef(wardrobe, "interactionPoint", room.wardrobePoint);
            }
            var component = ladder.AddComponent<Bed>();
            GreyboxKit.SetRef(component, "balance", balance);
            GreyboxKit.SetRef(component, "saveService", save);
            GreyboxKit.SetRef(component, "wakePoint", wake);
            CampusStage2Content.SetString(component, "placeId", spec.id);
            CampusStage2Content.SetFloat(component, "wakeYaw", spec.yaw); // wake up facing the door
        }
    }
}
