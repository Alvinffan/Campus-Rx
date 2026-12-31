using System.Collections.Generic;
using CampusRx.Shop;
using UnityEditor;
using UnityEngine;

namespace CampusRx.Editor.Campus
{
    /// <summary>
    /// 校园超市: a small shop kiosk on open ground near the dorms (glass front with shelves inside, awning, green sign,
    /// a service window with the <see cref="ShopCounter"/>), plus the shop data, the list UI and the player's bike.
    /// Geometry is placed before the NavMesh bake (<see cref="Build"/>); <see cref="Wire"/> runs once the systems exist.
    /// </summary>
    internal static class ShopBuilder
    {
        public const string ConfigPath = GreyboxKit.Root + "/Data/Shop/ShopConfig.asset";
        static readonly Vector2 Size = new Vector2(7f, 5f);
        const float Height = 3.4f, Clearance = 3f;

        public sealed class Placed
        {
            public Transform root, window;
            public List<Vector2> footprint;
            public ShopCounter counter;
            /// <summary>校园驿站 lean-to on the shop's left wall: pickup shelf and its interaction point.</summary>
            public CampusRx.Errands.ParcelShelf parcelShelf;
            public Transform parcelPoint;
        }

        /// <summary>Unit vector from <paramref name="c"/> to the nearest point of any road (so the shop front faces the path).</summary>
        static Vector2 NearestRoadFacing(Vector2 c, List<(List<Vector2> pts, float width)> roads)
        {
            float best = float.MaxValue;
            Vector2 dir = Vector2.up;
            foreach (var (pts, _) in roads)
                for (int i = 0; i + 1 < pts.Count; i++)
                {
                    Vector2 a = pts[i], b = pts[i + 1], ab = b - a;
                    float t = ab.sqrMagnitude > 1e-6f ? Mathf.Clamp01(Vector2.Dot(c - a, ab) / ab.sqrMagnitude) : 0f;
                    Vector2 p = a + ab * t;
                    float d = (p - c).sqrMagnitude;
                    if (d < best && d > 1e-4f) { best = d; dir = (p - c).normalized; }
                }
            return dir;
        }

        public static Placed Build(Transform env, BuildingSpec near, List<List<Vector2>> footprints,
            List<(List<Vector2> pts, float width)> roads, List<List<Vector2>> water, List<Vector2> boundary,
            Vector2? toward = null, float towardFraction = 0f)
        {
            Vector2 fwd = new Vector2(Mathf.Sin(near.yaw * Mathf.Deg2Rad), Mathf.Cos(near.yaw * Mathf.Deg2Rad));
            Vector2 door = near.position + fwd * (near.size.y * 0.5f);
            // Aim between the dorm and the sports ground (on the way to the track), else right by the dorm door.
            Vector2 aim = toward.HasValue ? Vector2.Lerp(door, toward.Value, towardFraction) : door;
            float best = float.MaxValue;
            Vector2 bestPos = default, bestFacing = default;
            for (float r = toward.HasValue ? 0f : 8f; r <= 70f; r += 2f)
                for (int a = 0; a < 48; a++)
                {
                    float ang = a * 7.5f * Mathf.Deg2Rad;
                    Vector2 dir = new Vector2(Mathf.Sin(ang), Mathf.Cos(ang));
                    Vector2 c = aim + dir * r;
                    if (Vector2.Distance(c, door) < 8f) continue;
                    Vector2 facing = toward.HasValue ? NearestRoadFacing(c, roads) : (door - c).normalized; // shop front towards the path
                    float cost = toward.HasValue ? r : r + (1f - Vector2.Dot(dir, fwd)) * 6f;
                    if (cost >= best || !ClubStageBuilder.IsFree(c, facing, Size, Clearance, footprints, roads, water, boundary))
                        continue;
                    best = cost; bestPos = c; bestFacing = facing;
                }
            if (best == float.MaxValue)
            {
                Debug.LogWarning($"[Campus Rx] Shop: no free spot near '{near.id}'.");
                return null;
            }
            var root = new GameObject("CampusShop").transform;
            root.SetParent(env);
            root.position = new Vector3(bestPos.x, 0f, bestPos.y);
            root.rotation = Quaternion.LookRotation(new Vector3(bestFacing.x, 0f, bestFacing.y));
            var placed = new Placed { root = root, footprint = ClubStageBuilder.Rect(bestPos, bestFacing, Size, Clearance, 1f) };
            Geometry(placed);
            Debug.Log($"[Campus Rx] Campus shop placed {Vector2.Distance(bestPos, door):0} m from '{near.id}'" +
                      (toward.HasValue ? $", {Vector2.Distance(bestPos, toward.Value):0} m from the sports ground." : "."));
            return placed;
        }

