using System.Collections.Generic;
using CampusRx.Core;
using CampusRx.Interactions;
using UnityEditor;
using UnityEngine;

namespace CampusRx.Editor.Campus
{
    /// <summary>
    /// Teaching building (教学楼 / 求知楼, Reference/教学楼*, 教室.jpeg): dark grey-brown long-brick block with punched
    /// two-pane windows, a blank brick panel with a big "A" and vent-hole clusters on the left of the front, a
    /// recessed balcony strip (concrete slabs, dark railings) above a concrete entrance portal. Ground floor:
    /// entrance lobby → double door → lecture classroom (blackboard + projector screen + TVs on the front wall,
    /// raised podium with a lectern, rows of long white tables with orange chairs, windows with grey curtains
    /// along the left wall, grid ceiling with light strips).
    /// </summary>
    internal static class TeachingBuilding
    {
        const string NameKey = "building.teaching.name";
        const float ClassHalfDepth = 9f;   // classroom spans z [-9, 9] around the building centre (CampusPlace.Inside)
        const float PartT = 0.2f;
        const float CeilingY = 3.4f;
        const float PodiumDepth = 2.2f, PodiumH = 0.2f;
        const float RowPitch = 1.75f;
        const float TableDepth = 0.55f, TableH = 0.72f;

        // ------------------------------------------------------------------ exterior

