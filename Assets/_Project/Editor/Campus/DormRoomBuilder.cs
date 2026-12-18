using System.Collections.Generic;
using UnityEngine;

namespace CampusRx.Editor.Campus
{
    /// <summary>
    /// The player's 四人间 (Reference/宿舍3.jpeg): a narrow room with two 上床下桌 units on each side
    /// (white loft-bed frame, wooden desk and shelves underneath, wardrobe at the door end), a central aisle,
    /// and a balcony behind a sliding glass door with green curtains. Built inside the dorm's hollow ground
    /// floor, against the back wall, door facing the building entrance. All sizes in metres, building-local
    /// space (+Z = the building's door wall).
    /// </summary>
    internal static class DormRoomBuilder
    {
        // Room interior (without balcony). Real rooms are ~3.4 x 6.5 m.
        const float RoomWidth = 3.4f;
        const float RoomDepth = 6.2f;
        const float BalconyDepth = 1.5f;
        const float Wall = 0.12f;
        const float DoorWidth = 0.95f;
        const float DoorHeight = 2.1f;

        // 上床下桌 unit.
        const float UnitWidth = 0.95f;   // from the side wall into the room
        const float UnitLength = 2.0f;   // along the wall
        const float BedDeck = 1.75f;     // underside of the mattress
        const float DeskTop = 0.75f;
        const float WardrobeLength = 0.6f;

        public struct Mats
        {
            public Material frame, wood, mattress, curtain, wall, floor, glass, bedding;
        }

        public static Mats LoadMats() => new Mats
        {
            frame = GreyboxKit.LoadOrCreateMaterial("M_Dorm_Frame", new Color(0.93f, 0.93f, 0.91f)),
            wood = GreyboxKit.LoadOrCreateMaterial("M_Dorm_Wood", new Color(0.86f, 0.75f, 0.58f)),
            mattress = GreyboxKit.LoadOrCreateMaterial("M_Dorm_Mattress", new Color(0.80f, 0.82f, 0.86f)),
            curtain = GreyboxKit.LoadOrCreateMaterial("M_Dorm_Curtain", new Color(0.55f, 0.72f, 0.62f)),
            wall = GreyboxKit.LoadOrCreateMaterial("M_Dorm_Wall", new Color(0.95f, 0.95f, 0.93f)),
            floor = GreyboxKit.LoadOrCreateMaterial("M_Dorm_Floor", new Color(0.84f, 0.80f, 0.74f)),
            glass = GreyboxKit.LoadOrCreateMaterial("M_Dorm_Glass", new Color(0.62f, 0.78f, 0.86f)),
            bedding = GreyboxKit.LoadOrCreateMaterial("M_Dorm_BedCurtain", new Color(0.12f, 0.22f, 0.42f)),
        };

        /// <returns>The player's ladder (gets the Bed component) and the wake point in the aisle in front of it.</returns>
        public struct Result
        {
            public GameObject ladder;
            public Transform wakePoint;
            /// <summary>Seat (at the desk) and bed (on the mattress) points of the three roommates' units.</summary>
            public List<(Transform seat, Transform bed)> roommateSpots;
            /// <summary>The wardrobe on the player's side and the aisle point in front of it.</summary>
            public GameObject wardrobe;
            public Transform wardrobePoint;
        }

