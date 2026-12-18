using System.Collections.Generic;
using UnityEngine;

namespace CampusRx.Editor.Campus
{
    /// <summary>
    /// Furniture of a 四人间 (Reference/宿舍1.webp, 宿舍3.jpeg): two 上床下桌 units on each side (white loft-bed
    /// frame, wooden desk and shelves underneath), wardrobes, a wide central aisle, green curtains at the balcony
    /// door, air conditioner and ceiling light. The room shell (walls, doors, balcony, bathroom) is built by
    /// <see cref="DormShell"/>; this only fills the room rectangle from <see cref="DormLayout"/>.
    /// All sizes in metres, building-local space (+Z = corridor / door side).
    /// </summary>
    internal static class DormRoomBuilder
    {
        // 上床下桌 unit.
        const float UnitWidth = 1.0f;    // from the side wall into the room
        const float UnitLength = 2.1f;   // along the wall
        const float BedDeck = 1.75f;     // underside of the mattress
        const float DeskTop = 0.75f;
        const float WardrobeLength = 0.9f;
        const float BackGap = 0.9f;      // free floor in front of the balcony door

        public struct Mats
        {
            public Material frame, wood, mattress, curtain, wall, floor, glass, bedding;
        }

        public static Mats LoadMats() => new Mats
        {
            frame = GreyboxKit.LoadOrCreateMaterial("M_Dorm_BedWhite", new Color(0.95f, 0.95f, 0.94f)),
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
            public Transform room;
            public GameObject ladder;
            public Transform wakePoint;
            /// <summary>Seat (at the desk) and bed (on the mattress) points of the three roommates' units.</summary>
            public List<(Transform seat, Transform bed)> roommateSpots;
            /// <summary>The wardrobe on the player's side and the aisle point in front of it.</summary>
            public GameObject wardrobe;
            public Transform wardrobePoint;
        }

