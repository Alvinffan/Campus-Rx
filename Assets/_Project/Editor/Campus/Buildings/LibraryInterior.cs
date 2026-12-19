using UnityEditor;
using UnityEngine;

namespace CampusRx.Editor.Campus
{
    /// <summary>
    /// Reading hall (阅览大厅) of the library, on the terrace level behind the entrance glass: carpet, a service desk
    /// and a returned-books cart by the door, stacks of bookshelves on the left, long reading tables with lamps on the
    /// right, ceiling light panels. Leaves two marker transforms under the props for <see cref="LibrarySetup"/>:
    /// "StudySeat" (自习) and "ReturnCart" (勤工助学: shelve the returned books). Building-local, +Z = entrance.
    /// </summary>
    internal static class LibraryInterior
    {
        internal const int Wood = 0, Books = 1, Carpet = 2, White = 3, Metal = 4, Lamp = 5, Chair = 6, Stone = 7;

        public const string StudySeatName = "StudySeat";
        public const string ReturnCartName = "ReturnCart";

        internal static Material[] Materials()
        {
            var lamp = GreyboxKit.LoadOrCreateMaterial("M_Lib_LampGlow", new Color(1f, 0.97f, 0.88f));
            lamp.EnableKeyword("_EMISSION");
            lamp.SetColor("_EmissionColor", new Color(1f, 0.95f, 0.85f) * 1.6f);
            lamp.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            EditorUtility.SetDirty(lamp);
            return new[]
            {
                LibraryTextures.Wood("M_Lib_Wood", "#B8936A"),
                LibraryTextures.Books("M_Lib_Books"),
                LibraryTextures.Carpet("M_Lib_Carpet", "#6E7C86"),
                GreyboxKit.LoadOrCreateMaterial("M_Lib_White", new Color(0.92f, 0.91f, 0.88f)),
                GreyboxKit.LoadOrCreateMaterial("M_Lib_Metal", new Color(0.24f, 0.25f, 0.27f)),
                lamp,
                GreyboxKit.LoadOrCreateMaterial("M_Lib_Chair", new Color(0.30f, 0.45f, 0.42f)),
                LibraryTextures.Stone("M_Lib_StoneLight", "#D8D5CD"),
            };
        }

