using UnityEngine;

namespace CampusRx.Editor.Campus
{
    /// <summary>
    /// Plan of the dorm building (宿舍楼), shared by the shell (exterior + architecture) and the interior
    /// (furniture). Building-local metres: +Z = entrance side, origin = ground-floor centre. One corridor along
    /// the front wall, a row of 四人间 behind it (balcony + bathroom at the back face), the staircase at the +X end.
    /// Floors 1..HollowLevels are walkable; the floors above are a closed mass behind the same facade.
    /// </summary>
    internal sealed class DormLayout
    {
        public const float OuterWall = 0.25f, Partition = 0.12f, Slab = 0.2f;
        public const float CorridorDepth = 2.6f, BackZoneDepth = 2.2f, StairWidth = 2.6f, BathWidth = 1.8f;
        public const float DoorWidth = 1.0f, DoorHeight = 2.15f, CorridorCeiling = 3.0f;
        public const int RoomsPerFloor = 5, HollowLevels = 3, StepsPerFlight = 10;
        public const float Tread = 0.28f, LandingDepth = 1.4f;
        /// <summary>The player's room: level 2 (3rd floor), first room from the -X end = 309.</summary>
        public const int PlayerLevel = 2, PlayerRoom = 0;

        public readonly float w, d, h;
        public readonly int floors;
        public readonly float x0, x1, zFront, zCorr, zRoomFront, zBack, zBackZone, zRoomBack, roomW, stairX0;
        public readonly float laneW, zStair, zLandingFront, zLandingBack, rise;

        public DormLayout(float width, float depth, float storey, int floorCount)
        {
            w = width; d = depth; h = storey; floors = Mathf.Max(HollowLevels + 1, floorCount);
            x0 = -w * 0.5f + OuterWall; x1 = w * 0.5f - OuterWall;
            zFront = d * 0.5f - OuterWall;
            zCorr = zFront - CorridorDepth;
            zRoomFront = zCorr - Partition;
            zBack = -d * 0.5f;
            zBackZone = zBack + BackZoneDepth;
            zRoomBack = zBackZone + Partition;
            stairX0 = x1 - StairWidth;
            roomW = (stairX0 - x0 - RoomsPerFloor * Partition) / RoomsPerFloor;
            laneW = (StairWidth - 0.1f) * 0.5f;
            rise = h * 0.5f / StepsPerFlight;
            zStair = zCorr;
            zLandingFront = zStair - (StepsPerFlight - 1) * Tread;
            zLandingBack = zLandingFront - LandingDepth;
        }

        public float Y(int level) => level * h;
        public float RoomX0(int i) => x0 + i * (roomW + Partition);
        public float RoomX1(int i) => RoomX0(i) + roomW;
        public float RoomCx(int i) => RoomX0(i) + roomW * 0.5f;
        public float LaneA => stairX0 + laneW * 0.5f;
        public float LaneB => x1 - laneW * 0.5f;
        public int RoomNumber(int level, int i) => (level + 1) * 100 + 9 + i;
        public static bool Enterable(int level, int i) => (level == PlayerLevel && (i == PlayerRoom || i == PlayerRoom + 1)) || (level == 1 && i == 1);
    }
}