        static void Geometry(Placed placed)
        {
            var root = placed.root;
            var wall = GreyboxKit.LoadOrCreateMaterial("M_Shop_Wall", new Color(0.90f, 0.89f, 0.86f));
            var trim = GreyboxKit.LoadOrCreateMaterial("M_Shop_Trim", new Color(0.18f, 0.48f, 0.36f));
            var glass = GreyboxKit.LoadOrCreateMaterial("M_Shop_Glass", new Color(0.62f, 0.76f, 0.82f));
            var awning = GreyboxKit.LoadOrCreateMaterial("M_Shop_Awning", new Color(0.20f, 0.55f, 0.40f));
            var awningWhite = GreyboxKit.LoadOrCreateMaterial("M_Shop_AwningWhite", new Color(0.95f, 0.95f, 0.92f));
            var shelf = GreyboxKit.LoadOrCreateMaterial("M_Shop_Shelf", new Color(0.70f, 0.72f, 0.74f));
            var counterMat = GreyboxKit.LoadOrCreateMaterial("M_Shop_Counter", new Color(0.55f, 0.40f, 0.28f));
            Color[] goods = { new Color(0.90f, 0.35f, 0.30f), new Color(0.95f, 0.80f, 0.30f), new Color(0.35f, 0.60f, 0.90f), new Color(0.45f, 0.75f, 0.40f), new Color(0.95f, 0.60f, 0.25f) };
            float hx = Size.x * 0.5f, hz = Size.y * 0.5f, t = 0.2f;
            // Shell: back and side walls, roof slab; the front (+Z) is a glass shop window.
            GreyboxKit.LocalBlock(root, "Wall_Back", new Vector3(0f, Height * 0.5f, -hz + t * 0.5f), new Vector3(Size.x, Height, t), wall);
            GreyboxKit.LocalBlock(root, "Wall_L", new Vector3(-hx + t * 0.5f, Height * 0.5f, 0f), new Vector3(t, Height, Size.y), wall);
            GreyboxKit.LocalBlock(root, "Wall_R", new Vector3(hx - t * 0.5f, Height * 0.5f, 0f), new Vector3(t, Height, Size.y), wall);
            GreyboxKit.LocalBlock(root, "Roof", new Vector3(0f, Height + 0.1f, 0f), new Vector3(Size.x + 0.4f, 0.2f, Size.y + 0.4f), wall);
            GreyboxKit.LocalBlock(root, "Fascia", new Vector3(0f, Height - 0.35f, hz), new Vector3(Size.x + 0.4f, 0.7f, 0.25f), trim);
            GreyboxKit.LocalBlock(root, "Front_Base", new Vector3(0f, 0.35f, hz - 0.1f), new Vector3(Size.x, 0.7f, 0.2f), wall);
            GreyboxKit.LocalBlock(root, "Front_Glass", new Vector3(0f, 1.75f, hz - 0.1f), new Vector3(Size.x - 0.4f, 2.1f, 0.06f), glass);
            for (int i = 0; i <= 3; i++)
                GreyboxKit.LocalBlock(root, "Mullion", new Vector3(-hx + 0.2f + i * (Size.x - 0.4f) / 3f, 1.75f, hz - 0.06f), new Vector3(0.08f, 2.1f, 0.1f), trim, collider: false);
            // Service window (卖货窗口) with a ledge, and the striped awning over it.
            GreyboxKit.LocalBlock(root, "Window_Ledge", new Vector3(1.2f, 1.05f, hz + 0.2f), new Vector3(1.8f, 0.08f, 0.45f), counterMat, collider: false);
            for (int i = 0; i < 8; i++)
                GreyboxKit.LocalBlock(root, "Awning_" + i, new Vector3(-hx + 0.45f + i * (Size.x - 0.9f) / 7f, Height - 0.95f, hz + 0.55f), new Vector3((Size.x - 0.9f) / 8f + 0.02f, 0.06f, 1.1f),
                    i % 2 == 0 ? awning : awningWhite, collider: false).transform.localRotation = Quaternion.Euler(-15f, 0f, 0f);
            CanteenExterior.Sign(root, "Sign", "shop.sign", new Vector3(0f, Height - 0.35f, hz + 0.14f), 180f, 0.42f, Color.white, sans: true);
            // Shelves with goods, visible through the glass.
            for (int s = 0; s < 2; s++)
            {
                float x = -1.6f + s * 3.2f;
                GreyboxKit.LocalBlock(root, "Shelf_" + s, new Vector3(x, 0.9f, -hz + 0.6f), new Vector3(2.4f, 1.8f, 0.5f), shelf, collider: false);
                for (int row = 0; row < 3; row++)
                    for (int k = 0; k < 6; k++)
                        GreyboxKit.LocalBlock(root, "Goods", new Vector3(x - 1.0f + k * 0.4f, 0.45f + row * 0.55f, -hz + 0.82f), new Vector3(0.3f, 0.32f, 0.2f),
                            GreyboxKit.LoadOrCreateMaterial("M_Shop_Goods_" + ((s * 3 + row + k) % goods.Length), goods[(s * 3 + row + k) % goods.Length]), collider: false);
            }
            GreyboxKit.LocalBlock(root, "Inner_Counter", new Vector3(1.2f, 0.5f, hz - 0.8f), new Vector3(2.2f, 1.0f, 0.6f), counterMat, collider: false);
            GreyboxKit.PlaceCharacter(root, "Shop_Clerk", new Vector3(1.2f, 0f, hz - 1.6f), 0f, "dorm_auntie");

            var counter = new GameObject("ShopWindow");
            counter.transform.SetParent(root, false);
            counter.transform.localPosition = new Vector3(1.2f, 0f, hz + 0.6f);
            var point = new GameObject("ShopWindow_Point").transform;
            point.SetParent(root, false);
            point.localPosition = new Vector3(1.2f, 0f, hz + 1.3f);
            placed.counter = counter.AddComponent<ShopCounter>();
            GreyboxKit.SetRef(placed.counter, "interactionPoint", point);
            placed.window = point;
        }

