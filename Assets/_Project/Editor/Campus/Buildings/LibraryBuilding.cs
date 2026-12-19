using CampusRx.Core;
using CampusRx.Editor.Automation;
using UnityEngine;

namespace CampusRx.Editor.Campus
{
    /// <summary>
    /// Library (图书馆) and the pharmacy museum beside it (药学博物馆), Reference/图书馆和镜湖.png, 图书馆镜湖2.jpeg,
    /// 图书馆后面.jpeg. The library is a square light-grey stone tower (stone grid over recessed bands of dark
    /// blue-grey glass) standing on a wide two-storey podium; a deep entrance recess under the tower's front with
    /// a broad flight of steps up to the podium terrace; a paved plaza with small trees in front.
    /// The museum is built by MuseumBuilding. Both are exterior only.
    /// </summary>
    internal static class LibraryBuilding
    {
        // Submeshes of the library mesh.
        const int Stone = 0, StoneLight = 1, GlassDark = 2, GlassLight = 3, Paving = 4, DarkWall = 5, Metal = 6;

        const float PodiumHeight = 9f;      // two storeys of 4.5 m
        internal const float TerraceHeight = 4.5f;   // top of the entrance steps
        const float StepRise = 0.25f;
        const float TowerRowHeight = 4f;
        const int TowerRows = 5;
        const float TowerRecess = 0.7f;
        const float PodiumRecess = 0.6f;
        const float PlazaDepth = 16f;       // paved square in front of the footprint

        public static bool BuildExterior(ExteriorContext ctx)
        {
            ClearDefault(ctx.root);
            if (ctx.spec.kind == BuildingKind.Museum || ctx.spec.id == "museum")
                MuseumBuilding.Build(ctx);
            else
                BuildLibrary(ctx);
            return true;
        }

        internal static void ClearDefault(Transform root)
        {
            for (int i = root.childCount - 1; i >= 0; i--)
                Object.DestroyImmediate(root.GetChild(i).gameObject);
        }

        internal static Material[] Materials() => new[]
        {
            LibraryTextures.Stone("M_Lib_Stone", "#C9C6BE"),
            LibraryTextures.Stone("M_Lib_StoneLight", "#D8D5CD"),
            LibraryTextures.Glass("M_Lib_GlassDark", "#5F7480", "#8A979E", 0.7f),
            LibraryTextures.Glass("M_Lib_GlassLight", "#8FA9B6", "#C9C6BE", 0.7f),
            LibraryTextures.Paving("M_Lib_Paving", "#CBC6BB"),
            LibraryTextures.Stone("M_Lib_DarkWall", "#5E5955"),   // 正面深灰外墙 (Reference/下载.jpeg)
            GreyboxKit.LoadOrCreateMaterial("M_Lib_Metal", new Color(0.24f, 0.25f, 0.27f)), // 深灰铝板 / 栏杆
        };

        static float[] Bays(int count, float window, float pier, float end)
        {
            var a = new float[count * 2 + 1];
            a[0] = -end;
            for (int i = 0; i < count; i++)
            {
                a[1 + i * 2] = window;
                a[2 + i * 2] = i == count - 1 ? -end : -pier;
            }
            return a;
        }

        /// <summary>Key planes of the library in building-local metres (shared by the exterior and the reading hall).</summary>
        internal readonly struct Plan
        {
            public readonly float hw, hd, ex, tx, zp, zf, zb, zt;
            public Plan(Vector2 size)
            {
                hw = size.x * 0.5f; hd = size.y * 0.5f;
                ex = Mathf.Clamp(size.x * 0.24f, 6f, hw - 4f);   // half width of the entrance recess
                tx = hw - 3f;                                     // tower half width
                zp = hd - 5f;                                     // podium / wing front
                zf = zp - 2.5f;                                   // tower front
                zb = Mathf.Max(-hd + 2f, zf - 2f * tx * 1.05f);   // tower back
                zt = zf - 6.5f;                                   // entrance glass wall (back of the terrace)
            }
            /// <summary>Reading hall (阅览大厅) behind the entrance glass: floor at the terrace, ceiling under the crown band.</summary>
            public float HallX0 => -hw + PodiumRecess + WallT;
            public float HallX1 => hw - PodiumRecess - WallT;
            public float HallZ0 => -hd + PodiumRecess + WallT;
            public float HallZ1 => zt - WallT;
            public float Floor => TerraceHeight;
            public float Ceiling => PodiumHeight - 1.6f;
        }

