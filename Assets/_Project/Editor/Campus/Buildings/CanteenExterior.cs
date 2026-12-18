using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace CampusRx.Editor.Campus
{
    /// <summary>
    /// Canteen exterior after Reference/2食堂2.jpeg and 2食堂5.jpeg: a three-storey block with a grey
    /// aluminium-and-glass curtain wall, a white end wall on the left, a dark grey brick stair tower on the right
    /// carrying the vertical name (第一食堂), a deep flat roof whose front cantilevers out as a white louvred
    /// pergola on slender round columns, and a glazed ground floor with red banners and an eave over the entrance.
    /// The default ground-floor walls stay (colliders, white inside the hall); the facade skins sit just outside them.
    /// </summary>
    internal static class CanteenExterior
    {
        public const string Sign1Key = "canteen.sign_1";
        public const string Sign2Key = "canteen.sign_2";
        public const string BannerKey = "canteen.banner";
        public const string BannerMenuKey = "canteen.banner_menu";

        const float Gap = 0.04f;      // facade skins sit this far outside the greybox walls
        const float TowerWidth = 5.0f, TowerOut = 0.8f, FinWidth = 1.4f, FinOut = 1.2f;
        const float PergolaDepth = 3.0f, ColumnZ = 2.7f;

        public static void Build(ExteriorContext ctx)
        {
            var root = ctx.root;
            float w = ctx.spec.size.x, d = ctx.spec.size.y, h = ctx.storeyHeight;
            float H = Mathf.Max(1, ctx.spec.floors) * h;
            float fz = d * 0.5f, lx = -w * 0.5f, rx = w * 0.5f;

            var white = GreyboxKit.LoadOrCreateMaterial("M_Canteen_Frame", new Color(0.93f, 0.93f, 0.91f));
            var column = GreyboxKit.LoadOrCreateMaterial("M_Canteen_Column", new Color(0.86f, 0.87f, 0.87f));
            var stone = GreyboxKit.LoadOrCreateMaterial("M_Canteen_Stone", new Color(0.82f, 0.81f, 0.78f));
            var dark = GreyboxKit.LoadOrCreateMaterial("M_Canteen_DarkFrame", new Color(0.24f, 0.26f, 0.28f));
            var banner = GreyboxKit.LoadOrCreateMaterial("M_Canteen_Banner", new Color(0.70f, 0.20f, 0.17f));
            var paving = GreyboxKit.LoadOrCreateMaterial("M_Canteen_Paving", new Color(0.70f, 0.68f, 0.64f));
            var innerWall = GreyboxKit.LoadOrCreateMaterial("M_Canteen_InnerWall", new Color(0.93f, 0.92f, 0.89f));
            var curtain = CanteenTextures.Curtain(h);
            var storefront = CanteenTextures.Storefront(h);
            var brick = CanteenTextures.Brick();

            // Greybox: keep colliders, hide the masses, ground-floor walls become the hall's white inner walls.
            bool enterable = root.Find("Wall_Back") != null;
            foreach (var n in new[] { "Upper_Floors", "Mass", "Roof" })
                if (root.Find(n) is Transform t && t.TryGetComponent<MeshRenderer>(out var r)) r.enabled = false;
            foreach (var n in new[] { "Wall_Back", "Wall_Left", "Wall_Right", "Wall_Front_L", "Wall_Front_R", "Door_Lintel" })
                if (root.Find(n) is Transform t && t.TryGetComponent<MeshRenderer>(out var r)) r.sharedMaterial = innerWall;

            float doorHalf = 1.5f, doorH = 2.8f;
            if (root.Find("Door_Lintel") is Transform lintel)
            {
                doorHalf = lintel.localScale.x * 0.5f;
                doorH = lintel.localPosition.y - lintel.localScale.y * 0.5f;
            }

            float bodyL = lx + FinWidth, bodyR = rx - TowerWidth;   // curtain wall between the fin and the tower

            // --- Facade skins (metre UVs) ---
            var ground = new Skin();
            if (enterable)
            {
                ground.Wall(2, fz + Gap, +1, bodyL, -doorHalf, 0f, h, 1.6f);
                ground.Wall(2, fz + Gap, +1, doorHalf, bodyR, 0f, h, 1.6f);
                ground.Wall(2, fz + Gap, +1, -doorHalf, doorHalf, doorH, h, 1.6f);
            }
            else ground.Wall(2, fz + Gap, +1, bodyL, bodyR, 0f, h, 1.6f);
            ground.Wall(2, -fz - Gap, -1, lx, bodyR, 0f, h, 0f);
            Emit(root, "Skin_GroundFloor", ground, storefront, ctx);

            var upper = new Skin();
            upper.Wall(2, fz + Gap, +1, bodyL, bodyR, h, H, 1.6f);
            upper.Wall(2, -fz - Gap, -1, lx, bodyR, h, H, 0f);
            Emit(root, "Skin_Upper", upper, curtain, ctx);

            // --- Stair tower (grey brick, right end, a little proud of the front) ---
            float towerTop = H + 1.8f, tz = fz + TowerOut;
            var tower = new Skin();
            tower.Wall(2, tz, +1, bodyR, rx + Gap, 0f, towerTop, 0f);
            tower.Wall(2, -fz - Gap, -1, bodyR, rx + Gap, 0f, towerTop, 0f);
            tower.Wall(0, rx + Gap, +1, -fz - Gap, tz, 0f, towerTop, 0f);
            tower.Wall(0, bodyR, -1, fz, tz, 0f, towerTop, 0f);
            tower.Wall(0, bodyR, -1, -fz - Gap, fz, H, towerTop, 0f);
            tower.Top(bodyR, rx + Gap, -fz - Gap, tz, towerTop);
            var towerGo = Emit(root, "Stair_Tower", tower, brick, ctx);
            var towerCol = towerGo.AddComponent<BoxCollider>();
            towerCol.center = new Vector3(rx - TowerWidth * 0.5f, towerTop * 0.5f, fz + TowerOut * 0.5f);
            towerCol.size = new Vector3(TowerWidth, towerTop, TowerOut);
            float tcx = rx - TowerWidth * 0.5f + Gap * 0.5f;
            // Light stone bands at the floor lines and a coping on top, as in 2食堂2.
            foreach (float y in new[] { h, h * 2f, H })
                Block(root, "Tower_Band", new Vector3(tcx, y, (tz - fz - Gap) * 0.5f), new Vector3(TowerWidth + 0.16f, 0.22f, tz + fz + Gap + 0.16f), stone);
            Block(root, "Tower_Coping", new Vector3(tcx, towerTop + 0.1f, (tz - fz) * 0.5f), new Vector3(TowerWidth + 0.24f, 0.2f, tz + fz + 0.24f), stone);
            // Narrow stair windows on the outer side.
            Block(root, "Tower_StairWindow", new Vector3(rx + Gap + 0.02f, H * 0.5f + 1f, fz - 2.2f), new Vector3(0.04f, H - 2f, 0.9f), dark);
            // Vertical name in white characters on the tower front.
            string signKey = ctx.spec.id == "canteen_2" ? Sign2Key : Sign1Key;
            Sign(root, "Name_Sign", signKey, new Vector3(tcx, H * 0.5f + 1.6f, tz + 0.03f), 180f, 1.1f,
                new Color(0.97f, 0.97f, 0.95f), sans: true);

            // --- White end wall on the left (fin proud of the front, full side face) ---
            float finTop = H + 0.9f;
            Block(root, "EndWall_Front", new Vector3(lx + FinWidth * 0.5f, finTop * 0.5f, fz + FinOut * 0.5f), new Vector3(FinWidth, finTop, FinOut), white, collider: true);
            Block(root, "EndWall_Side", new Vector3(lx, finTop * 0.5f, FinOut * 0.5f), new Vector3(0.14f, finTop, d + FinOut), white, collider: true);
            Block(root, "EndWall_Top", new Vector3(lx + FinWidth * 0.5f, finTop - 0.3f, 0f), new Vector3(FinWidth, 0.6f, d), white);

            // --- Roof slab + cantilevered louvre pergola on round columns ---
            Block(root, "Roof_Slab", new Vector3((lx + bodyR) * 0.5f, H + 0.3f, 0f), new Vector3(bodyR - lx, 0.6f, d + 0.3f), white, collider: true);
            Block(root, "Roof_Top", new Vector3((lx + bodyR) * 0.5f, H + 0.61f, -0.2f), new Vector3(bodyR - lx - 0.6f, 0.02f, d - 0.4f), ctx.roof);
            float pz = fz + PergolaDepth * 0.5f;
            float pl = bodyL, pr = bodyR;
            Block(root, "Pergola_Edge", new Vector3((pl + pr) * 0.5f, H + 0.25f, fz + PergolaDepth - 0.2f), new Vector3(pr - pl, 0.7f, 0.4f), white);
            Block(root, "Pergola_Back", new Vector3((pl + pr) * 0.5f, H + 0.4f, fz + 0.15f), new Vector3(pr - pl, 0.4f, 0.3f), white);
            for (float x = pl + 0.6f; x < pr - 0.3f; x += 1.2f)
                Block(root, "Pergola_Louvre", new Vector3(x, H + 0.3f, pz), new Vector3(0.16f, 0.6f, PergolaDepth - 0.2f), white);
            // Columns, evenly spaced, none in front of the door (or the vending machine beside it).
            float c0 = bodyL + 2.4f, c1 = bodyR - 1.6f;
            int count = Mathf.Max(2, Mathf.RoundToInt((c1 - c0) / 6.4f) + 1);
            for (int i = 0; i < count; i++)
            {
                float x = Mathf.Lerp(c0, c1, i / (float)(count - 1));
                if (Mathf.Abs(x) < 4.6f) continue;
                var col = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                col.name = "Column";
                col.transform.SetParent(root, false);
                col.transform.localPosition = new Vector3(x, H * 0.5f, fz + ColumnZ);
                col.transform.localScale = new Vector3(0.55f, H * 0.5f, 0.55f);
                col.GetComponent<Renderer>().sharedMaterial = column;
                col.isStatic = true;
                Block(root, "Column_Base", new Vector3(x, 0.15f, fz + ColumnZ), new Vector3(0.8f, 0.3f, 0.8f), stone);
            }
            // Floor slabs reach out to the column line between floors (light ribs, as in 2食堂5).
            foreach (float y in new[] { h * 2f })
                Block(root, "Slab_Edge", new Vector3((pl + pr) * 0.5f, y, fz + 0.5f), new Vector3(pr - pl, 0.25f, 1.0f), white);

            // --- Ground floor: eave over the shop front, red banners, entrance ---
            Block(root, "Eave", new Vector3((bodyL + bodyR) * 0.5f, h + 0.1f, fz + 0.9f), new Vector3(bodyR - bodyL, 0.3f, 1.8f), white);
            Block(root, "Eave_Soffit", new Vector3((bodyL + bodyR) * 0.5f, h - 0.06f, fz + 0.9f), new Vector3(bodyR - bodyL, 0.02f, 1.76f), stone);
            float bw = Mathf.Min(9f, (bodyR - bodyL) * 0.5f - 4f);
            if (bw > 3f)
            {
                float bx = (doorHalf + 2.4f + bw * 0.5f);
                Block(root, "Banner_L", new Vector3(-bx, doorH + 0.35f, fz + Gap + 0.04f), new Vector3(bw, 0.55f, 0.06f), banner);
                Block(root, "Banner_R", new Vector3(bx, doorH + 0.35f, fz + Gap + 0.04f), new Vector3(bw, 0.55f, 0.06f), banner);
                Sign(root, "Banner_L_Text", BannerKey, new Vector3(-bx, doorH + 0.35f, fz + Gap + 0.08f), 180f, 0.34f, new Color(1f, 0.95f, 0.85f), sans: true);
                Sign(root, "Banner_R_Text", BannerMenuKey, new Vector3(bx, doorH + 0.35f, fz + Gap + 0.08f), 180f, 0.34f, new Color(1f, 0.95f, 0.85f), sans: true);
            }
            // Door frame (dark aluminium) and the open glass leaves folded back against the jambs.
            float zf = fz + Gap + 0.03f;
            Block(root, "Door_Jamb_L", new Vector3(-doorHalf - 0.06f, doorH * 0.5f, zf), new Vector3(0.12f, doorH, 0.12f), dark);
            Block(root, "Door_Jamb_R", new Vector3(doorHalf + 0.06f, doorH * 0.5f, zf), new Vector3(0.12f, doorH, 0.12f), dark);
            Block(root, "Door_Head", new Vector3(0f, doorH + 0.06f, zf), new Vector3(doorHalf * 2f + 0.24f, 0.12f, 0.12f), dark);
            if (!enterable)
                Block(root, "Door_Closed", new Vector3(0f, doorH * 0.5f, fz + Gap + 0.01f), new Vector3(doorHalf * 2f, doorH, 0.02f), dark);
            Block(root, "Entrance_Paving", new Vector3((bodyL + bodyR) * 0.5f, 0.012f, fz + ColumnZ * 0.5f + 0.3f), new Vector3(bodyR - bodyL, 0.02f, ColumnZ + 1.2f), paving);
        }

        // ------------------------------------------------------------------ helpers

        static GameObject Block(Transform root, string name, Vector3 pos, Vector3 size, Material mat, bool collider = false) =>
            GreyboxKit.LocalBlock(root, name, pos, size, mat, collider);

        static GameObject Emit(Transform root, string name, Skin skin, Material mat, ExteriorContext ctx)
        {
            var mesh = skin.ToMesh($"Canteen_{name}_{ctx.spec.id}");
            ctx.meshes.Add(mesh);
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            go.isStatic = true;
            return go;
        }

        /// <summary>Localized 3D lettering (WorldSign). yaw 180 = readable from +Z.</summary>
        internal static GameObject Sign(Transform parent, string name, string key, Vector3 localPos, float yaw, float letterHeight, Color color, bool sans = false)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            go.AddComponent<TextMesh>();
            var ws = go.AddComponent<CampusRx.UI.WorldSign>();
            var so = new SerializedObject(ws);
            so.FindProperty("textKey").stringValue = key;
            so.FindProperty("letterHeight").floatValue = letterHeight;
            so.FindProperty("color").colorValue = color;
            so.FindProperty("shader").objectReferenceValue = Shader.Find("CampusRx/WorldText");
            if (sans)
            {
                var fonts = so.FindProperty("fontNames");
                var names = new[] { "PingFang SC", "Microsoft YaHei", "Noto Sans CJK SC", "Heiti SC", "STHeiti" };
                fonts.arraySize = names.Length;
                for (int i = 0; i < names.Length; i++) fonts.GetArrayElementAtIndex(i).stringValue = names[i];
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            return go;
        }

        /// <summary>Axis-aligned facade quads with metre UVs (u along the wall, v = height).</summary>
        sealed class Skin
        {
            readonly List<Vector3> verts = new List<Vector3>();
            readonly List<Vector3> normals = new List<Vector3>();
            readonly List<Vector2> uvs = new List<Vector2>();
            readonly List<int> tris = new List<int>();

            /// <param name="axis">2 = wall in a z plane (runs along x), 0 = wall in an x plane (runs along z).</param>
            /// <param name="sign">Which way the face points along that axis.</param>
            /// <param name="uOffset">Added to u, to line texture bays up with the door.</param>
            public void Wall(int axis, float plane, int sign, float a0, float a1, float y0, float y1, float uOffset)
            {
                if (a1 - a0 < 0.01f || y1 - y0 < 0.01f) return;
                Vector3 P(float a, float y) => axis == 2 ? new Vector3(a, y, plane) : new Vector3(plane, y, a);
                var n = axis == 2 ? new Vector3(0f, 0f, sign) : new Vector3(sign, 0f, 0f);
                // u increases to the viewer's right.
                bool flip = axis == 2 ? sign > 0 : sign < 0;
                float U(float a) => flip ? -(a + uOffset) : a + uOffset;
                Quad(P(a0, y0), P(a1, y0), P(a1, y1), P(a0, y1), n,
                    new Vector2(U(a0), y0), new Vector2(U(a1), y0), new Vector2(U(a1), y1), new Vector2(U(a0), y1));
            }

            public void Top(float x0, float x1, float z0, float z1, float y)
            {
                Quad(new Vector3(x0, y, z0), new Vector3(x1, y, z0), new Vector3(x1, y, z1), new Vector3(x0, y, z1), Vector3.up,
                    new Vector2(x0, z0), new Vector2(x1, z0), new Vector2(x1, z1), new Vector2(x0, z1));
            }

            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud)
            {
                int i = verts.Count;
                verts.Add(a); verts.Add(b); verts.Add(c); verts.Add(d);
                for (int k = 0; k < 4; k++) normals.Add(n);
                uvs.Add(ua); uvs.Add(ub); uvs.Add(uc); uvs.Add(ud);
                bool front = Vector3.Dot(Vector3.Cross(b - a, c - a), n) > 0f;
                if (front) tris.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
                else tris.AddRange(new[] { i, i + 2, i + 1, i, i + 3, i + 2 });
            }

            public Mesh ToMesh(string name)
            {
                var m = new Mesh { name = name };
                m.SetVertices(verts);
                m.SetNormals(normals);
                m.SetUVs(0, uvs);
                m.SetTriangles(tris, 0);
                m.RecalculateBounds();
                return m;
            }
        }
    }
}