        /// <summary>
        /// 校园驿站 as its own small booth on free ground near <paramref name="target"/> (far north of 二食堂 on the real
        /// campus), facing the nearest road: back and side walls, the canopy, shelves of parcels and the pickup point.
        /// </summary>
        public static List<Vector2> BuildParcelStation(Transform env, Placed placed, Vector2 target, List<List<Vector2>> footprints,
            List<(List<Vector2> pts, float width)> roads, List<List<Vector2>> water, List<Vector2> boundary, float facingYaw = -1f)
        {
            var size = new Vector2(ParcelW + 0.5f, ParcelD + ParcelApron);
            Vector2? fixedFacing = facingYaw >= 0f ? new Vector2(Mathf.Sin(facingYaw * Mathf.Deg2Rad), Mathf.Cos(facingYaw * Mathf.Deg2Rad)) : (Vector2?)null;
            float best = float.MaxValue;
            Vector2 bestPos = default, bestFacing = default;
            for (float r = 0f; r <= 90f; r += 2f)
                for (int a = 0; a < 48; a++)
                {
                    float ang = a * 7.5f * Mathf.Deg2Rad;
                    Vector2 c = target + new Vector2(Mathf.Sin(ang), Mathf.Cos(ang)) * r;
                    // With a compass facing, square up to the nearest road (parallel to it) on the side closest to that direction.
                    // With a compass facing the front squares up to the nearest road, which must lie roughly that way
                    // (real: the hall fronts G组团's edge road with the river beyond, dorms behind it).
                    Vector2 facing = NearestRoadFacing(c, roads);
                    if (fixedFacing.HasValue && Vector2.Dot(facing, fixedFacing.Value) < 0.6f) continue;
                    if (r >= best || !ClubStageBuilder.IsFree(c, facing, size, ParcelMargin, footprints, roads, water, boundary)) continue;
                    best = r; bestPos = c; bestFacing = facing;
                }
            if (best == float.MaxValue)
            {
                Debug.LogWarning("[Campus Rx] Parcel station: no free spot near the target; kept beside the shop.");
                if (placed != null) ParcelStation(placed, placed.root, new Vector3(-Size.x * 0.5f, 0f, 0f), Quaternion.Euler(0f, -90f, 0f));
                return null;
            }
            var root = new GameObject("ParcelBooth").transform;
            root.SetParent(env);
            // The search rectangle is centred on bestPos and holds the hall plus the paved apron in front: shift the hall back.
            root.position = new Vector3(bestPos.x, 0f, bestPos.y) - new Vector3(bestFacing.x, 0f, bestFacing.y) * (ParcelApron * 0.5f);
            root.rotation = Quaternion.LookRotation(new Vector3(bestFacing.x, 0f, bestFacing.y));
            ParcelHall(placed, root);
            Physics.SyncTransforms(); // the grass pass raycasts against the apron
            Debug.Log($"[Campus Rx] Parcel station placed at {root.position} ({best:0} m from the target).");
            return ClubStageBuilder.Rect(bestPos, bestFacing, size, ParcelMargin, 1f);
        }

        /// <summary>校园驿站: an open lean-to against the left wall with parcel shelves (fits inside the 3 m clearance).</summary>
        // 校园驿站 hall: a walk-in single-storey building (real campus: a one-storey block outside G组团, door facing west).
        const float ParcelMargin = 0.8f;
        const float ParcelW = 10f, ParcelD = 5.5f, ParcelH = 4.2f, ParcelApron = 0.8f;