        public static Result Build(Transform props, float w, float d, float storeyHeight, float wallThickness, Mats m)
        {
            float h = storeyHeight - 0.02f;
            // Room centre: left part of the building, against the back wall.
            float innerBack = -d * 0.5f + wallThickness;
            float roomX = -w * 0.5f + wallThickness + Wall + RoomWidth * 0.5f;
            float balconyBackZ = innerBack;
            float balconyFrontZ = balconyBackZ + BalconyDepth;      // sliding-door wall
            float roomBackZ = balconyFrontZ + Wall;
            float roomFrontZ = roomBackZ + RoomDepth;               // corridor wall with the door
            var room = new GameObject("DormRoom_404").transform;
            room.SetParent(props, false);

            float halfW = RoomWidth * 0.5f;
            float left = roomX - halfW, right = roomX + halfW;
            float midZ = (roomBackZ + roomFrontZ) * 0.5f;

            // Floor, side walls (the left one sits against the building wall), front wall with a door.
            GreyboxKit.LocalBlock(room, "Floor", new Vector3(roomX, 0.015f, (balconyBackZ + roomFrontZ) * 0.5f),
                new Vector3(RoomWidth, 0.02f, roomFrontZ - balconyBackZ), m.floor, collider: false);
            GreyboxKit.LocalBlock(room, "Wall_Left", new Vector3(left - Wall * 0.5f, h * 0.5f, (balconyBackZ + roomFrontZ) * 0.5f),
                new Vector3(Wall, h, roomFrontZ - balconyBackZ + Wall), m.wall);
            GreyboxKit.LocalBlock(room, "Wall_Right", new Vector3(right + Wall * 0.5f, h * 0.5f, (balconyBackZ + roomFrontZ) * 0.5f),
                new Vector3(Wall, h, roomFrontZ - balconyBackZ + Wall), m.wall);
            WallWithOpening(room, "Wall_Front", roomX, roomFrontZ + Wall * 0.5f, RoomWidth + Wall * 2f, h, DoorWidth, DoorHeight, m.wall);
            // The door itself, swung open against the wall.
            GreyboxKit.LocalBlock(room, "Door", new Vector3(roomX + DoorWidth * 0.5f + 0.03f, DoorHeight * 0.5f, roomFrontZ - DoorWidth * 0.5f),
                new Vector3(0.05f, DoorHeight, DoorWidth), m.wood, collider: false);

            // Balcony wall with an open sliding glass door, curtains drawn to the sides.
            float glassWidth = 1.7f;
            WallWithOpening(room, "Wall_Balcony", roomX, balconyFrontZ + Wall * 0.5f, RoomWidth, h, glassWidth, 2.3f, m.wall);
            GreyboxKit.LocalBlock(room, "SlidingDoor_Glass", new Vector3(roomX - glassWidth * 0.25f, 1.15f, balconyFrontZ + Wall + 0.03f),
                new Vector3(glassWidth * 0.5f, 2.3f, 0.03f), m.glass, collider: false);
            GreyboxKit.LocalBlock(room, "Curtain_L", new Vector3(roomX - glassWidth * 0.5f - 0.1f, 1.3f, roomBackZ + 0.08f),
                new Vector3(0.45f, 2.6f, 0.08f), m.curtain, collider: false);
            GreyboxKit.LocalBlock(room, "Curtain_R", new Vector3(roomX + glassWidth * 0.5f + 0.1f, 1.3f, roomBackZ + 0.08f),
                new Vector3(0.45f, 2.6f, 0.08f), m.curtain, collider: false);
            // Balcony: railing + window band on the building's outer wall, a drying rack.
            GreyboxKit.LocalBlock(room, "Balcony_Railing", new Vector3(roomX, 0.55f, balconyBackZ + 0.08f), new Vector3(RoomWidth, 1.1f, 0.1f), m.frame);
            GreyboxKit.LocalBlock(room, "Balcony_Window", new Vector3(roomX, 1.9f, balconyBackZ + 0.02f), new Vector3(RoomWidth - 0.2f, 1.4f, 0.02f), m.glass, collider: false);
            GreyboxKit.LocalBlock(room, "Balcony_Sink", new Vector3(right - 0.3f, 0.42f, balconyBackZ + BalconyDepth * 0.5f), new Vector3(0.5f, 0.84f, 0.6f), m.frame);
            GreyboxKit.LocalBlock(room, "Drying_Rod", new Vector3(roomX, 2.5f, balconyBackZ + BalconyDepth * 0.5f), new Vector3(RoomWidth - 0.3f, 0.04f, 0.04f), m.frame, collider: false);

            // Air conditioner above the balcony door, ceiling light strip.
            GreyboxKit.LocalBlock(room, "AirConditioner", new Vector3(roomX, h - 0.45f, roomBackZ + 0.15f), new Vector3(0.9f, 0.3f, 0.22f), m.frame, collider: false);
            GreyboxKit.LocalBlock(room, "Ceiling_Light", new Vector3(roomX, h - 0.05f, midZ), new Vector3(0.12f, 0.04f, 1.2f), m.frame, collider: false);
            var lightGo = new GameObject("Room_Light");
            lightGo.transform.SetParent(room, false);
            lightGo.transform.localPosition = new Vector3(roomX, h - 0.4f, midZ);
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Point;
            light.range = 6f;
            light.intensity = 3f;
            light.color = new Color(1f, 0.97f, 0.92f);
            light.shadows = LightShadows.None;

            // Two units per side: the balcony-end unit first, then the door-end unit, then a wardrobe.
            GameObject playerLadder = null, playerWardrobe = null;
            var spots = new List<(Transform seat, Transform bed)>();
            int index = 0;
            foreach (float side in new[] { -1f, 1f })
            {
                float wallX = side < 0f ? left : right;
                float unitX = wallX - side * UnitWidth * 0.5f;
                for (int u = 0; u < 2; u++)
                {
                    float z0 = roomBackZ + 0.05f + u * UnitLength;
                    // Player's bed: door-end unit on the left, like the photo's foreground.
                    var ladder = BuildUnit(room, $"Unit_{index}", unitX, z0 + UnitLength * 0.5f, side, m, index);
                    if (side < 0f && u == 1)
                    {
                        playerLadder = ladder;
                        ladder.name = "Ladder_Player";
                    }
                    else
                    {
                        var unitT = ladder.transform.parent;
                        spots.Add((unitT.Find("SeatPoint"), unitT.Find("BedPoint")));
                    }
                    index++;
                }
                float wz = roomBackZ + 0.05f + 2f * UnitLength + WardrobeLength * 0.5f;
                var wardrobe = GreyboxKit.LocalBlock(room, $"Wardrobe_{(side < 0f ? "L" : "R")}", new Vector3(unitX, 1.0f, wz),
                    new Vector3(UnitWidth, 2.0f, WardrobeLength), m.wood);
                if (side < 0f) playerWardrobe = wardrobe;
            }

            var wake = new GameObject("WakePoint").transform;
            wake.SetParent(room, false);
            var lp = playerLadder.transform.localPosition;
            wake.localPosition = new Vector3(roomX, 0.05f, lp.z - 0.4f);
            var wp = new GameObject("WardrobePoint").transform;
            wp.SetParent(room, false);
            wp.localPosition = new Vector3(roomX, 0.05f, playerWardrobe.transform.localPosition.z);
            return new Result { ladder = playerLadder, wakePoint = wake, roommateSpots = spots, wardrobe = playerWardrobe, wardrobePoint = wp };
        }