        public static void Build(InteriorContext ctx)
        {
            var plan = new LibraryBuilding.Plan(ctx.spec.size);
            float F = plan.Floor, C = plan.Ceiling;
            float x0 = plan.HallX0, x1 = plan.HallX1, z0 = plan.HallZ0, z1 = plan.HallZ1;
            var kit = new LibraryMeshKit(8);

            // Floor: carpet, a stone entrance strip inside the door.
            kit.Sub = Carpet;
            kit.Box(new Vector3(x0, F, z0), new Vector3(x1, F + 0.03f, z1 - 4f));
            kit.Sub = Stone;
            kit.Box(new Vector3(x0, F, z1 - 4f), new Vector3(x1, F + 0.03f, z1));
            float f = F + 0.03f;

            // Service desk (服务台) left of the door: L-shaped counter, white front, wood top.
            float dx0 = -LibraryBuilding.DoorHalf - 7f, dx1 = -LibraryBuilding.DoorHalf - 1.5f, dz = z1 - 6f;
            kit.Sub = White;
            kit.Box(new Vector3(dx0, f, dz), new Vector3(dx1, f + 0.95f, dz + 0.7f));
            kit.Box(new Vector3(dx1 - 0.7f, f, dz + 0.7f), new Vector3(dx1, f + 0.95f, dz + 2.6f));
            kit.Sub = Wood;
            kit.Box(new Vector3(dx0 - 0.05f, f + 0.95f, dz - 0.08f), new Vector3(dx1 + 0.05f, f + 1.0f, dz + 0.78f));
            kit.Box(new Vector3(dx1 - 0.78f, f + 0.95f, dz + 0.7f), new Vector3(dx1 + 0.05f, f + 1.0f, dz + 2.66f));
            // a monitor and a self-service kiosk on the desk
            kit.Sub = Metal;
            kit.Box(new Vector3(dx0 + 1.2f, f + 1.0f, dz + 0.25f), new Vector3(dx0 + 1.8f, f + 1.42f, dz + 0.3f));
            kit.Box(new Vector3(dx0 + 3.2f, f + 1.0f, dz + 0.25f), new Vector3(dx0 + 3.8f, f + 1.42f, dz + 0.3f));

            // Returned-books cart (还书车) in front of the desk: metal frame, two sloped shelves of books.
            var cart = new Vector3(dx0 + 2.2f, f, dz + 2.2f);
            kit.Sub = Metal;
            kit.Box(cart + new Vector3(-0.6f, 0.08f, -0.25f), cart + new Vector3(0.6f, 0.12f, 0.25f));
            kit.Box(cart + new Vector3(-0.6f, 0.5f, -0.25f), cart + new Vector3(0.6f, 0.54f, 0.25f));
            foreach (float sx in new[] { -0.58f, 0.58f })
                kit.Box(cart + new Vector3(sx - 0.02f, 0.05f, -0.25f), cart + new Vector3(sx + 0.02f, 0.95f, 0.25f));
            kit.Sub = Books;
            kit.Box(cart + new Vector3(-0.55f, 0.12f, -0.18f), cart + new Vector3(0.55f, 0.42f, 0.18f));
            kit.Box(cart + new Vector3(-0.55f, 0.54f, -0.18f), cart + new Vector3(0.55f, 0.84f, 0.18f));

            // Book stacks on the left: double-sided shelves in rows, boards every 0.4 m (the texture tiles on that).
            float shelfX0 = x0 + 1.2f, aisleX = -LibraryBuilding.DoorHalf - 8.5f;
            float bankLen = Mathf.Min(7.5f, (aisleX - shelfX0 - 1.6f) * 0.5f);
            for (int bank = 0; bank < 2; bank++)
            {
                float bx0 = shelfX0 + bank * (bankLen + 1.6f), bx1 = bx0 + bankLen;
                if (bx1 > aisleX) break;
                for (float z = z0 + 1.6f; z < z1 - 9f; z += 2.6f)
                    Shelf(kit, bx0, bx1, z, f);
            }
            // Wall shelves along the back wall on the left.
            for (float x = x0 + 0.4f; x < aisleX - 0.5f; x += 4f)
                WallShelf(kit, x, Mathf.Min(x + 3.8f, aisleX - 0.5f), z0 + 0.05f, f);

            // Reading tables on the right: 3.2 m x 1.2 m, a lamp at each end, chairs both sides.
            var seats = new System.Collections.Generic.List<Vector3>();
            for (float x = LibraryBuilding.DoorHalf + 4f; x + 3.4f < x1 - 1f; x += 5.2f)
                for (float z = z0 + 2.4f; z < z1 - 6.5f; z += 3.6f)
                    seats.Add(Table(kit, x, x + 3.2f, z, f));
            // Low new-books display (新书推荐) in the middle aisle.
            kit.Sub = Wood;
            kit.Box(new Vector3(-1.6f, f, z0 + 6f), new Vector3(1.6f, f + 0.7f, z0 + 7.2f));
            kit.Sub = Books;
            kit.Box(new Vector3(-1.5f, f + 0.7f, z0 + 6.2f), new Vector3(1.5f, f + 0.95f, z0 + 7.0f));

            // Ceiling light panels.
            kit.Sub = Lamp;
            for (float x = x0 + 3f; x < x1 - 2f; x += 4.5f)
                for (float z = z0 + 2.5f; z < z1 - 1f; z += 4.5f)
                    kit.Box(new Vector3(x - 0.6f, C - 0.04f, z - 0.3f), new Vector3(x + 0.6f, C - 0.01f, z + 0.3f), bottom: true);

            var mesh = kit.ToMesh($"LibraryHall_{ctx.spec.id}");
            ctx.meshes?.Add(mesh);
            var go = new GameObject("Reading_Hall");
            go.transform.SetParent(ctx.props, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = Materials();
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
            go.isStatic = true;

            // Lights: a soft grid, no shadows.
            for (float x = x0 + 6f; x < x1 - 3f; x += 12f)
                for (float z = z0 + 5f; z < z1; z += 10f)
                    AddLight(ctx.props, new Vector3(x, C - 0.5f, z));

            // Signs.
            CanteenExterior.Sign(ctx.props, "Sign_Desk", "library.hall.desk", new Vector3((dx0 + dx1) * 0.5f, f + 1.75f, dz + 0.3f), 180f, 0.28f, new Color(0.25f, 0.27f, 0.30f), sans: true);
            CanteenExterior.Sign(ctx.props, "Sign_Quiet", "library.hall.quiet", new Vector3(0f, C - 0.6f, z0 + 0.4f), 180f, 0.45f, new Color(0.35f, 0.33f, 0.30f), sans: true);
            CanteenExterior.Sign(ctx.props, "Sign_Stacks", "library.hall.stacks", new Vector3((shelfX0 + aisleX) * 0.5f, C - 0.6f, z1 - 8.6f), 180f, 0.32f, new Color(0.25f, 0.27f, 0.30f), sans: true);
            CanteenExterior.Sign(ctx.props, "Sign_Reading", "library.hall.reading", new Vector3((LibraryBuilding.DoorHalf + 4f + x1) * 0.5f, C - 0.6f, z1 - 6f), 180f, 0.32f, new Color(0.25f, 0.27f, 0.30f), sans: true);

            // Markers for the activities: the study seat at the reading table nearest the door, the cart.
            Vector3 study = seats.Count > 0 ? seats[0] : new Vector3(6f, f, z1 - 8f);
            foreach (var s in seats)
                if (s.z > study.z + 0.1f || (Mathf.Abs(s.z - study.z) < 0.1f && s.x < study.x)) study = s;
            var seat = new GameObject(StudySeatName).transform;
            seat.SetParent(ctx.props, false);
            seat.localPosition = study;
            seat.localRotation = Quaternion.Euler(0f, 180f, 0f); // facing the table (towards -Z)
            var cartT = new GameObject(ReturnCartName).transform;
            cartT.SetParent(ctx.props, false);
            cartT.localPosition = cart + new Vector3(0f, 0f, 0.9f);
            cartT.localRotation = Quaternion.identity;
        }

        /// <summary>Double-sided shelf along X at depth z (0.7 m deep, 2.0 m tall).</summary>
        static void Shelf(LibraryMeshKit kit, float xa, float xb, float z, float f)
        {
            const float depth = 0.7f;
            float top = f + 2.0f;
            kit.Sub = Wood;
            kit.Box(new Vector3(xa, f, z - depth * 0.5f), new Vector3(xa + 0.06f, top, z + depth * 0.5f));
            kit.Box(new Vector3(xb - 0.06f, f, z - depth * 0.5f), new Vector3(xb, top, z + depth * 0.5f));
            kit.Box(new Vector3(xa, top - 0.05f, z - depth * 0.5f), new Vector3(xb, top, z + depth * 0.5f));
            kit.Box(new Vector3(xa, f, z - depth * 0.5f), new Vector3(xb, f + 0.25f, z + depth * 0.5f));
            for (float x = xa + 2.4f; x < xb - 0.5f; x += 2.4f)
                kit.Box(new Vector3(x - 0.03f, f, z - depth * 0.5f - 0.01f), new Vector3(x + 0.03f, top, z + depth * 0.5f + 0.01f));
            kit.Sub = Books;
            kit.Box(new Vector3(xa + 0.06f, f + 0.25f, z - depth * 0.5f + 0.04f), new Vector3(xb - 0.06f, top - 0.05f, z + depth * 0.5f - 0.04f));
        }

        static void WallShelf(LibraryMeshKit kit, float xa, float xb, float zWall, float f)
        {
            float top = f + 2.2f;
            kit.Sub = Wood;
            kit.Box(new Vector3(xa, f, zWall), new Vector3(xb, f + 0.25f, zWall + 0.4f));
            kit.Box(new Vector3(xa, top - 0.05f, zWall), new Vector3(xb, top, zWall + 0.4f));
            kit.Box(new Vector3(xa, f, zWall), new Vector3(xa + 0.05f, top, zWall + 0.4f));
            kit.Box(new Vector3(xb - 0.05f, f, zWall), new Vector3(xb, top, zWall + 0.4f));
            kit.Sub = Books;
            kit.Box(new Vector3(xa + 0.05f, f + 0.25f, zWall), new Vector3(xb - 0.05f, top - 0.05f, zWall + 0.36f));
        }

        /// <summary>Reading table along X centred on z, with 2 chairs per side and two green-shaded lamps. Returns the
        /// position of the first chair on the +Z side (where a reader sits facing -Z).</summary>
        static Vector3 Table(LibraryMeshKit kit, float xa, float xb, float z, float f)
        {
            const float h = 0.62f, half = 0.6f; // table height for the 1.4 m characters
            kit.Sub = Wood;
            kit.Box(new Vector3(xa, f + h - 0.05f, z - half), new Vector3(xb, f + h, z + half));
            kit.Sub = Metal;
            foreach (float lx in new[] { xa + 0.15f, xb - 0.2f })
                foreach (float lz in new[] { z - half + 0.1f, z + half - 0.15f })
                    kit.Box(new Vector3(lx, f, lz), new Vector3(lx + 0.05f, f + h - 0.05f, lz + 0.05f));
            // centre divider with lamps
            kit.Sub = White;
            kit.Box(new Vector3(xa + 0.1f, f + h, z - 0.02f), new Vector3(xb - 0.1f, f + h + 0.18f, z + 0.02f));
            foreach (float lx in new[] { xa + 0.8f, xb - 0.8f })
            {
                kit.Sub = Metal;
                kit.Box(new Vector3(lx - 0.02f, f + h, z - 0.02f), new Vector3(lx + 0.02f, f + h + 0.38f, z + 0.02f));
                kit.Sub = Chair;
                kit.Box(new Vector3(lx - 0.18f, f + h + 0.34f, z - 0.1f), new Vector3(lx + 0.18f, f + h + 0.44f, z + 0.1f), bottom: true);
            }
            Vector3 first = default;
            bool firstSet = false;
            foreach (float side in new[] { 1f, -1f })
                foreach (float cx in new[] { xa + 0.8f, xb - 0.8f })
                {
                    float cz = z + side * (half + 0.3f);
                    kit.Sub = Chair;
                    kit.Box(new Vector3(cx - 0.22f, f + 0.36f, cz - 0.2f), new Vector3(cx + 0.22f, f + 0.42f, cz + 0.2f));
                    float backZ = cz + side * 0.2f;
                    kit.Box(new Vector3(cx - 0.22f, f + 0.42f, backZ - 0.03f), new Vector3(cx + 0.22f, f + 0.85f, backZ + 0.03f));
                    kit.Sub = Metal;
                    kit.Box(new Vector3(cx - 0.02f, f, cz - 0.02f), new Vector3(cx + 0.02f, f + 0.36f, cz + 0.02f));
                    if (!firstSet && side > 0f) { first = new Vector3(cx, f, cz + 0.6f); firstSet = true; }
                }
            return first;
        }

        static void AddLight(Transform parent, Vector3 pos)
        {
            var go = new GameObject("Light_Hall");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.intensity = 2.6f;
            l.range = 11f;
            l.color = new Color(1f, 0.97f, 0.92f);
            l.shadows = LightShadows.None;
        }
    }
}