        /// <summary>Walls with a glazed front and a doorway, flat roof with parapet, blue sign band, racks of parcels inside,
        /// a pickup counter with a clerk by the door. Local +Z is the front; the origin is the hall's centre at ground level.</summary>
        static void ParcelHall(Placed placed, Transform root)
        {
            var wall = GreyboxKit.LoadOrCreateMaterial("M_Shop_Wall", new Color(0.90f, 0.89f, 0.86f));
            var frame = GreyboxKit.LoadOrCreateMaterial("M_Parcel_Frame", new Color(0.20f, 0.42f, 0.62f));
            var glass = GreyboxKit.LoadOrCreateMaterial("M_Shop_Glass", new Color(0.62f, 0.76f, 0.82f));
            var rack = GreyboxKit.LoadOrCreateMaterial("M_Shop_Shelf", new Color(0.70f, 0.72f, 0.74f));
            var floor = GreyboxKit.LoadOrCreateMaterial("M_Parcel_Floor", new Color(0.78f, 0.78f, 0.76f));
            var paving = GreyboxKit.LoadOrCreateMaterial("M_Clinic_Path", new Color(0.62f, 0.61f, 0.58f));
            var cart = GreyboxKit.LoadOrCreateMaterial("M_Parcel_Cart", new Color(0.35f, 0.38f, 0.40f));
            Color[] boxColors = { new Color(0.78f, 0.62f, 0.42f), new Color(0.70f, 0.55f, 0.36f), new Color(0.85f, 0.72f, 0.52f), new Color(0.92f, 0.90f, 0.86f) };
            Material Box(int i) => GreyboxKit.LoadOrCreateMaterial("M_Parcel_Box_" + (i % boxColors.Length), boxColors[i % boxColors.Length]);
            const float t = 0.25f, doorW = 2.4f, doorH = 2.7f, sill = 0.9f, head = 2.8f;
            float hx = ParcelW * 0.5f, hz = ParcelD * 0.5f;
            const float doorX = 2.6f; // doorway right of centre, pickup counter just inside it

            // Floor, plinth step, apron.
            GreyboxKit.LocalBlock(root, "Floor", new Vector3(0f, 0.06f, 0f), new Vector3(ParcelW, 0.12f, ParcelD), floor);
            GreyboxKit.LocalBlock(root, "Apron", new Vector3(0f, 0.02f, hz + ParcelApron * 0.5f), new Vector3(ParcelW + 1.5f, 0.04f, ParcelApron), paving);
            // Back and side walls (sides with a high window strip).
            GreyboxKit.LocalBlock(root, "Wall_Back", new Vector3(0f, ParcelH * 0.5f, -hz + t * 0.5f), new Vector3(ParcelW, ParcelH, t), wall);
            for (int sd = -1; sd <= 1; sd += 2)
            {
                float x = sd * (hx - t * 0.5f);
                GreyboxKit.LocalBlock(root, "Wall_Side_Low", new Vector3(x, 1.0f, 0f), new Vector3(t, 2.0f, ParcelD), wall);
                GreyboxKit.LocalBlock(root, "Wall_Side_Glass", new Vector3(x, 2.5f, 0f), new Vector3(t * 0.4f, 1.0f, ParcelD - 1.2f), glass);
                GreyboxKit.LocalBlock(root, "Wall_Side_Cap", new Vector3(x, 2.5f, (ParcelD - 0.6f) * 0.5f), new Vector3(t, 1.0f, 0.6f), wall);
                GreyboxKit.LocalBlock(root, "Wall_Side_Cap", new Vector3(x, 2.5f, -(ParcelD - 0.6f) * 0.5f), new Vector3(t, 1.0f, 0.6f), wall);
                GreyboxKit.LocalBlock(root, "Wall_Side_High", new Vector3(x, (3.0f + ParcelH) * 0.5f, 0f), new Vector3(t, ParcelH - 3.0f, ParcelD), wall);
            }
            // Front: shop windows either side of the doorway.
            float fz = hz - t * 0.5f;
            float dl = doorX - doorW * 0.5f, dr = doorX + doorW * 0.5f;
            void FrontBay(float x0, float x1)
            {
                float w = x1 - x0, cx = (x0 + x1) * 0.5f;
                if (w <= 0.05f) return;
                GreyboxKit.LocalBlock(root, "Front_Sill", new Vector3(cx, sill * 0.5f, fz), new Vector3(w, sill, t), wall);
                GreyboxKit.LocalBlock(root, "Front_Glass", new Vector3(cx, (sill + head) * 0.5f, fz), new Vector3(w, head - sill, 0.06f), glass);
                GreyboxKit.LocalBlock(root, "Front_Mullion", new Vector3(cx, (sill + head) * 0.5f, fz + 0.05f), new Vector3(0.08f, head - sill, 0.08f), frame, collider: false);
            }
            FrontBay(-hx, dl);
            FrontBay(dr, hx);
            GreyboxKit.LocalBlock(root, "Front_Head", new Vector3(0f, (head + ParcelH) * 0.5f, fz), new Vector3(ParcelW, ParcelH - head, t), wall);
            GreyboxKit.LocalBlock(root, "Door_Frame_L", new Vector3(dl, doorH * 0.5f, fz + 0.06f), new Vector3(0.12f, doorH, t + 0.1f), frame);
            GreyboxKit.LocalBlock(root, "Door_Frame_R", new Vector3(dr, doorH * 0.5f, fz + 0.06f), new Vector3(0.12f, doorH, t + 0.1f), frame);
            GreyboxKit.LocalBlock(root, "Door_Frame_Top", new Vector3(doorX, doorH + 0.06f, fz + 0.06f), new Vector3(doorW + 0.24f, 0.12f, t + 0.1f), frame, collider: false);
            // Roof slab, parapet, blue sign band with the name, a small door canopy.
            GreyboxKit.LocalBlock(root, "Roof", new Vector3(0f, ParcelH + 0.1f, 0f), new Vector3(ParcelW + 0.3f, 0.2f, ParcelD + 0.3f), wall);
            GreyboxKit.LocalBlock(root, "Parapet_F", new Vector3(0f, ParcelH + 0.45f, hz + 0.1f), new Vector3(ParcelW + 0.3f, 0.5f, 0.12f), wall, collider: false);
            GreyboxKit.LocalBlock(root, "Parapet_B", new Vector3(0f, ParcelH + 0.45f, -hz - 0.1f), new Vector3(ParcelW + 0.3f, 0.5f, 0.12f), wall, collider: false);
            for (int sd = -1; sd <= 1; sd += 2)
                GreyboxKit.LocalBlock(root, "Parapet_S", new Vector3(sd * (hx + 0.1f), ParcelH + 0.45f, 0f), new Vector3(0.12f, 0.5f, ParcelD + 0.3f), wall, collider: false);
            GreyboxKit.LocalBlock(root, "Sign_Band", new Vector3(0f, (head + ParcelH) * 0.5f + 0.05f, hz + 0.04f), new Vector3(ParcelW - 0.6f, 1.0f, 0.08f), frame, collider: false);
            CanteenExterior.Sign(root, "Sign", "parcel.sign", new Vector3(0f, (head + ParcelH) * 0.5f + 0.05f, hz + 0.1f), 180f, 0.6f, Color.white, sans: true);
            GreyboxKit.LocalBlock(root, "Door_Canopy", new Vector3(doorX, doorH + 0.35f, hz + 0.6f), new Vector3(doorW + 1.2f, 0.12f, 1.2f), frame, collider: false);
            // Ceiling light panels (emissive look from a pale material).
            var lamp = GreyboxKit.LoadOrCreateMaterial("M_Parcel_Lamp", new Color(0.98f, 0.98f, 0.95f));
            for (int i = -1; i <= 1; i++)
                GreyboxKit.LocalBlock(root, "Ceiling_Light", new Vector3(i * 3.6f - 0.6f, ParcelH - 0.05f, -0.5f), new Vector3(1.2f, 0.04f, 3.6f), lamp, collider: false);

            // Racks: one row along the back wall and three free-standing rows, aisles between them, all full of boxes.
            void RackRow(string name, Vector3 c, float length, bool doubleSided, int seed)
            {
                float depth = doubleSided ? 0.8f : 0.5f;
                // Thin back panel plus shelf boards that stick out past it, so the boxes sit on shelves.
                GreyboxKit.LocalBlock(root, name, c + new Vector3(0f, 1.0f, 0f), new Vector3(length, 2.0f, 0.12f), rack);
                for (int row = 0; row < 5; row++)
                    GreyboxKit.LocalBlock(root, name + "_Board", c + new Vector3(0f, 0.17f + row * 0.48f, 0f), new Vector3(length, 0.04f, depth + 0.2f), rack, collider: row == 0);
                for (int e = -1; e <= 1; e += 2)
                    GreyboxKit.LocalBlock(root, name + "_End", c + new Vector3(e * length * 0.5f, 1.0f, 0f), new Vector3(0.05f, 2.0f, depth + 0.2f), cart);
                int n = Mathf.FloorToInt(length / 0.45f);
                for (int side = 0; side < (doubleSided ? 2 : 1); side++)
                {
                    float z = c.z + (side == 0 ? 1f : -1f) * (doubleSided ? 0.42f : 0.27f);
                    for (int row = 0; row < 4; row++)
                        for (int k = 0; k < n; k++)
                        {
                            int h = seed * 31 + side * 17 + row * 7 + k;
                            if (h % 9 == 4) continue; // a few gaps
                            float bw = 0.26f + (h % 3) * 0.06f;
                            GreyboxKit.LocalBlock(root, "Box", new Vector3(c.x - length * 0.5f + 0.25f + k * 0.45f, 0.3f + row * 0.48f, z), new Vector3(bw, 0.22f + (h % 2) * 0.08f, 0.3f), Box(h), collider: false);
                        }
                }
            }
            RackRow("Rack_Back", new Vector3(-0.5f, 0f, -hz + 0.5f), ParcelW - 2f, false, 1);
            // Free-standing rows run front-to-back so the aisles open towards the door.
            for (int r = 0; r < 3; r++)
            {
                var row = new GameObject("RackRow_" + r).transform;
                row.SetParent(root, false);
                row.localPosition = new Vector3(-hx + 1.6f + r * 2.2f, 0f, -0.3f);
                row.localRotation = Quaternion.Euler(0f, 90f, 0f);
                var keep = root; root = row;
                RackRow("Rack", Vector3.zero, 3.2f, true, r + 2);
                root = keep;
            }
            // Pickup counter just inside the door, with a scanner, a screen and the clerk behind it.
            float cz = hz - 2.2f;
            GreyboxKit.LocalBlock(root, "Counter", new Vector3(hx - 1.3f, 0.55f, cz), new Vector3(0.7f, 1.1f, 2.6f), frame);
            GreyboxKit.LocalBlock(root, "Counter_Top", new Vector3(hx - 1.3f, 1.12f, cz), new Vector3(0.8f, 0.05f, 2.7f), rack, collider: false);
            GreyboxKit.LocalBlock(root, "Scanner", new Vector3(hx - 1.3f, 1.25f, cz + 0.8f), new Vector3(0.3f, 0.22f, 0.3f), cart, collider: false);
            GreyboxKit.LocalBlock(root, "Screen", new Vector3(hx - 1.4f, 1.45f, cz - 0.6f), new Vector3(0.06f, 0.35f, 0.5f), cart, collider: false);
            GreyboxKit.PlaceCharacter(root, "Parcel_Clerk", new Vector3(hx - 0.6f, 0.12f, cz), -90f, "dorm_auntie");
            // Carts of parcels outside by the door.
            for (int i = 0; i < 2; i++)
            {
                float x = dr + 1.0f + i * 1.1f;
                GreyboxKit.LocalBlock(root, "Cart_" + i, new Vector3(x, 0.35f, hz + 1.0f), new Vector3(0.8f, 0.08f, 0.9f), cart);
                for (int k = 0; k < 3; k++)
                    GreyboxKit.LocalBlock(root, "CartBox", new Vector3(x + (k % 2) * 0.15f - 0.08f, 0.55f + k * 0.28f, hz + 1.0f), new Vector3(0.5f, 0.26f, 0.42f), Box(k + i), collider: false);
            }
            // The pickup point: in front of the back rack, facing it (E there = ParcelShelf).
            var shelf = new GameObject("ParcelShelf");
            shelf.transform.SetParent(root, false);
            shelf.transform.localPosition = new Vector3(doorX - 0.2f, 1.0f, -hz + 0.6f);
            var point = new GameObject("ParcelShelf_Point").transform;
            point.SetParent(root, false);
            point.localPosition = new Vector3(doorX - 0.2f, 0.12f, -hz + 1.7f);
            point.localRotation = Quaternion.Euler(0f, 180f, 0f);
            placed.parcelShelf = shelf.AddComponent<CampusRx.Errands.ParcelShelf>();
            GreyboxKit.SetRef(placed.parcelShelf, "interactionPoint", point);
            placed.parcelPoint = point;
        }