        internal const float WallT = 0.3f;     // reading hall wall thickness
        internal const float DoorHalf = 2.4f;  // half width of the entrance door opening
        internal const float DoorHeight = 3.2f;

        static void BuildLibrary(ExteriorContext ctx)
        {
            float W = ctx.spec.size.x, D = ctx.spec.size.y;
            var plan = new Plan(ctx.spec.size);
            float hw = plan.hw, hd = plan.hd, ex = plan.ex, tx = plan.tx, zp = plan.zp, zf = plan.zf, zb = plan.zb, zt = plan.zt;
            float ph = PodiumHeight;

            var kit = new LibraryMeshKit(7);

            // ---------------- podium: back block across the full width + two front wings, terrace notch between
            float r = PodiumRecess, crown = ph - 1.6f;
            kit.Sub = GlassDark;
            // Ground storey solid; above the terrace the back block is a hollow reading hall (thin glass walls,
            // ceiling = underside of the crown band, floor = top of the ground storey).
            kit.Box(new Vector3(-hw + r, 0f, -hd + r), new Vector3(hw - r, TerraceHeight, zt));
            kit.Box(new Vector3(-hw + r, TerraceHeight, -hd + r), new Vector3(hw - r, crown, -hd + r + WallT));
            kit.Box(new Vector3(-hw + r, TerraceHeight, -hd + r), new Vector3(-hw + r + WallT, crown, zt));
            kit.Box(new Vector3(hw - r - WallT, TerraceHeight, -hd + r), new Vector3(hw - r, crown, zt));
            kit.Box(new Vector3(-hw + r, TerraceHeight, zt - WallT), new Vector3(-ex, crown, zt));
            kit.Box(new Vector3(ex, TerraceHeight, zt - WallT), new Vector3(hw - r, crown, zt));
            kit.Box(new Vector3(ex, 0f, zt - 0.1f), new Vector3(hw - r, crown, zp - r));
            kit.Box(new Vector3(-hw + r, 0f, zt - 0.1f), new Vector3(-ex, crown, zp - r));
            float rowH = (crown) / 2f;
            var outer = LibraryFace.Around(-hw, hw, -hd, zp);
            int sideBays = Mathf.Max(3, Mathf.RoundToInt((zp + hd) / 3.4f));
            outer[1].Grid(kit, Stone, Bays(sideBays, 1.6f, 1.6f, 1.4f), 0f, 2, rowH, 0.5f, r);
            outer[3].Grid(kit, Stone, Bays(sideBays, 1.6f, 1.6f, 1.4f), 0f, 2, rowH, 0.5f, r);
            outer[2].Grid(kit, Stone, Bays(Mathf.Max(3, Mathf.RoundToInt(W / 3.4f)), 1.6f, 1.6f, 1.4f), 0f, 2, rowH, 0.5f, r);
            float wingW = hw - ex;
            // Wing fronts: square light-stone columns with tall glass between them (柱廊, Reference/下载.jpeg).
            kit.Sub = GlassLight;
            kit.Box(new Vector3(ex, 0f, zp - r - 0.9f), new Vector3(hw - r, crown, zp - r));
            kit.Box(new Vector3(-hw + r, 0f, zp - r - 0.9f), new Vector3(-ex, crown, zp - r));
            var wingFront = Bays(Mathf.Max(2, Mathf.RoundToInt(wingW / 4.2f)), 3.2f, 0.9f, 1.0f);
            new LibraryFace(new Vector3((ex + hw) * 0.5f, 0f, zp), Vector3.forward, wingW).Grid(kit, StoneLight, wingFront, 0f, 2, rowH, 0.45f, r + 0.9f);
            new LibraryFace(new Vector3(-(ex + hw) * 0.5f, 0f, zp), Vector3.forward, wingW).Grid(kit, StoneLight, wingFront, 0f, 2, rowH, 0.45f, r + 0.9f);
            kit.Sub = Stone;
            // inner wing walls facing the terrace, and the plinth under the tower / behind the entrance
            kit.Box(new Vector3(ex, 0f, zt), new Vector3(ex + r, ph, zp));
            kit.Box(new Vector3(-ex - r, 0f, zt), new Vector3(-ex, ph, zp));
            kit.Box(new Vector3(-ex, 0f, -hd + r + 0.05f), new Vector3(ex, TerraceHeight, zt));
            // terrace (top of the steps)
            kit.Box(new Vector3(-ex, 0f, zt), new Vector3(ex, TerraceHeight, zp));
            // crown band + parapet
            kit.Sub = StoneLight;
            kit.Box(new Vector3(-hw, crown, -hd), new Vector3(hw, ph, zt), bottom: true); // underside = hall ceiling
            kit.Box(new Vector3(ex, crown, zt - 0.01f), new Vector3(hw, ph, zp));
            kit.Box(new Vector3(-hw, crown, zt - 0.01f), new Vector3(-ex, ph, zp));
            const float rim = 0.35f, rimH = 0.7f;
            kit.Box(new Vector3(-hw, ph, -hd), new Vector3(hw, ph + rimH, -hd + rim));
            kit.Box(new Vector3(-hw, ph, -hd), new Vector3(-hw + rim, ph + rimH, zp));
            kit.Box(new Vector3(hw - rim, ph, -hd), new Vector3(hw, ph + rimH, zp));
            kit.Box(new Vector3(ex, ph, zp - rim), new Vector3(hw, ph + rimH, zp));
            kit.Box(new Vector3(-hw, ph, zp - rim), new Vector3(-ex, ph + rimH, zp));
            kit.Box(new Vector3(ex, ph, zf), new Vector3(ex + rim, ph + rimH, zp));
            kit.Box(new Vector3(-ex - rim, ph, zf), new Vector3(-ex, ph + rimH, zp));

            // ---------------- entrance recess under the tower front: glass wall, doors, tall columns
            // Glass wall with an open doorway in the middle (walk in to the reading hall); dark door frames.
            kit.Sub = GlassLight;
            kit.Box(new Vector3(-ex + 0.2f, TerraceHeight, zt), new Vector3(-DoorHalf, ph - 0.2f, zt + 0.15f));
            kit.Box(new Vector3(DoorHalf, TerraceHeight, zt), new Vector3(ex - 0.2f, ph - 0.2f, zt + 0.15f));
            kit.Box(new Vector3(-DoorHalf, TerraceHeight + DoorHeight, zt), new Vector3(DoorHalf, ph - 0.2f, zt + 0.15f));
            kit.Box(new Vector3(-ex, TerraceHeight, zt - WallT), new Vector3(-ex + 0.2f, crown, zt + 0.15f));
            kit.Box(new Vector3(ex - 0.2f, TerraceHeight, zt - WallT), new Vector3(ex, crown, zt + 0.15f));
            kit.Sub = Metal;
            kit.Box(new Vector3(-DoorHalf - 0.12f, TerraceHeight, zt - WallT), new Vector3(-DoorHalf, TerraceHeight + DoorHeight, zt + 0.25f));
            kit.Box(new Vector3(DoorHalf, TerraceHeight, zt - WallT), new Vector3(DoorHalf + 0.12f, TerraceHeight + DoorHeight, zt + 0.25f));
            kit.Sub = StoneLight;
            kit.Box(new Vector3(-2.8f, TerraceHeight + 3.2f, zt + 0.1f), new Vector3(2.8f, TerraceHeight + 3.6f, zt + 0.6f));
            kit.Sub = Stone;
            int nCol = 4;
            for (int i = 0; i < nCol; i++)
            {
                float x = Mathf.Lerp(-ex + 0.9f, ex - 0.9f, i / (float)(nCol - 1));
                kit.Box(new Vector3(x - 0.45f, TerraceHeight, zf - 1.4f), new Vector3(x + 0.45f, ph, zf - 0.5f));
            }

            // ---------------- tower
            float y0 = ph + 0.6f, yTop = y0 + TowerRows * TowerRowHeight, crownTop = yTop + 2.6f;
            float tr = TowerRecess;
            kit.Sub = GlassDark;
            kit.Box(new Vector3(-tx + tr, ph - 0.2f, zb + tr), new Vector3(tx - tr, yTop, zf - tr), bottom: true);
            var tower = LibraryFace.Around(-tx, tx, zb, zf);
            var front = new[] { -1.6f, 3f, -0.7f, 3f, -0.7f, 3f, -0.7f, 3f, -1.4f, -4.6f, 0.9f, -2.2f, 2.6f, -1.6f };
            var back = (float[])front.Clone(); System.Array.Reverse(back);
            var side = Bays(7, 2.6f, 0.7f, 1.6f);
            // Front (Reference/下载.jpeg): dark grey wall, ribbon windows in three groups, light stone frame.
            var ribbon = new[] { -2.2f, 2.4f, -0.25f, 2.4f, -0.25f, 2.4f, -1.8f, 2.2f, -0.25f, 2.2f, -1.8f, 2.4f, -0.25f, 2.4f, -0.25f, 2.4f, -2.2f };
            tower[0].Grid(kit, DarkWall, ribbon, y0, TowerRows, TowerRowHeight, 1.5f, tr);
            tower[2].Grid(kit, DarkWall, ribbon, y0, TowerRows, TowerRowHeight, 1.5f, tr);
            kit.Sub = StoneLight;
            float fl = tower[0].length * 0.5f;
            foreach (var face in new[] { tower[0], tower[2] })
            {
                face.Box(kit, -fl - 0.4f, -fl + 1.6f, ph - 0.2f, crownTop, -0.3f, 0.45f);
                face.Box(kit, fl - 1.6f, fl + 0.4f, ph - 0.2f, crownTop, -0.3f, 0.45f);
            }
            // Sides (Reference/图书馆和镜湖.png): solid light stone with one recessed slot of windows near the middle.
            float sl = tower[1].length;
            var slot = new[] { -(sl * 0.5f - 1.6f), 3.2f, -(sl * 0.5f - 1.6f) };
            tower[1].Grid(kit, StoneLight, slot, y0, TowerRows, TowerRowHeight, 1.2f, tr);
            tower[3].Grid(kit, StoneLight, slot, y0, TowerRows, TowerRowHeight, 1.2f, tr);
            // underside / ring band at the podium line, crown band, roof
            kit.Sub = StoneLight;
            kit.Box(new Vector3(-tx - 0.4f, ph - 0.2f, zb - 0.4f), new Vector3(tx + 0.4f, y0, zf + 0.4f), bottom: true);
            kit.Box(new Vector3(-tx - 0.3f, yTop, zb - 0.3f), new Vector3(tx + 0.3f, crownTop, zf + 0.45f), bottom: true); // thin top band
            kit.Sub = Metal; // rooftop railing
            for (float xx = -tx + 0.3f; xx <= tx - 0.3f; xx += 1.5f)
                kit.Box(new Vector3(xx - 0.03f, crownTop, zf - 0.2f), new Vector3(xx + 0.03f, crownTop + 1.1f, zf - 0.14f));
            kit.Box(new Vector3(-tx + 0.3f, crownTop + 1.05f, zf - 0.22f), new Vector3(tx - 0.3f, crownTop + 1.12f, zf - 0.12f));
            kit.Sub = Stone;
            float zLen = zf - zb;
            kit.Box(new Vector3(-tx * 0.45f, crownTop, zb + zLen * 0.3f), new Vector3(tx * 0.5f, crownTop + 3.2f, zb + zLen * 0.62f));
            kit.Box(new Vector3(-tx * 0.3f, crownTop + 3.2f, zb + zLen * 0.6f), new Vector3(tx * 0.35f, crownTop + 4.4f, zb + zLen * 0.62f));

            // ---------------- broad steps up to the terrace, with stone cheek walls
            int nSteps = Mathf.RoundToInt(TerraceHeight / StepRise);
            float tread = Mathf.Min(0.5f, (hd + 4.8f - zp) / nSteps);
            float run = nSteps * tread, sw = Mathf.Min(ex - 0.7f, 8f);
            kit.Sub = StoneLight;
            for (int k = 1; k <= nSteps; k++)
                kit.Box(new Vector3(-sw, 0f, zp - 0.01f), new Vector3(sw, k * StepRise, zp + (nSteps - k + 1) * tread));
            kit.Sub = Stone;
            System.Func<float, float> zero = _ => 0f;
            System.Func<float, float> cheek = s => TerraceHeight * (1f - (s - zp) / run) + 0.9f;
            kit.Swept(zero, cheek, zp - 0.01f, zp + run, 1, sw, sw + 0.5f, alongX: false);
            kit.Swept(zero, cheek, zp - 0.01f, zp + run, 1, -sw - 0.5f, -sw, alongX: false);

            // Central divider rail (分流护栏) and posts down the middle of the flight.
            kit.Sub = Metal;
            System.Func<float, float> stepTop = s => TerraceHeight * Mathf.Clamp01(1f - (s - zp) / run);
            kit.Swept(s => stepTop(s) + 0.88f, s => stepTop(s) + 0.96f, zp, zp + run, 8, -0.05f, 0.05f, alongX: false);
            for (float zz = zp + 0.3f; zz < zp + run; zz += 1.6f)
            {
                float y = stepTop(zz + tread);
                kit.Box(new Vector3(-0.04f, y - 0.05f, zz - 0.04f), new Vector3(0.04f, y + 0.92f, zz + 0.04f));
            }
            // Stone-edged planting beds either side of the foot of the steps.
            kit.Sub = StoneLight;
            float bedZ0 = zp + run * 0.35f, bedZ1 = zp + run + 3.5f;
            foreach (float sg in new[] { -1f, 1f })
            {
                float x0 = sg > 0 ? sw + 1.2f : -sw - 5.2f, x1 = x0 + 4f;
                kit.Box(new Vector3(x0, 0f, bedZ0), new Vector3(x1, 0.45f, bedZ0 + 0.3f));
                kit.Box(new Vector3(x0, 0f, bedZ1 - 0.3f), new Vector3(x1, 0.45f, bedZ1));
                kit.Box(new Vector3(x0, 0f, bedZ0), new Vector3(x0 + 0.3f, 0.45f, bedZ1));
                kit.Box(new Vector3(x1 - 0.3f, 0f, bedZ0), new Vector3(x1, 0.45f, bedZ1));
            }

            // ---------------- plaza paving in front (may extend 5 m past the footprint)
            // 1936 广场 (Reference/图书馆和镜湖.png): a broad paved square down towards the lake, with a flagpole.
            kit.Sub = Paving;
            kit.Box(new Vector3(-hw, 0f, zp), new Vector3(hw, 0.04f, hd + PlazaDepth));
            kit.Sub = StoneLight; // flagpole base
            var pole = new Vector3(-ex - 6f, 0f, hd + PlazaDepth * 0.55f);
            kit.Box(pole + new Vector3(-0.9f, 0f, -0.9f), pole + new Vector3(0.9f, 0.35f, 0.9f));
            kit.Sub = Metal;
            kit.Box(pole + new Vector3(-0.06f, 0.35f, -0.06f), pole + new Vector3(0.06f, 14f, 0.06f));

            var mesh = kit.ToMesh($"Library_{ctx.spec.id}");
            AddObject(ctx, "Library_Exterior", mesh, Materials(), collider: true);

            // ---------------- plaza trees (card trees, as elsewhere) and clipped shrub balls in the beds (海桐球)
            var tm = TreeKit.LoadMaterials();
            var rng = new System.Random(4242);
            var trees = new MeshBuilder();
            var shrubs = new MeshBuilder();
            var trunkPositions = new System.Collections.Generic.List<Vector3>();
            for (int side2 = -1; side2 <= 1; side2 += 2)
                for (float x = ex + 2.2f; x <= hw - 1.2f; x += 4.2f)
                    foreach (float z in new[] { zp + 2.5f, zp + 7f })
                    {
                        var p = new Vector3(side2 * x, 0f, z);
                        trunkPositions.Add(p);
                        var crownC = p + Vector3.up * 3.6f;
                        trees.Submesh = 1;
                        OsmCampusBuilder.AddTrunk(trees, rng, p, crownC, 0.14f, 3, 1.1f);
                        trees.Submesh = 0;
                        OsmCampusBuilder.AddCrown(trees, rng, crownC, new Vector3(1.6f, 1.4f, 1.6f), 40, 1.2f);
                    }
            foreach (float sg in new[] { -1f, 1f })
            {
                float x0 = sg > 0 ? sw + 1.2f : -sw - 5.2f;
                for (float zz = bedZ0 + 1f; zz < bedZ1 - 0.6f; zz += 1.4f)
                    for (float xx = x0 + 1f; xx < x0 + 3.6f; xx += 1.5f)
                        OsmCampusBuilder.AddCrown(shrubs, rng, new Vector3(xx, 0.95f, zz), new Vector3(0.6f, 0.5f, 0.6f), 16, 0.7f);
            }
            var treeGo = AddObject(ctx, "Plaza_Trees", trees.ToMesh($"LibraryTrees_{ctx.spec.id}"), new[] { tm.broad, tm.bark }, collider: false);
            AddObject(ctx, "Plaza_Shrubs", shrubs.ToMesh($"LibraryShrubs_{ctx.spec.id}"), new[] { tm.osmanthus }, collider: false);
            foreach (var p in trunkPositions)
            {
                var bc = treeGo.AddComponent<BoxCollider>();
                bc.center = p + Vector3.up * 1.25f;
                bc.size = new Vector3(0.35f, 2.5f, 0.35f);
            }

            // ---------------- gold 「图书馆」 lettering on the tower front, above the entrance
            var sign = new GameObject("Library_Sign");
            sign.transform.SetParent(ctx.root, false);
            sign.transform.localPosition = new Vector3(0f, y0 + TowerRowHeight * 0.55f, zf + 0.12f);
            sign.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            sign.AddComponent<TextMesh>();
            var ws = sign.AddComponent<CampusRx.UI.WorldSign>();
            var so = new UnityEditor.SerializedObject(ws);
            so.FindProperty("textKey").stringValue = "building.library.sign";
            so.FindProperty("shader").objectReferenceValue = Shader.Find("CampusRx/WorldText");
            so.FindProperty("letterHeight").floatValue = 1.5f;
            so.FindProperty("color").colorValue = new Color(0.86f, 0.68f, 0.32f);
            so.ApplyModifiedPropertiesWithoutUndo();

            // vertical 「图书馆」 high on the right-hand stone side, towards the front (as in the lake photo)
            var sideSign = new GameObject("Library_Sign_Side");
            sideSign.transform.SetParent(ctx.root, false);
            sideSign.transform.localPosition = new Vector3(tx + 0.06f, yTop - 3.2f, zf - (zf - zb) * 0.22f);
            sideSign.transform.localRotation = Quaternion.Euler(0f, -90f, 0f);
            sideSign.AddComponent<TextMesh>();
            var so2 = new UnityEditor.SerializedObject(sideSign.AddComponent<CampusRx.UI.WorldSign>());
            so2.FindProperty("textKey").stringValue = "building.library.sign";
            so2.FindProperty("shader").objectReferenceValue = Shader.Find("CampusRx/WorldText");
            so2.FindProperty("letterHeight").floatValue = 1.0f;
            so2.FindProperty("vertical").boolValue = true;
            so2.FindProperty("color").colorValue = new Color(0.42f, 0.40f, 0.38f);
            so2.ApplyModifiedPropertiesWithoutUndo();
        }