        public static Result Build(Transform props, DormLayout L, int level, int index, Mats m)
        {
            int number = L.RoomNumber(level, index);
            var room = new GameObject($"DormRoom_{number}").transform;
            room.SetParent(props, false);
            room.localPosition = new Vector3(0f, L.Y(level), 0f);
            float left = L.RoomX0(index), right = L.RoomX1(index), roomX = L.RoomCx(index);
            float back = L.zRoomBack, front = L.zRoomFront, h = L.h - DormLayout.Slab;
            float midZ = (back + front) * 0.5f;

            // Curtains drawn to the sides of the balcony door, air conditioner above it, ceiling light.
            float gx0 = left + 0.35f, gx1 = Mathf.Min(right - DormLayout.BathWidth - DormLayout.Partition - 0.35f, gx0 + 1.8f);
            GreyboxKit.LocalBlock(room, "Curtain_L", new Vector3(gx0 - 0.05f, 1.3f, back + 0.08f), new Vector3(0.45f, 2.6f, 0.08f), m.curtain, collider: false);
            GreyboxKit.LocalBlock(room, "Curtain_R", new Vector3(gx1 + 0.12f, 1.3f, back + 0.08f), new Vector3(0.45f, 2.6f, 0.08f), m.curtain, collider: false);
            GreyboxKit.LocalBlock(room, "Curtain_Rail", new Vector3((gx0 + gx1) * 0.5f, 2.62f, back + 0.08f), new Vector3(gx1 - gx0 + 0.8f, 0.04f, 0.04f), m.frame, collider: false);
            GreyboxKit.LocalBlock(room, "AirConditioner", new Vector3(roomX + 0.6f, h - 0.45f, back + 0.13f), new Vector3(0.95f, 0.3f, 0.22f), m.frame, collider: false);
            var panel = GreyboxKit.LoadOrCreateMaterial("M_Dorm_LightPanel", Color.white);
            GreyboxKit.LocalBlock(room, "Ceiling_Light", new Vector3(roomX, h - 0.03f, midZ - 1.5f), new Vector3(0.14f, 0.04f, 1.3f), panel, collider: false);
            GreyboxKit.LocalBlock(room, "Ceiling_Light_2", new Vector3(roomX, h - 0.03f, midZ + 1.8f), new Vector3(0.14f, 0.04f, 1.3f), panel, collider: false);
            foreach (float lz in new[] { midZ - 1.8f, midZ + 2.4f })
            {
                var lightGo = new GameObject("Room_Light");
                lightGo.transform.SetParent(room, false);
                lightGo.transform.localPosition = new Vector3(roomX, h - 0.5f, lz);
                var light = lightGo.AddComponent<Light>();
                light.type = LightType.Point;
                light.range = 7f;
                light.intensity = 2.6f;
                light.color = new Color(1f, 0.97f, 0.92f);
                light.shadows = LightShadows.None;
            }

            // Two units per side from the balcony end, then two wardrobes (one per person).
            GameObject playerLadder = null, playerWardrobe = null;
            bool isPlayer = level == DormLayout.PlayerLevel && index == DormLayout.PlayerRoom;
            var spots = new List<(Transform seat, Transform bed)>();
            int unitIndex = 0;
            foreach (float side in new[] { -1f, 1f })
            {
                float wallX = side < 0f ? left : right;
                float unitX = wallX - side * UnitWidth * 0.5f;
                for (int u = 0; u < 2; u++)
                {
                    float z0 = back + BackGap + u * UnitLength;
                    var ladder = BuildUnit(room, $"Unit_{unitIndex}", unitX, z0 + UnitLength * 0.5f, side, m, unitIndex + number);
                    if (side < 0f && u == 1)
                    {
                        playerLadder = ladder;
                        if (isPlayer) ladder.name = "Ladder_Player";
                    }
                    else
                    {
                        var unitT = ladder.transform.parent;
                        spots.Add((unitT.Find("SeatPoint"), unitT.Find("BedPoint")));
                    }
                    unitIndex++;
                }
                for (int k = 0; k < 2; k++)
                {
                    float wz = back + BackGap + 2f * UnitLength + WardrobeLength * (k + 0.5f);
                    var wardrobe = GreyboxKit.LocalBlock(room, $"Wardrobe_{(side < 0f ? "L" : "R")}{k}", new Vector3(unitX, 1.05f, wz),
                        new Vector3(UnitWidth, 2.1f, WardrobeLength - 0.02f), m.wood);
                    GreyboxKit.LocalBlock(room, "Wardrobe_Gap", new Vector3(unitX + side * -0.501f, 1.05f, wz), new Vector3(0.01f, 2.0f, 0.02f), m.frame, collider: false);
                    if (side < 0f && k == 0) playerWardrobe = wardrobe;
                }
                // Shoe rack and a bin near the door.
                float rz = back + BackGap + 2f * UnitLength + 2f * WardrobeLength + 0.5f;
                GreyboxKit.LocalBlock(room, "ShoeRack", new Vector3(wallX - side * 0.2f, 0.3f, rz), new Vector3(0.35f, 0.6f, 0.8f), m.frame);
            }
            // Shared folding table in the front part of the aisle.
            var tableZ = front - 2.2f;
            GreyboxKit.LocalBlock(room, "Table", new Vector3(roomX - 0.9f, 0.72f, tableZ), new Vector3(0.8f, 0.04f, 1.2f), m.wood);
            GreyboxKit.LocalBlock(room, "Table_Legs", new Vector3(roomX - 0.9f, 0.35f, tableZ), new Vector3(0.7f, 0.7f, 1.1f), m.frame, collider: false);

            var wake = new GameObject("WakePoint").transform;
            wake.SetParent(room, false);
            wake.localPosition = new Vector3(roomX, 0.05f, room.InverseTransformPoint(playerLadder.transform.position).z - 0.4f);
            var wp = new GameObject("WardrobePoint").transform;
            wp.SetParent(room, false);
            wp.localPosition = new Vector3(roomX, 0.05f, playerWardrobe.transform.localPosition.z);
            return new Result { room = room, ladder = playerLadder, wakePoint = wake, roommateSpots = spots, wardrobe = playerWardrobe, wardrobePoint = wp };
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
                GreyboxKit.LocalBlock(unit, "Post", new Vector3(aisleX, (BedDeck + 0.5f) * 0.5f, z + dz), new Vector3(0.06f, BedDeck + 0.5f, 0.06f), m.frame);
            GreyboxKit.LocalBlock(unit, "Deck", new Vector3(x, BedDeck, z), new Vector3(UnitWidth, 0.1f, UnitLength), m.frame);
            GreyboxKit.LocalBlock(unit, "Mattress", new Vector3(x, BedDeck + 0.12f, z), new Vector3(UnitWidth - 0.08f, 0.14f, UnitLength - 0.1f), m.mattress, collider: false);
            GreyboxKit.LocalBlock(unit, "GuardRail", new Vector3(aisleX, BedDeck + 0.38f, z - 0.25f), new Vector3(0.05f, 0.18f, UnitLength - 0.6f), m.frame, collider: false);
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
            GreyboxKit.LocalBlock(unit, "Shelf_Side", new Vector3(shelfX, 1.25f, z + halfL - 0.08f), new Vector3(0.28f, 0.95f, 0.03f), m.wood, collider: false);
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
            GreyboxKit.LocalBlock(unit, "Chair_Back", chairPos + new Vector3(side < 0f ? 0.2f : -0.2f, 0.4f, 0f), new Vector3(0.04f, 0.4f, 0.42f), m.frame, collider: false);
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
                GreyboxKit.LocalBlock(ladder.transform, "Rail", new Vector3(dx, ladderH * 0.5f, 0f), new Vector3(0.04f, ladderH, 0.04f), m.frame, collider: false);
            for (int r = 1; r <= 4; r++)
                GreyboxKit.LocalBlock(ladder.transform, "Rung", new Vector3(0f, r * ladderH / 5f, 0f), new Vector3(0.34f, 0.03f, 0.05f), m.frame, collider: false);
            return ladder;
        }
    }
}