        static void ParcelStation(Placed placed, Transform parent, Vector3 localPos, Quaternion localRot)
        {
            var root = new GameObject("ParcelStation").transform;
            root.SetParent(parent, false);
            root.localPosition = localPos;
            root.localRotation = localRot; // local +Z points away from the wall the racks stand against
            var frame = GreyboxKit.LoadOrCreateMaterial("M_Parcel_Frame", new Color(0.20f, 0.42f, 0.62f));
            var roof = GreyboxKit.LoadOrCreateMaterial("M_Parcel_Roof", new Color(0.86f, 0.88f, 0.90f));
            var rack = GreyboxKit.LoadOrCreateMaterial("M_Shop_Shelf", new Color(0.70f, 0.72f, 0.74f));
            Color[] boxColors = { new Color(0.78f, 0.62f, 0.42f), new Color(0.70f, 0.55f, 0.36f), new Color(0.85f, 0.72f, 0.52f), new Color(0.92f, 0.90f, 0.86f) };
            const float depth = 1.9f, width = 4.2f, height = 2.7f;
            // Canopy on two posts, sloping away from the wall.
            var canopy = GreyboxKit.LocalBlock(root, "Canopy", new Vector3(0f, height, depth * 0.5f), new Vector3(width + 0.3f, 0.08f, depth + 0.2f), roof, collider: false).transform;
            canopy.localRotation = Quaternion.Euler(-6f, 0f, 0f);
            GreyboxKit.LocalBlock(root, "Fascia", new Vector3(0f, height - 0.3f, depth + 0.05f), new Vector3(width + 0.3f, 0.45f, 0.08f), frame, collider: false);
            for (int i = -1; i <= 1; i += 2)
                GreyboxKit.LocalBlock(root, "Post", new Vector3(i * width * 0.5f, height * 0.5f, depth), new Vector3(0.1f, height, 0.1f), frame);
            CanteenExterior.Sign(root, "Sign", "parcel.sign", new Vector3(0f, height - 0.3f, depth + 0.1f), 180f, 0.3f, Color.white, sans: true);
            // Shelves against the wall, full of cardboard boxes.
            for (int sIdx = 0; sIdx < 2; sIdx++)
            {
                float x = -1.0f + sIdx * 2.0f;
                GreyboxKit.LocalBlock(root, "Rack_" + sIdx, new Vector3(x, 0.95f, 0.35f), new Vector3(1.8f, 1.9f, 0.55f), rack);
                for (int row = 0; row < 3; row++)
                    for (int k = 0; k < 4; k++)
                    {
                        float w = 0.28f + ((sIdx + row * 3 + k) % 3) * 0.07f;
                        GreyboxKit.LocalBlock(root, "Box", new Vector3(x - 0.62f + k * 0.42f, 0.42f + row * 0.6f, 0.68f), new Vector3(w, 0.26f + (k % 2) * 0.08f, 0.3f),
                            GreyboxKit.LoadOrCreateMaterial("M_Parcel_Box_" + ((row + k + sIdx) % boxColors.Length), boxColors[(row + k + sIdx) % boxColors.Length]), collider: false);
                    }
            }
            GreyboxKit.LocalBlock(root, "Scanner_Desk", new Vector3(1.6f, 0.5f, 1.4f), new Vector3(0.8f, 1.0f, 0.5f), frame);
            var shelf = new GameObject("ParcelShelf");
            shelf.transform.SetParent(root, false);
            shelf.transform.localPosition = new Vector3(0f, 1.0f, 0.7f);
            var point = new GameObject("ParcelShelf_Point").transform;
            point.SetParent(root, false);
            point.localPosition = new Vector3(0f, 0f, 1.5f);
            placed.parcelShelf = shelf.AddComponent<CampusRx.Errands.ParcelShelf>();
            GreyboxKit.SetRef(placed.parcelShelf, "interactionPoint", point);
            placed.parcelPoint = point;
        }