        public static bool BuildExterior(ExteriorContext ctx)
        {
            var root = ctx.root;
            float w = ctx.spec.size.x, d = ctx.spec.size.y, hw = w * 0.5f, hd = d * 0.5f, H = ctx.storeyHeight;
            float top = Mathf.Max(1, ctx.spec.floors) * H;

            var winMat = TeachingTextures.Textured("M_Teach_FacadeWindow", "T_Teach_FacadeWindow", TeachingTextures.Window, new Vector2(1f / TeachingTextures.BayWidth, 1f / TeachingTextures.Storey));
            var brickMat = TeachingTextures.Textured("M_Teach_Brick", "T_Teach_Brick", TeachingTextures.Brick, new Vector2(1f / TeachingTextures.BayWidth, 1f / TeachingTextures.Storey));
            var concrete = GreyboxKit.LoadOrCreateMaterial("M_Teach_Concrete", new Color(0.72f, 0.71f, 0.68f));
            var plaster = GreyboxKit.LoadOrCreateMaterial("M_Teach_Plaster", new Color(0.93f, 0.92f, 0.89f));
            var metal = GreyboxKit.LoadOrCreateMaterial("M_Teach_Railing", new Color(0.16f, 0.17f, 0.18f));
            var dark = GreyboxKit.LoadOrCreateMaterial("M_Teach_GlassDark", new Color(0.17f, 0.21f, 0.24f));
            var cream = GreyboxKit.LoadOrCreateMaterial("M_Teach_Letter", new Color(0.95f, 0.92f, 0.84f));
            var glass = GreyboxKit.LoadOrCreateMaterial("M_Teach_GlassDoor", new Color(0.45f, 0.58f, 0.64f));
            glass.SetFloat("_Smoothness", 0.85f);

            // Hide the default greybox look but keep its colliders; ground-floor walls show white plaster inside.
            foreach (Transform c in root)
            {
                if (!c.TryGetComponent<MeshRenderer>(out var r)) continue;
                if (c.name == "Upper_Floors" || c.name == "Mass" || c.name == "Roof") r.enabled = false;
                else if (c.name.StartsWith("Wall_") || c.name == "Door_Lintel") r.sharedMaterial = plaster;
            }

            // Upper floors: windowed brick all round (UV in metres → tiled bays), flat roof.
            var upper = BuildingStyles.FacadeBox(root, "Facade_Upper", ctx.spec.size, H, top, winMat, ctx.roof, $"Facade_{ctx.spec.id}");
            ctx.meshes.Add(upper.GetComponent<MeshFilter>().sharedMesh);

            // Ground floor outside: brick with windows on sides/back, around the door on the front.
            var quads = new List<(Vector3 a, Vector3 b, float y0, float y1, Vector3 n, Material m)>();
            const float o = 0.02f;
            quads.Add((new Vector3(-hw, 0, -hd - o), new Vector3(hw, 0, -hd - o), 0f, H, Vector3.back, winMat));
            quads.Add((new Vector3(-hw - o, 0, -hd), new Vector3(-hw - o, 0, hd), 0f, H, Vector3.left, winMat));
            quads.Add((new Vector3(hw + o, 0, -hd), new Vector3(hw + o, 0, hd), 0f, H, Vector3.right, winMat));
            quads.Add((new Vector3(-hw, 0, hd + o), new Vector3(-4f, 0, hd + o), 0f, H, Vector3.forward, winMat));
            quads.Add((new Vector3(4f, 0, hd + o), new Vector3(hw, 0, hd + o), 0f, H, Vector3.forward, winMat));
            // Blank brick panel with the "A" (left of the front as seen from outside, upper floors).
            quads.Add((new Vector3(3.6f, 0, hd + o * 2f), new Vector3(hw, 0, hd + o * 2f), H, top, Vector3.forward, brickMat));
            // Parapet band all round.
            float par = 0.9f;
            quads.Add((new Vector3(-hw, 0, hd + o), new Vector3(hw, 0, hd + o), top, top + par, Vector3.forward, brickMat));
            quads.Add((new Vector3(-hw, 0, -hd - o), new Vector3(hw, 0, -hd - o), top, top + par, Vector3.back, brickMat));
            quads.Add((new Vector3(-hw - o, 0, -hd), new Vector3(-hw - o, 0, hd), top, top + par, Vector3.left, brickMat));
            quads.Add((new Vector3(hw + o, 0, -hd), new Vector3(hw + o, 0, hd), top, top + par, Vector3.right, brickMat));
            var shell = QuadMesh(root, "Facade_Ground", quads, $"Facade_{ctx.spec.id}_Ground");
            ctx.meshes.Add(shell);

            var ext = new GameObject("Teach_Exterior").transform;
            ext.SetParent(root, false);
            // Parapet coping.
            Block(ext, "Coping_F", new Vector3(0, top + par + 0.05f, hd - 0.12f), new Vector3(w + 0.1f, 0.1f, 0.3f), concrete);
            Block(ext, "Coping_B", new Vector3(0, top + par + 0.05f, -hd + 0.12f), new Vector3(w + 0.1f, 0.1f, 0.3f), concrete);
            Block(ext, "Coping_L", new Vector3(-hw + 0.12f, top + par + 0.05f, 0), new Vector3(0.3f, 0.1f, d), concrete);
            Block(ext, "Coping_R", new Vector3(hw - 0.12f, top + par + 0.05f, 0), new Vector3(0.3f, 0.1f, d), concrete);
            Block(ext, "Parapet_Inner", new Vector3(0, top + 0.02f, 0), new Vector3(w - 0.5f, 0.04f, d - 0.5f), ctx.roof);
            // Rooftop stair house with railing.
            Vector3 sh = new Vector3(hw - 5f, top + 1.6f, -hd + 6f);
            Block(ext, "StairHouse", sh, new Vector3(6f, 3.2f, 4.5f), brickMat);
            for (int i = 0; i < 12; i++)
                Block(ext, "StairHouse_Bar", sh + new Vector3(-2.75f + i * 0.5f, 2.0f, 2.2f), new Vector3(0.04f, 0.8f, 0.04f), metal);
            Block(ext, "StairHouse_Rail", sh + new Vector3(0, 2.4f, 2.2f), new Vector3(6f, 0.05f, 0.05f), metal);

            // Recessed balcony strip (loggia) in the middle of the front, above the entrance: concrete fins,
            // a dark back wall with doors, a slab and a black railing per floor.
            float lz = hd + 0.02f;
            Block(ext, "Loggia_Back", new Vector3(0, (H + top) * 0.5f, lz + 0.02f), new Vector3(7.2f, top - H, 0.04f), concrete);
            foreach (float sx in new[] { -1f, 1f })
                Block(ext, "Loggia_Fin", new Vector3(sx * 3.75f, (H + top) * 0.5f, lz + 0.8f), new Vector3(0.3f, top - H, 1.6f), concrete);
            for (int f = 1; f < ctx.spec.floors; f++)
            {
                float y = f * H;
                Block(ext, "Loggia_Slab", new Vector3(0, y - 0.08f, lz + 0.8f), new Vector3(7.2f, 0.16f, 1.6f), concrete);
                Block(ext, "Loggia_Door", new Vector3(-1.6f, y + 1.2f, lz + 0.05f), new Vector3(1.4f, 2.4f, 0.04f), dark);
                Block(ext, "Loggia_Window", new Vector3(1.6f, y + 1.7f, lz + 0.05f), new Vector3(2.2f, 1.6f, 0.04f), dark);
                Block(ext, "Loggia_Rail", new Vector3(0, y + 1.05f, lz + 1.55f), new Vector3(7.2f, 0.06f, 0.06f), metal);
                Block(ext, "Loggia_RailLow", new Vector3(0, y + 0.12f, lz + 1.55f), new Vector3(7.2f, 0.05f, 0.05f), metal);
                for (int i = 0; i < 31; i++)
                    Block(ext, "Loggia_Bar", new Vector3(-3.5f + i * 0.2333f, y + 0.58f, lz + 1.55f), new Vector3(0.025f, 0.95f, 0.025f), metal);
            }
            Block(ext, "Loggia_Top", new Vector3(0, top - 0.1f, lz + 0.8f), new Vector3(7.8f, 0.2f, 1.6f), concrete);

            // "A" and vent-hole clusters on the blank panel.
            float az = hd + 0.08f, ax = 7.8f, ay = Mathf.Min(top - 3f, 2.6f * H);
            BlockRot(ext, "Letter_A_L", new Vector3(ax - 0.33f, ay, az), new Vector3(0.32f, 2.2f, 0.08f), Quaternion.Euler(0, 0, -17f), cream);
            BlockRot(ext, "Letter_A_R", new Vector3(ax + 0.33f, ay, az), new Vector3(0.32f, 2.2f, 0.08f), Quaternion.Euler(0, 0, 17f), cream);
            Block(ext, "Letter_A_Bar", new Vector3(ax, ay - 0.35f, az), new Vector3(0.75f, 0.24f, 0.08f), cream);
            for (int f = 1; f < ctx.spec.floors; f++)
                for (int i = 0; i < 2; i++)
                    for (int j = 0; j < 3; j++)
                        Block(ext, "Vent", new Vector3(11.6f + i * 0.4f, f * H + 1.6f + j * 0.4f, hd + 0.04f), new Vector3(0.22f, 0.22f, 0.04f), dark);

            // Entrance: concrete portal (fins + canopy slab, flush with the first balcony floor), glass doors either side.
            float pd = 3.4f;
            foreach (float sx in new[] { -1f, 1f })
            {
                Block(ext, "Portal_Fin", new Vector3(sx * 3.8f, H * 0.5f, hd + pd * 0.5f), new Vector3(0.4f, H, pd), concrete, collider: true);
                Block(ext, "Storefront_Glass", new Vector3(sx * 2.75f, 1.45f, hd + 0.05f), new Vector3(2.5f, 2.7f, 0.06f), glass);
                Block(ext, "Storefront_Mullion", new Vector3(sx * 2.75f, 1.45f, hd + 0.09f), new Vector3(0.08f, 2.7f, 0.04f), metal);
                Block(ext, "Door_Jamb", new Vector3(sx * 1.5f, 1.4f, hd + 0.09f), new Vector3(0.1f, 2.8f, 0.08f), metal);
                Block(ext, "Storefront_Mullion", new Vector3(sx * 3.95f - sx * 0.05f, 1.45f, hd + 0.09f), new Vector3(0.08f, 2.7f, 0.04f), metal);
            }
            Block(ext, "Door_Transom", new Vector3(0, 3.1f, hd + 0.05f), new Vector3(7.6f, 0.6f, 0.06f), glass);
            Block(ext, "Door_Head", new Vector3(0, 2.82f, hd + 0.09f), new Vector3(7.6f, 0.08f, 0.06f), metal);
            Block(ext, "Portal_Canopy", new Vector3(0, H - 0.18f, hd + pd * 0.5f), new Vector3(8f, 0.36f, pd), concrete);
            Block(ext, "Portal_Paving", new Vector3(0, 0.015f, hd + pd * 0.5f + 0.3f), new Vector3(9f, 0.03f, pd + 0.6f), concrete);
            AddSign(ext, new Vector3(0f, H - 0.18f, hd + pd + 0.02f));
            return true;
        }

