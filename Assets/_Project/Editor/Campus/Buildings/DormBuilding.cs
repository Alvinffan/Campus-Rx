using CampusRx.Core;
using CampusRx.Interactions;
using UnityEngine;

namespace CampusRx.Editor.Campus
{
    /// <summary>The player's dorm building (宿舍楼, Reference/宿舍1-3): shell, facade, corridor, staircase and rooms.</summary>
    internal static class DormBuilding
    {
        /// <summary>Narrowest room (m) that still fits the bunk-desk + wardrobe layout of DormRoomBuilder.</summary>
        const float MinFurnishedRoomWidth = 3.2f;

        /// <summary>Outside + architecture (DormShell): every floor windowed, floors 1-3 walkable.</summary>
        public static bool BuildExterior(ExteriorContext ctx)
        {
            DormShell.Build(ctx);
            return true;
        }

        /// <summary>EditorBridge: call CampusRx.Editor.Campus.DormBuilding.Preview → Temp/EditorBridge/preview/dorm_a_*.png</summary>
        public static void Preview()
        {
            var root = CampusRx.Editor.Automation.PreviewKit.Begin("dorm_a", interior: true);
            if (root == null) return;
            CampusRx.Editor.Automation.PreviewKit.Orbit(root, "dorm_a");
            var layout = UnityEditor.AssetDatabase.LoadAssetAtPath<CampusLayout>(OsmCampusBuilder.LayoutPath);
            var spec = System.Array.Find(layout.buildings, s => s.id == "dorm_a");
            var L = new DormLayout(spec.size.x, spec.size.y, layout.floorHeight, spec.floors);
            Vector3 W(float x, float y, float z) => root.TransformPoint(new Vector3(x, y, z));
            float y2 = L.Y(DormLayout.PlayerLevel), cz = (L.zCorr + L.zFront) * 0.5f, rx = L.RoomCx(DormLayout.PlayerRoom);
            void Shot(Vector3 a, Vector3 b, string n) => CampusRx.Editor.Automation.PreviewKit.Shoot(a, b, n, 70f);
            Shot(W(L.x0 + 0.6f, y2 + 1.5f, cz), W(L.x1, y2 + 1.2f, cz), "dorm_corridor");
            Shot(W(rx, y2 + 1.6f, L.zRoomFront - 0.3f), W(rx, y2 + 1.1f, L.zRoomBack), "dorm_room309");
            Shot(W(rx + 1.2f, y2 + 2.3f, L.zRoomBack + 1.0f), W(rx - 1.0f, y2 + 0.8f, L.zRoomFront - 1f), "dorm_room309_back");
            Shot(W(L.RoomX0(0) + 0.5f, y2 + 1.5f, L.zBack + 1.3f), W(L.RoomX1(0), y2 + 0.8f, L.zBack + 0.5f), "dorm_balcony_bath");
            Shot(W(L.x1 - DormLayout.StairWidth - 1.5f, 1.5f, L.zFront - 0.3f), W(L.LaneA, 1.5f, L.zLandingFront), "dorm_stairs");
            Shot(W(0f, 1.6f, L.zFront - 0.5f), W(0f, 1.2f, L.zBack), "dorm_lobby");
            Shot(W(rx, y2 + 1.5f, -L.d * 0.5f - 6f), W(rx, y2 + 1.5f, L.zBack), "dorm_back_close");
        }

        /// <summary>Inside of the building (furniture, interactions). Building-local: +Z = door wall, origin = ground-floor centre.</summary>
        public static void BuildInterior(InteriorContext ctx)
        {
            var L = new DormLayout(ctx.w, ctx.d, ctx.storeyHeight, ctx.spec.floors);
            var mats = DormRoomBuilder.LoadMats();
            DormRoomBuilder.Result player = default;
            bool playerDorm = ctx.spec.id == ctx.playerDormId;
            // Other dorms: walk-in lobby, corridor and stairs; rooms only when there is space for the four-bed layout.
            if (!playerDorm && L.roomW < MinFurnishedRoomWidth) return;
            for (int lv = 1; lv < DormLayout.HollowLevels; lv++)
                for (int i = 0; i < DormLayout.RoomsPerFloor; i++)
                {
                    if (!DormLayout.Enterable(lv, i)) continue;
                    var r = DormRoomBuilder.Build(ctx.props, L, lv, i, mats);
                    if (lv == DormLayout.PlayerLevel && i == DormLayout.PlayerRoom) player = r;
                }
            if (playerDorm) SetupPlayerRoom(ctx, player);
        }

        static void SetupPlayerRoom(InteriorContext ctx, DormRoomBuilder.Result room)
        {
            RoommateSetup.Build(ctx.props, room.roommateSpots, ctx.balance, ctx.session);
            DormChoresSetup.Build(ctx, room);
            if (room.wardrobe != null)
            {
                // The view is attached later by WardrobeSetup (it needs the player and input actions).
                var wardrobe = room.wardrobe.AddComponent<CampusRx.Characters.Wardrobe>();
                GreyboxKit.SetRef(wardrobe, "interactionPoint", room.wardrobePoint);
            }
            var component = room.ladder.AddComponent<Bed>();
            GreyboxKit.SetRef(component, "balance", ctx.balance);
            GreyboxKit.SetRef(component, "saveService", ctx.save);
            GreyboxKit.SetRef(component, "wakePoint", room.wakePoint);
            CampusStage2Content.SetString(component, "placeId", ctx.spec.id);
            CampusStage2Content.SetFloat(component, "wakeYaw", ctx.spec.yaw); // wake up facing the door
        }
    }
}