        public static void Wire(Placed placed, CampusGameplayBuilder.Result systems, UnityEngine.InputSystem.InputActionAsset inputActions)
        {
            var config = GreyboxKit.LoadOrCreate<ShopConfig>(ConfigPath);
            SeedItems(config);
            var shop = systems.systems.AddComponent<ShopService>();
            shop.Configure(systems.session, config, systems.systems.GetComponent<CampusRx.Core.SaveService>(), systems.systems.GetComponent<CampusRx.Quests.QuestService>());
            EditorUtility.SetDirty(shop);
            var view = systems.systems.AddComponent<CampusRx.UI.ShopView>();
            view.Configure(systems.session, config, GreyboxKit.LoadOrCreate<CampusRx.UI.HudStyle>(GreyboxKit.Root + "/Data/UI/HudStyle.asset"), inputActions);
            EditorUtility.SetDirty(view);
            if (placed != null)
            {
                placed.counter.Configure(shop, view);
                EditorUtility.SetDirty(placed.counter);
                MapPlaces.Add(systems, "shop", placed.window);
            }
            BuildBike(systems, shop, config);
        }

        /// <summary>Swan feed comes from the shop: call after the wildlife is built.</summary>
        internal static void WireSwans(CampusRx.Shop.ShopService shop)
        {
            foreach (var flock in Object.FindObjectsByType<CampusRx.Wildlife.SwanFlock>(FindObjectsSortMode.None))
            {
                flock.SetShop(shop);
                EditorUtility.SetDirty(flock);
            }
        }