        static readonly Color[] BeddingFallback =
        {
            new Color(0.49f, 0.61f, 0.71f), new Color(0.85f, 0.72f, 0.69f), new Color(0.49f, 0.60f, 0.45f), new Color(0.79f, 0.55f, 0.48f),
        };
        static readonly Color[] BookFallback =
        {
            new Color(0.71f, 0.34f, 0.29f), new Color(0.42f, 0.56f, 0.68f), new Color(0.84f, 0.70f, 0.37f), new Color(0.49f, 0.60f, 0.45f),
        };

        /// <returns>The unit's ladder.</returns>
        static GameObject BuildUnit(Transform room, string name, float x, float z, float side, Mats m, int index)
        {
            var unit = new GameObject(name).transform;
            unit.SetParent(room, false);
            float halfL = UnitLength * 0.5f, halfW = UnitWidth * 0.5f;
            float aisleX = x + (side < 0f ? halfW : -halfW); // edge towards the aisle (side = -1: left wall)
            float wallX = x + (side < 0f ? -halfW : halfW);

            // Frame posts at the aisle-side corners, the deck, mattress, guard rail and bed curtain.
            foreach (float dz in new[] { -halfL + 0.03f, halfL - 0.03f })
                GreyboxKit.LocalBlock(unit, "Post", new Vector3(aisleX, (BedDeck + 0.5f) * 0.5f, z + dz), new Vector3(0.05f, BedDeck + 0.5f, 0.05f), m.frame);
            GreyboxKit.LocalBlock(unit, "Deck", new Vector3(x, BedDeck, z), new Vector3(UnitWidth, 0.08f, UnitLength), m.frame);
            GreyboxKit.LocalBlock(unit, "Mattress", new Vector3(x, BedDeck + 0.12f, z), new Vector3(UnitWidth - 0.08f, 0.14f, UnitLength - 0.1f), m.mattress, collider: false);
            GreyboxKit.LocalBlock(unit, "GuardRail", new Vector3(aisleX, BedDeck + 0.32f, z - 0.25f), new Vector3(0.04f, 0.08f, UnitLength - 0.6f), m.frame, collider: false);
            // Every bed is someone's own: its own curtain/quilt colour (scene sheet: 每个床位的被子和桌面摆设不同).
            var own = GreyboxKit.LoadOrCreateMaterial($"M_Dorm_Bedding_{index % 4}", BeddingFallback[index % 4]);
            var linen = GreyboxKit.LoadOrCreateMaterial("M_Dorm_Linen", new Color(0.90f, 0.89f, 0.85f));
            GreyboxKit.LocalBlock(unit, "BedCurtain", new Vector3(aisleX + (side < 0f ? -0.02f : 0.02f), BedDeck + 0.75f, z + 0.2f),
                new Vector3(0.02f, 0.75f, UnitLength - 0.5f), own, collider: false);
            GreyboxKit.LocalBlock(unit, "Quilt", new Vector3(x, BedDeck + 0.23f, z + 0.25f), new Vector3(UnitWidth - 0.16f, 0.09f, UnitLength - 0.75f), own, collider: false);
            GreyboxKit.LocalBlock(unit, "Quilt_Fold", new Vector3(x, BedDeck + 0.29f, z - halfL + 0.72f), new Vector3(UnitWidth - 0.14f, 0.05f, 0.22f), linen, collider: false);
            GreyboxKit.LocalBlock(unit, "Pillow", new Vector3(x, BedDeck + 0.25f, z - halfL + 0.32f), new Vector3(0.5f, 0.1f, 0.32f), linen, collider: false);

            // Desk along the wall, shelves above it, a chair in the aisle.
            float deskDepth = 0.6f;
            float deskX = wallX + (side < 0f ? deskDepth * 0.5f : -deskDepth * 0.5f);
            GreyboxKit.LocalBlock(unit, "Desk", new Vector3(deskX, DeskTop - 0.02f, z), new Vector3(deskDepth, 0.04f, UnitLength - 0.1f), m.wood);
            GreyboxKit.LocalBlock(unit, "Desk_Drawers", new Vector3(deskX, (DeskTop - 0.04f) * 0.5f, z + halfL - 0.25f), new Vector3(deskDepth - 0.05f, DeskTop - 0.04f, 0.4f), m.wood);
            float shelfX = wallX + (side < 0f ? 0.14f : -0.14f);
            GreyboxKit.LocalBlock(unit, "Shelf", new Vector3(shelfX, 1.3f, z), new Vector3(0.28f, 0.03f, UnitLength - 0.2f), m.wood, collider: false);
            GreyboxKit.LocalBlock(unit, "Shelf_Back", new Vector3(wallX + (side < 0f ? 0.01f : -0.01f), 1.2f, z), new Vector3(0.02f, 0.9f, UnitLength - 0.1f), m.wood, collider: false);
            // Desk-top clutter, different per bed: books on the shelf, a laptop or a stack of textbooks.
            var rng = new System.Random(31 + index * 7);
            float bookZ = z - halfL + 0.25f;
            for (int b = 0, n = 3 + rng.Next(4); b < n; b++)
            {
                float bh = 0.18f + 0.08f * (float)rng.NextDouble(), bw = 0.04f + 0.03f * (float)rng.NextDouble();
                var bookMat = GreyboxKit.LoadOrCreateMaterial($"M_Dorm_Book_{rng.Next(4)}", BookFallback[b % 4]);
                GreyboxKit.LocalBlock(unit, "Book", new Vector3(shelfX, 1.315f + bh * 0.5f, bookZ), new Vector3(0.2f, bh, bw), bookMat, collider: false);
                bookZ += bw + 0.01f;
            }
            var dark = GreyboxKit.LoadOrCreateMaterial("M_Dorm_Laptop", new Color(0.23f, 0.25f, 0.27f));
            if (index % 2 == 0)
            {
                float lx = deskX + (side < 0f ? 0.05f : -0.05f);
                GreyboxKit.LocalBlock(unit, "Laptop_Base", new Vector3(lx, DeskTop + 0.01f, z - 0.3f), new Vector3(0.24f, 0.02f, 0.34f), dark, collider: false);
                GreyboxKit.LocalBlock(unit, "Laptop_Screen", new Vector3(wallX + (side < 0f ? 0.1f : -0.1f), DeskTop + 0.13f, z - 0.3f), new Vector3(0.02f, 0.24f, 0.34f), dark, collider: false);
            }
            else
                GreyboxKit.LocalBlock(unit, "Textbooks", new Vector3(deskX, DeskTop + 0.06f, z - 0.4f), new Vector3(0.26f, 0.12f, 0.2f),
                    GreyboxKit.LoadOrCreateMaterial("M_Dorm_Book_2", BookFallback[2]), collider: false);
            float chairX = aisleX + (side < 0f ? -0.05f : 0.05f);
            var chairPos = new Vector3(chairX - (side < 0f ? 0.2f : -0.2f), 0.23f, z - 0.3f);
            GreyboxKit.LocalBlock(unit, "Chair", chairPos, new Vector3(0.42f, 0.45f, 0.42f), m.frame, collider: false);
            // Where a roommate sits (facing the desk / wall) and sleeps (on the mattress, head to the wall end).
            var seat = new GameObject("SeatPoint").transform;
            seat.SetParent(unit, false);
            seat.localPosition = new Vector3(chairPos.x, 0f, chairPos.z);
            seat.localRotation = Quaternion.Euler(0f, side < 0f ? -90f : 90f, 0f);
            var bedPoint = new GameObject("BedPoint").transform;
            bedPoint.SetParent(unit, false);
            bedPoint.localPosition = new Vector3(x, BedDeck + 0.2f, z);

            // Ladder at the door end of the bed (this is where you "go to bed").
            var ladder = new GameObject("Ladder");
            ladder.transform.SetParent(unit, false);
            ladder.transform.localPosition = new Vector3(aisleX + (side < 0f ? 0.18f : -0.18f), 0f, z + halfL - 0.05f);
            float ladderH = BedDeck + 0.1f;
            foreach (float dx in new[] { -0.17f, 0.17f })
                GreyboxKit.LocalBlock(ladder.transform, "Rail", new Vector3(dx, ladderH * 0.5f, 0f), new Vector3(0.035f, ladderH, 0.035f), m.frame, collider: false);
            for (int r = 1; r <= 4; r++)
                GreyboxKit.LocalBlock(ladder.transform, "Rung", new Vector3(0f, r * ladderH / 5f, 0f), new Vector3(0.34f, 0.03f, 0.05f), m.frame, collider: false);
            return ladder;
        }

        /// <summary>A wall across X centred at (cx, z) with a centred opening.</summary>
        static void WallWithOpening(Transform parent, string name, float cx, float z, float width, float h, float openWidth, float openHeight, Material mat)
        {
            float side = (width - openWidth) * 0.5f;
            GreyboxKit.LocalBlock(parent, $"{name}_L", new Vector3(cx - openWidth * 0.5f - side * 0.5f, h * 0.5f, z), new Vector3(side, h, Wall), mat);
            GreyboxKit.LocalBlock(parent, $"{name}_R", new Vector3(cx + openWidth * 0.5f + side * 0.5f, h * 0.5f, z), new Vector3(side, h, Wall), mat);
            GreyboxKit.LocalBlock(parent, $"{name}_Top", new Vector3(cx, (openHeight + h) * 0.5f, z), new Vector3(openWidth, h - openHeight, Wall), mat);
        }
    }
}