        internal static GameObject AddObject(ExteriorContext ctx, string name, Mesh mesh, Material[] mats, bool collider)
        {
            var go = new GameObject(name);
            go.transform.SetParent(ctx.root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = mats;
            if (collider) go.AddComponent<MeshCollider>().sharedMesh = mesh;
            go.isStatic = true;
            ctx.meshes.Add(mesh);
            return go;
        }

        /// <summary>EditorBridge: call CampusRx.Editor.Campus.LibraryBuilding.Preview → Temp/EditorBridge/preview/library_*.png</summary>
        public static void Preview()
        {
            var root = PreviewKit.Begin("library", interior: false);
            if (root == null) return;
            PreviewKit.Orbit(root, "library");
            // Roughly the angle of Reference/图书馆和镜湖.png: raised, front-left, plaza in the foreground.
            PreviewKit.Shoot(root.TransformPoint(new Vector3(-45f, 38f, 95f)), root.TransformPoint(new Vector3(0f, 12f, 5f)), "library_photo", 45f);
            PreviewKit.Shoot(root.TransformPoint(new Vector3(8f, 1.7f, 48f)), root.TransformPoint(new Vector3(0f, 9f, 10f)), "library_steps", 60f);
        }

        /// <summary>EditorBridge: call CampusRx.Editor.Campus.LibraryBuilding.PreviewMuseum → Temp/EditorBridge/preview/museum_*.png</summary>
        public static void PreviewMuseum()
        {
            var root = PreviewKit.Begin("museum", interior: false);
            if (root == null) return;
            PreviewKit.Orbit(root, "museum");
            PreviewKit.Shoot(root.TransformPoint(new Vector3(30f, 14f, 45f)), root.TransformPoint(new Vector3(0f, 7f, 0f)), "museum_photo", 50f);
        }

        /// <summary>Inside: the library's reading hall (LibraryInterior); the museum's exhibition hall (MuseumBuilding).
        /// Building-local: +Z = door wall, origin = ground-floor centre.</summary>
        public static void BuildInterior(InteriorContext ctx)
        {
            if (ctx.spec.kind == BuildingKind.Museum || ctx.spec.id == "museum")
                MuseumBuilding.BuildInterior(ctx);
            else
                LibraryInterior.Build(ctx);
        }
    }
}