        /// <summary>Default goods (written when empty; new ids from code are appended, Inspector edits stay).</summary>
        static void SeedItems(ShopConfig config)
        {
            var defaults = new[]
            {
                Snack("snack_coffee", 6, 12f, 1f),
                Snack("snack_bread", 5, 10f, 0f),
                Snack("snack_milktea", 14, 4f, 7f),
                Snack("snack_sports", 5, 16f, 2f, "run"),
                new ShopItem { id = "bike", nameKey = "shop.item.bike", kind = ShopItemKind.Bike, price = 120 },
                new ShopItem { id = "umbrella", nameKey = "shop.item.umbrella", noteKey = "shop.note_umbrella", kind = ShopItemKind.Gear, price = 25 },
                new ShopItem { id = "drone", nameKey = "shop.item.drone", noteKey = "shop.note_drone", kind = ShopItemKind.Gear, price = 260 },
                new ShopItem { id = "swan_feed", nameKey = "shop.item.swan_feed", noteKey = "shop.note_swan_feed", kind = ShopItemKind.Consumable, price = 4 },
                Outfit("outfit_cardigan", 88, "top_cardigan_wine"),
                Outfit("outfit_longskirt", 68, "bottom_longskirt_slate"),
                Outfit("outfit_flats", 58, "shoes_flats_navy"),
                Outfit("outfit_dyed_hair", 98, "hair_short_dyed"),
                Outfit("outfit_cap_black", 35, "hat_cap_black", "thief"),
                Outfit("outfit_goggles", 30, "hat_goggles", "senior"),
                Outfit("outfit_sheet_music", 25, "hand_sheet_music", "club"),
                Outfit("outfit_halfmoon", 45, "glasses_halfmoon", "notes"),
                Outfit("outfit_apron", 40, "top_apron_pink", "milktea"),
                Outfit("outfit_flask", 20, "hand_flask", "senior"),
                Outfit("outfit_curly", 98, "hair_curly_dark", "birthday"),
                // Whole sets in one purchase (comma-separated outfit ids); the wardrobe's 套装 row then offers them.
                new ShopItem { id = "outfit_dragon_set", nameKey = "outfit.set.dragon", noteKey = "shop.note_dragon_set", kind = ShopItemKind.Outfit, price = 168,
                    outfitId = "top_dragon_onesie,bottom_dragon,hat_dragon_hood,shoes_dragon" },
                new ShopItem { id = "outfit_overalls_set", nameKey = "outfit.set.overalls", noteKey = "shop.note_overalls_set", kind = ShopItemKind.Outfit, price = 128,
                    outfitId = "top_shirt_white,bottom_overalls_grey,hand_basketball,hair_middle_part" },
            };
            var list = new List<ShopItem>(config.items ?? new ShopItem[0]);
            foreach (var d in defaults)
                if (list.TrueForAll(x => x == null || x.id != d.id)) list.Add(d);
            if (config.items == null || list.Count != config.items.Length)
            {
                config.items = list.ToArray();
                EditorUtility.SetDirty(config);
                AssetDatabase.SaveAssets();
            }
        }

        static ShopItem Snack(string id, int price, float energy, float mood, string quest = null) =>
            new ShopItem { id = id, nameKey = "shop.item." + id, kind = ShopItemKind.Snack, price = price, energy = energy, mood = mood, unlockQuest = quest };

        static ShopItem Outfit(string id, int price, string outfitId, string quest = null) =>
            new ShopItem { id = id, nameKey = "outfit." + outfitId, kind = ShopItemKind.Outfit, price = price, outfitId = outfitId, unlockQuest = quest };