        static void AddSign(Transform parent, Vector3 local)
        {
            var sign = new GameObject("Sign_Name");
            sign.transform.SetParent(parent, false);
            sign.transform.localPosition = local;
            sign.transform.localRotation = Quaternion.identity;
            sign.AddComponent<TextMesh>();
            var ws = sign.AddComponent<CampusRx.UI.WorldSign>();
            var so = new SerializedObject(ws);
            so.FindProperty("textKey").stringValue = NameKey;
            so.FindProperty("shader").objectReferenceValue = Shader.Find("CampusRx/WorldText");
            so.FindProperty("letterHeight").floatValue = 0.26f;
            so.FindProperty("color").colorValue = new Color(0.20f, 0.20f, 0.21f);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Vertical quads with u = metres along the wall, v = metres up (facade materials tile per bay).</summary>
        static Mesh QuadMesh(Transform parent, string name, List<(Vector3 a, Vector3 b, float y0, float y1, Vector3 n, Material m)> quads, string meshName)
        {
            var mats = new List<Material>();
            var tris = new List<List<int>>();
            var v = new List<Vector3>(); var nn = new List<Vector3>(); var uv = new List<Vector2>();
            foreach (var q in quads)
            {
                int s = mats.IndexOf(q.m);
                if (s < 0) { mats.Add(q.m); tris.Add(new List<int>()); s = mats.Count - 1; }
                Vector3 a = q.a, b = q.b;
                float u0 = q.n.z != 0f ? a.x : a.z, u1 = q.n.z != 0f ? b.x : b.z;
                var p = new[] { new Vector3(a.x, q.y0, a.z), new Vector3(b.x, q.y0, b.z), new Vector3(b.x, q.y1, b.z), new Vector3(a.x, q.y1, a.z) };
                var t = new[] { new Vector2(u0, q.y0), new Vector2(u1, q.y0), new Vector2(u1, q.y1), new Vector2(u0, q.y1) };
                int i = v.Count;
                for (int k = 0; k < 4; k++) { v.Add(p[k]); nn.Add(q.n); uv.Add(t[k]); }
                bool flip = Vector3.Dot(Vector3.Cross(p[1] - p[0], p[2] - p[0]), q.n) < 0f;
                if (flip) tris[s].AddRange(new[] { i, i + 2, i + 1, i, i + 3, i + 2 });
                else tris[s].AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
            }
            var mesh = new Mesh { name = meshName };
            mesh.SetVertices(v); mesh.SetNormals(nn); mesh.SetUVs(0, uv);
            mesh.subMeshCount = tris.Count;
            for (int s = 0; s < tris.Count; s++) mesh.SetTriangles(tris[s], s);
            mesh.RecalculateBounds();
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = mats.ToArray();
            go.isStatic = true;
            return mesh;
        }

        static GameObject Block(Transform parent, string name, Vector3 pos, Vector3 size, Material mat, bool collider = false) =>
            GreyboxKit.LocalBlock(parent, name, pos, size, mat, collider);

        static GameObject BlockRot(Transform parent, string name, Vector3 pos, Vector3 size, Quaternion rot, Material mat)
        {
            var go = GreyboxKit.LocalBlock(parent, name, pos, size, mat, false);
            go.transform.localRotation = rot;
            return go;
        }

        // ------------------------------------------------------------------ preview

        /// <summary>EditorBridge: call CampusRx.Editor.Campus.TeachingBuilding.Preview → Temp/EditorBridge/preview/teaching_*.png</summary>
        public static void Preview()
        {
            var root = CampusRx.Editor.Automation.PreviewKit.Begin("teaching", interior: true);
            if (root == null) return;
            CampusRx.Editor.Automation.PreviewKit.Orbit(root, "teaching");
            var layout = AssetDatabase.LoadAssetAtPath<CampusLayout>(OsmCampusBuilder.LayoutPath);
            var spec = System.Linq.Enumerable.First(layout.buildings, b => b.id == "teaching");
            float hd = spec.size.y * 0.5f, cx = 0f;
            CampusRx.Editor.Automation.PreviewKit.Shoot(new Vector3(-6f, 1.7f, hd + 30f), new Vector3(-3f, 8f, hd), "teaching_photo");
            CampusRx.Editor.Automation.PreviewKit.Shoot(new Vector3(cx + 3f, 1.6f, ClassHalfDepth - 0.6f), new Vector3(cx, 1.3f, -ClassHalfDepth), "teaching_class_back");
            CampusRx.Editor.Automation.PreviewKit.Shoot(new Vector3(cx + 5f, 2.0f, -ClassHalfDepth + 2.6f), new Vector3(cx - 5f, 0.8f, 4f), "teaching_class_front");
            CampusRx.Editor.Automation.PreviewKit.Shoot(new Vector3(0f, 1.6f, hd - 0.8f), new Vector3(0f, 1.2f, 0f), "teaching_lobby");
        }

        // ------------------------------------------------------------------ interior

        /// <summary>Inside of the building (props, interactions). Building-local: +Z = door wall, origin = ground-floor centre.</summary>
        public static void BuildInterior(InteriorContext ctx) =>
            BuildClassroom(ctx.props, ctx.spec.id, ctx.w, ctx.d, ctx.storeyHeight, ctx.balance, ctx.save);

        static void BuildClassroom(Transform props, string placeId, float w, float d, float H, InteractionBalance balance, SaveService save)
        {
            float W2 = w * 0.5f - 0.3f, D2 = d * 0.5f - 0.3f;
            float z0 = -ClassHalfDepth, z1 = ClassHalfDepth;
            var plaster = GreyboxKit.LoadOrCreateMaterial("M_Teach_Plaster", new Color(0.93f, 0.92f, 0.89f));
            var wood = GreyboxKit.LoadOrCreateMaterial("M_Teach_WoodPanel", new Color(0.78f, 0.62f, 0.45f));
            var deskTop = GreyboxKit.LoadOrCreateMaterial("M_Teach_DeskTopGrey", new Color(0.70f, 0.71f, 0.72f));
            var deskPanel = GreyboxKit.LoadOrCreateMaterial("M_Teach_DeskPanel", new Color(0.80f, 0.79f, 0.76f));
            var chair = GreyboxKit.LoadOrCreateMaterial("M_Teach_Chair", new Color(0.85f, 0.45f, 0.24f));
            var metal = GreyboxKit.LoadOrCreateMaterial("M_Teach_Railing", new Color(0.16f, 0.17f, 0.18f));
            var board = GreyboxKit.LoadOrCreateMaterial("M_Class_Blackboard", new Color(0.24f, 0.34f, 0.29f));
            var frame = GreyboxKit.LoadOrCreateMaterial("M_Teach_Frame", new Color(0.75f, 0.76f, 0.76f));
            var screen = GreyboxKit.LoadOrCreateMaterial("M_Teach_Screen", new Color(0.97f, 0.97f, 0.96f));
            var slideBar = GreyboxKit.LoadOrCreateMaterial("M_Teach_SlideBar", new Color(0.25f, 0.43f, 0.66f));
            var tv = GreyboxKit.LoadOrCreateMaterial("M_Teach_TvScreen", new Color(0.18f, 0.32f, 0.50f));
            var curtain = GreyboxKit.LoadOrCreateMaterial("M_Teach_Curtain", new Color(0.62f, 0.64f, 0.65f));
            var windowGlow = GreyboxKit.LoadOrCreateMaterial("M_Teach_WindowView", new Color(0.78f, 0.88f, 0.92f));
            SetEmission(windowGlow, new Color(0.55f, 0.65f, 0.70f));
            var lightPanel = GreyboxKit.LoadOrCreateMaterial("M_Teach_LightPanel", new Color(1f, 0.99f, 0.95f));
            SetEmission(lightPanel, new Color(1.6f, 1.55f, 1.4f));
            var ceiling = TeachingTextures.Textured("M_Teach_Ceiling", "T_Teach_Ceiling", TeachingTextures.Ceiling, new Vector2(w / 1.2f, d / 1.2f));
            var floorTile = TeachingTextures.Textured("M_Teach_FloorTile", "T_Teach_FloorTile", TeachingTextures.FloorTile, new Vector2(2f * W2 / 1.2f, 2f * ClassHalfDepth / 1.2f));

            var room = new GameObject("Classroom").transform;
            room.SetParent(props, false);

            // Shell: ceiling, tiled floor, front wall (with a solid block behind it) and the lobby partition with a double door.
            Block(room, "Ceiling", new Vector3(0, CeilingY + 0.03f, 0), new Vector3(2f * W2, 0.06f, 2f * D2), ceiling);
            Block(room, "Floor_Tile", new Vector3(0, 0.026f, 0), new Vector3(2f * W2, 0.01f, 2f * ClassHalfDepth), floorTile);
            float backLen = z0 + D2;
            Block(room, "Rooms_Back", new Vector3(0, H * 0.5f, -D2 + backLen * 0.5f - PartT * 0.5f), new Vector3(2f * W2, H, backLen + PartT), plaster, collider: true);
            float doorHalf = 1.2f, segW = W2 - doorHalf;
            foreach (float sx in new[] { -1f, 1f })
                Block(room, "Partition_Lobby", new Vector3(sx * (doorHalf + segW * 0.5f), H * 0.5f, z1 + PartT * 0.5f), new Vector3(segW, H, PartT), plaster, collider: true);
            Block(room, "Partition_Lintel", new Vector3(0, (2.6f + H) * 0.5f, z1 + PartT * 0.5f), new Vector3(2f * doorHalf, H - 2.6f, PartT), plaster, collider: true);
            foreach (float sx in new[] { -1f, 1f })
                Block(room, "DoorFrame", new Vector3(sx * doorHalf, 1.3f, z1 + PartT * 0.5f), new Vector3(0.1f, 2.6f, PartT + 0.06f), wood);
            Block(room, "DoorFrame_Top", new Vector3(0, 2.62f, z1 + PartT * 0.5f), new Vector3(2f * doorHalf + 0.1f, 0.08f, PartT + 0.06f), wood);

            // Front wall: wood panelling, podium, blackboard, projector screen with a slide, TVs, lectern, clock.
            float fz = z0 + 0.02f;
            // White plastered front wall with a low wood wainscot (reference: two green boards flanking a central screen).
            Block(room, "FrontWall_Panel", new Vector3(0, CeilingY * 0.5f, fz), new Vector3(2f * W2, CeilingY, 0.04f), plaster);
            Block(room, "FrontWall_Wainscot", new Vector3(0, 0.45f, fz + 0.01f), new Vector3(2f * W2, 0.9f, 0.04f), wood);
            float podiumW = Mathf.Min(14f, 2f * W2 - 3f);
            Block(room, "Podium", new Vector3(0, PodiumH * 0.5f, z0 + PodiumDepth * 0.5f), new Vector3(podiumW, PodiumH, PodiumDepth), wood, collider: true);
            foreach (float sx in new[] { -1f, 1f })
            {
                float bx = sx * 4.1f;
                Block(room, "Blackboard_Frame", new Vector3(bx, 1.85f, fz + 0.04f), new Vector3(3.8f, 1.5f, 0.05f), frame);
                Block(room, "Blackboard", new Vector3(bx, 1.85f, fz + 0.07f), new Vector3(3.6f, 1.3f, 0.03f), board);
                Block(room, "ChalkTray", new Vector3(bx, 1.12f, fz + 0.12f), new Vector3(3.6f, 0.04f, 0.1f), frame);
            }
            Block(room, "Screen_Case", new Vector3(0, 3.22f, fz + 0.2f), new Vector3(4.2f, 0.14f, 0.16f), frame);
            Block(room, "Screen", new Vector3(0, 2.15f, fz + 0.16f), new Vector3(4f, 2.0f, 0.02f), screen);
            Block(room, "Slide_Title", new Vector3(0, 2.85f, fz + 0.18f), new Vector3(3.4f, 0.3f, 0.01f), slideBar);
            for (int i = 0; i < 4; i++)
                Block(room, "Slide_Line", new Vector3(-0.4f + (i % 2) * 0.3f, 2.4f - i * 0.28f, fz + 0.18f), new Vector3(2.4f - (i % 2) * 0.6f, 0.08f, 0.01f), deskPanel);
            foreach (float sx in new[] { -1f, 1f })
            {
                float tvx = sx * Mathf.Min(7.4f, W2 - 1.2f);
                if (Mathf.Abs(tvx) - 0.85f > 6.0f)
                {
                    Block(room, "TV_Frame", new Vector3(tvx, 2.1f, fz + 0.06f), new Vector3(1.7f, 1.0f, 0.08f), metal);
                    Block(room, "TV_Screen", new Vector3(tvx, 2.1f, fz + 0.11f), new Vector3(1.6f, 0.9f, 0.01f), tv);
                }
                Block(room, "Speaker", new Vector3(sx * 5.3f, 3.0f, fz + 0.1f), new Vector3(0.25f, 0.4f, 0.2f), metal);
            }
            Block(room, "Clock", new Vector3(-4.1f, 3.05f, fz + 0.05f), new Vector3(0.4f, 0.4f, 0.04f), screen);
            Block(room, "Clock_Rim", new Vector3(-4.1f, 3.05f, fz + 0.03f), new Vector3(0.46f, 0.46f, 0.03f), metal);
            float lx = 3.6f, lzz = z0 + 1.1f;
            Block(room, "Lectern", new Vector3(lx, PodiumH + 0.5f, lzz), new Vector3(1.3f, 1.0f, 0.75f), wood, collider: true);
            Block(room, "Lectern_Top", new Vector3(lx, PodiumH + 1.03f, lzz), new Vector3(1.4f, 0.05f, 0.85f), deskTop);
            Block(room, "Lectern_Monitor", new Vector3(lx - 0.2f, PodiumH + 1.3f, lzz - 0.15f), new Vector3(0.55f, 0.36f, 0.04f), metal);
            Block(room, "Projector", new Vector3(0, CeilingY - 0.35f, -1.5f), new Vector3(0.45f, 0.16f, 0.4f), screen);
            Block(room, "Projector_Pole", new Vector3(0, CeilingY - 0.14f, -1.5f), new Vector3(0.05f, 0.3f, 0.05f), metal);
            GreyboxKit.PlaceCharacter(props, "Teacher_Pharma", new Vector3(lx - 1.1f, PodiumH, lzz - 0.1f), 0f, "teacher_pharma");

            // Ceiling: light strips across the room, two AC cassettes.
            for (float z = z0 + 2.2f; z < z1 - 0.8f; z += 2.6f)
                for (int i = -2; i <= 2; i++)
                    Block(room, "LightStrip", new Vector3(i * 4.6f, CeilingY - 0.02f, z), new Vector3(1.4f, 0.04f, 0.22f), lightPanel);
            foreach (float sx in new[] { -1f, 1f })
                for (float acz = z0 + 4.5f; acz < z1 - 1.5f; acz += 6.5f)
                {
                    Block(room, "AC_Cassette", new Vector3(sx * 6.9f, CeilingY - 0.05f, acz), new Vector3(0.9f, 0.1f, 0.9f), screen);
                    Block(room, "AC_Grille", new Vector3(sx * 6.9f, CeilingY - 0.105f, acz), new Vector3(0.5f, 0.01f, 0.5f), deskPanel);
                }

            // Windows along the left (exterior) wall with grey curtains gathered beside each.
            float wx = -W2 + 0.02f;
            for (float z = z0 + 1.6f; z < z1 - 1.2f; z += 3.4f)
            {
                Block(room, "Window_View", new Vector3(wx, 1.9f, z + 1.1f), new Vector3(0.03f, 2.0f, 2.2f), windowGlow);
                Block(room, "Window_Mullion", new Vector3(wx + 0.03f, 1.9f, z + 1.1f), new Vector3(0.04f, 2.0f, 0.06f), frame);
                Block(room, "Window_Transom", new Vector3(wx + 0.03f, 2.4f, z + 1.1f), new Vector3(0.04f, 0.06f, 2.2f), frame);
                Block(room, "Window_Sill", new Vector3(wx + 0.08f, 0.88f, z + 1.1f), new Vector3(0.16f, 0.04f, 2.4f), deskTop);
                foreach (float e in new[] { -0.2f, 2.4f })
                    Block(room, "Curtain", new Vector3(wx + 0.12f, 1.95f, z + e), new Vector3(0.14f, 2.7f, 0.45f), curtain);
            }
            Block(room, "Curtain_Rail", new Vector3(wx + 0.12f, 3.32f, 0), new Vector3(0.04f, 0.04f, 2f * ClassHalfDepth), metal);
            // Back wall: notice board.
            Block(room, "NoticeBoard", new Vector3(-6f, 1.7f, z1 - 0.03f), new Vector3(4f, 1.2f, 0.04f), wood);
            var colours = new[] { slideBar, screen, chair, tv };
            for (int i = 0; i < 6; i++)
                Block(room, "Notice", new Vector3(-7.4f + i * 0.55f, 1.7f + (i % 2) * 0.25f, z1 - 0.06f), new Vector3(0.4f, 0.5f, 0.01f), colours[i % colours.Length]);

            // Rows of long tables (3 seats each), students face -z (the blackboard). Centre aisle stays clear.
            float[] groups = { -9.3f, -5.6f, -1.9f, 1.9f, 5.6f, 9.3f };
            int[] seats = { 2, 2, 2, 2, 2, 2 };
            int row = 0;
            for (float z = z0 + PodiumDepth + 1.4f; z < z1 - 1.8f; z += RowPitch, row++)
                for (int col = 0; col < groups.Length; col++)
                {
                    float gx = groups[col];
                    if (Mathf.Abs(gx) + 1.2f > W2 - 0.9f) continue;
                    float len = seats[col] * 1.1f + 0.2f;
                    var c = new Vector3(gx, 0f, z);
                    var desk = GreyboxKit.LocalBlock(props, $"Desk_{row}_{col}", c + Vector3.up * (TableH * 0.5f), new Vector3(len, TableH, TableDepth), deskTop);
                    desk.GetComponent<Renderer>().enabled = false;
                    CampusStage2Content.AddSeat(desk, placeId, balance, save);
                    var t = desk.transform;
                    Block(t.parent, $"Desk_{row}_{col}_Top", c + new Vector3(0, TableH - 0.02f, 0), new Vector3(len, 0.04f, TableDepth), deskTop);
                    Block(t.parent, $"Desk_{row}_{col}_Panel", c + new Vector3(0, TableH - 0.22f, -TableDepth * 0.5f + 0.02f), new Vector3(len - 0.1f, 0.36f, 0.03f), deskPanel);
                    foreach (float sx in new[] { -1f, 1f })
                        Block(t.parent, $"Desk_{row}_{col}_Leg", c + new Vector3(sx * (len * 0.5f - 0.06f), (TableH - 0.04f) * 0.5f, 0), new Vector3(0.05f, TableH - 0.04f, TableDepth - 0.08f), metal);
                    for (int s = 0; s < seats[col]; s++)
                    {
                        var sc = c + new Vector3((s - (seats[col] - 1) * 0.5f) * 1.1f, 0f, 0.58f);
                        Block(t.parent, $"Desk_{row}_{col}_Seat", sc + new Vector3(0, 0.44f, 0), new Vector3(0.46f, 0.05f, 0.42f), chair);
                        Block(t.parent, $"Desk_{row}_{col}_Back", sc + new Vector3(0, 0.72f, 0.2f), new Vector3(0.46f, 0.4f, 0.04f), chair);
                        Block(t.parent, $"Desk_{row}_{col}_ChairLeg", sc + new Vector3(0, 0.21f, 0), new Vector3(0.4f, 0.42f, 0.36f), metal);
                    }
                }

            // Lobby: ceiling lights, two plants by the door, a directory board on the partition.
            var plant = GreyboxKit.LoadOrCreateMaterial("M_Teach_Plant", new Color(0.30f, 0.52f, 0.28f));
            var pot = GreyboxKit.LoadOrCreateMaterial("M_Teach_Pot", new Color(0.48f, 0.36f, 0.27f));
            foreach (float sx in new[] { -1f, 1f })
            {
                Block(room, "Plant_Pot", new Vector3(sx * 2.4f, 0.3f, D2 - 1.0f), new Vector3(0.6f, 0.6f, 0.6f), pot, collider: true);
                BlockRot(room, "Plant_Leaves", new Vector3(sx * 2.4f, 1.1f, D2 - 1.0f), new Vector3(0.8f, 0.8f, 0.8f), Quaternion.Euler(35f, 45f, 0f), plant);
                Block(room, "Lobby_Column", new Vector3(sx * 7f, H * 0.5f, (z1 + D2) * 0.5f), new Vector3(0.7f, H, 0.7f), plaster, collider: true);
            }
            Block(room, "Directory_Board", new Vector3(-6f, 1.7f, z1 + PartT + 0.03f), new Vector3(3f, 1.6f, 0.05f), slideBar);
            for (int i = 0; i < 5; i++)
                Block(room, "Directory_Line", new Vector3(-6f, 2.2f - i * 0.25f, z1 + PartT + 0.06f), new Vector3(2.4f, 0.06f, 0.01f), screen);
            for (float z = z1 + 2.5f; z < D2 - 1f; z += 3.5f)
                for (int i = -2; i <= 2; i++)
                    Block(room, "LightPanel_Lobby", new Vector3(i * 4.6f, CeilingY - 0.02f, z), new Vector3(0.6f, 0.04f, 0.6f), lightPanel);

            AddLight(room, "Light_Class_Front", new Vector3(0, CeilingY - 0.4f, z0 + 4f), 4f, 13f);
            AddLight(room, "Light_Class_Back", new Vector3(0, CeilingY - 0.4f, z1 - 4f), 3f, 13f);
            AddLight(room, "Light_Lobby", new Vector3(0, CeilingY - 0.4f, (z1 + D2) * 0.5f), 3f, 14f);
        }

        static void SetEmission(Material m, Color c)
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", c);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            EditorUtility.SetDirty(m);
        }

        static void AddLight(Transform parent, string name, Vector3 pos, float intensity, float range)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.intensity = intensity;
            l.range = range;
            l.color = new Color(1f, 0.97f, 0.92f);
            l.shadows = LightShadows.None;
        }
    }
}