        /// <summary>A city bike under the player (hidden until riding) and the <see cref="CampusRx.Player.BikeRider"/>.</summary>
        static void BuildBike(CampusGameplayBuilder.Result systems, ShopService shop, ShopConfig config)
        {
            var player = systems.session != null ? systems.session.Player : null;
            if (player == null) return;
            var frame = GreyboxKit.LoadOrCreateMaterial("M_Bike_Frame", new Color(0.30f, 0.62f, 0.66f));
            var dark = GreyboxKit.LoadOrCreateMaterial("M_Bike_Tyre", new Color(0.12f, 0.12f, 0.13f));
            var metal = GreyboxKit.LoadOrCreateMaterial("M_Prop_Metal", new Color(0.25f, 0.27f, 0.28f));
            var basket = GreyboxKit.LoadOrCreateMaterial("M_Bike_Basket", new Color(0.85f, 0.85f, 0.82f));
            var bike = new GameObject("Bike").transform;
            bike.SetParent(player, false);
            bike.localPosition = new Vector3(0f, 0f, 0.08f); // saddle under the rider's hips
            var rim = GreyboxKit.LoadOrCreateMaterial("M_Bike_Rim", new Color(0.72f, 0.73f, 0.74f));
            const float r = 0.28f, wheelBase = 1.0f;
            var wheels = new List<Transform>();
            foreach (float z in new[] { -wheelBase * 0.5f, wheelBase * 0.5f })
            {
                var hub = new GameObject("Wheel").transform;
                hub.SetParent(bike, false);
                hub.localPosition = new Vector3(0f, r, z);
                var tyre = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                Object.DestroyImmediate(tyre.GetComponent<Collider>());
                tyre.name = "Tyre";
                tyre.transform.SetParent(hub, false);
                tyre.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                tyre.transform.localScale = new Vector3(r * 2f, 0.025f, r * 2f);
                tyre.GetComponent<Renderer>().sharedMaterial = dark;
                // Light rim disc inside the tyre so the wheel reads as a ring, with dark spokes across it.
                var rimDisc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                Object.DestroyImmediate(rimDisc.GetComponent<Collider>());
                rimDisc.name = "Rim";
                rimDisc.transform.SetParent(hub, false);
                rimDisc.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                rimDisc.transform.localScale = new Vector3(r * 1.55f, 0.03f, r * 1.55f);
                rimDisc.GetComponent<Renderer>().sharedMaterial = rim;
                GreyboxKit.LocalBlock(hub, "Spoke", Vector3.zero, new Vector3(0.07f, r * 1.5f, 0.022f), metal, collider: false);
                GreyboxKit.LocalBlock(hub, "Spoke2", Vector3.zero, new Vector3(0.07f, 0.022f, r * 1.5f), metal, collider: false);
                GreyboxKit.LocalBlock(hub, "Hub", Vector3.zero, new Vector3(0.09f, 0.06f, 0.06f), metal, collider: false);
                wheels.Add(hub);
            }
            Block(bike, "Frame_Down", new Vector3(0f, r + 0.12f, 0.12f), new Vector3(0.05f, 0.05f, 0.62f), Quaternion.Euler(-28f, 0f, 0f), frame);
            Block(bike, "Frame_Seat", new Vector3(0f, r + 0.22f, -0.08f), new Vector3(0.05f, 0.5f, 0.05f), Quaternion.Euler(-15f, 0f, 0f), frame);
            Block(bike, "Frame_Chain", new Vector3(0f, r + 0.02f, -0.26f), new Vector3(0.04f, 0.04f, 0.5f), Quaternion.identity, frame);
            Block(bike, "Fork", new Vector3(0f, r + 0.28f, wheelBase * 0.5f - 0.05f), new Vector3(0.05f, 0.6f, 0.05f), Quaternion.Euler(15f, 0f, 0f), frame);
            Block(bike, "Saddle", new Vector3(0f, r + 0.47f, -0.14f), new Vector3(0.14f, 0.05f, 0.24f), Quaternion.identity, dark);
            Block(bike, "Handlebar", new Vector3(0f, r + 0.6f, wheelBase * 0.5f - 0.12f), new Vector3(0.5f, 0.04f, 0.04f), Quaternion.identity, metal);
            Block(bike, "Basket", new Vector3(0f, r + 0.45f, wheelBase * 0.5f + 0.12f), new Vector3(0.32f, 0.22f, 0.26f), Quaternion.identity, basket);
            Block(bike, "Fender", new Vector3(0f, r * 2f + 0.03f, -wheelBase * 0.5f), new Vector3(0.1f, 0.02f, 0.4f), Quaternion.identity, frame);
            bike.gameObject.SetActive(false);

            var rider = player.gameObject.AddComponent<CampusRx.Player.BikeRider>();
            rider.Configure(systems.session, shop, config, player.GetComponent<CampusRx.Player.PlayerController>(),
                player.GetComponent<CampusRx.Characters.CharacterRig>(), player.GetComponent<CampusRx.Characters.CharacterAnimator>(), bike.gameObject, wheels.ToArray());
            EditorUtility.SetDirty(rider);
        }

        static void Block(Transform parent, string name, Vector3 pos, Vector3 size, Quaternion rot, Material mat)
        {
            var b = GreyboxKit.LocalBlock(parent, name, pos, size, mat, collider: false);
            b.transform.localRotation = rot;
        }
    }
}
