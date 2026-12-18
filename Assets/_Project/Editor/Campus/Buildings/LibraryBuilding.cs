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
        const int Stone = 0, StoneLight = 1, GlassDark = 2, GlassLight = 3, Paving = 4;

        const float PodiumHeight = 9f;      // two storeys of 4.5 m
        const float TerraceHeight = 4.5f;   // top of the entrance steps
        const float StepRise = 0.25f;
        const float TowerRowHeight = 4f;
        const int TowerRows = 5;
        const float TowerRecess = 0.7f;
        const float PodiumRecess = 0.6f;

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

        static void BuildLibrary(ExteriorContext ctx)
        {
            float W = ctx.spec.size.x, D = ctx.spec.size.y, hw = W * 0.5f, hd = D * 0.5f;
            float ex = Mathf.Clamp(W * 0.24f, 6f, hw - 4f);           // half width of the entrance recess
            float tx = hw - 3f;                                        // tower half width
            float zp = hd - 5f;                                        // podium / wing front
            float zf = zp - 2.5f;                                      // tower front
            float zb = Mathf.Max(-hd + 2f, zf - 2f * tx * 1.05f);      // tower back
            float zt = zf - 6.5f;                                      // entrance glass wall (back of the terrace)
            float ph = PodiumHeight;

            var kit = new LibraryMeshKit(5);

            // ---------------- podium: back block across the full width + two front wings, terrace notch between
            float r = PodiumRecess, crown = ph - 1.6f;
            kit.Sub = GlassDark;
            kit.Box(new Vector3(-hw + r, 0f, -hd + r), new Vector3(hw - r, crown, zt));
            kit.Box(new Vector3(ex, 0f, zt - 0.1f), new Vector3(hw - r, crown, zp - r));
            kit.Box(new Vector3(-hw + r, 0f, zt - 0.1f), new Vector3(-ex, crown, zp - r));
            float rowH = (crown) / 2f;
            var outer = LibraryFace.Around(-hw, hw, -hd, zp);
            int sideBays = Mathf.Max(3, Mathf.RoundToInt((zp + hd) / 3.4f));
            outer[1].Grid(kit, Stone, Bays(sideBays, 1.6f, 1.6f, 1.4f), 0f, 2, rowH, 0.5f, r);
            outer[3].Grid(kit, Stone, Bays(sideBays, 1.6f, 1.6f, 1.4f), 0f, 2, rowH, 0.5f, r);
            outer[2].Grid(kit, Stone, Bays(Mathf.Max(3, Mathf.RoundToInt(W / 3.4f)), 1.6f, 1.6f, 1.4f), 0f, 2, rowH, 0.5f, r);
            float wingW = hw - ex;
            var wingFront = Bays(Mathf.Max(2, Mathf.RoundToInt(wingW / 3.2f)), 1.6f, 1.5f, 1.2f);
            new LibraryFace(new Vector3((ex + hw) * 0.5f, 0f, zp), Vector3.forward, wingW).Grid(kit, Stone, wingFront, 0f, 2, rowH, 0.5f, r);
            new LibraryFace(new Vector3(-(ex + hw) * 0.5f, 0f, zp), Vector3.forward, wingW).Grid(kit, Stone, wingFront, 0f, 2, rowH, 0.5f, r);
            kit.Sub = Stone;
            // inner wing walls facing the terrace, and the plinth under the tower / behind the entrance
            kit.Box(new Vector3(ex, 0f, zt), new Vector3(ex + r, ph, zp));
            kit.Box(new Vector3(-ex - r, 0f, zt), new Vector3(-ex, ph, zp));
            kit.Box(new Vector3(-ex, 0f, -hd + r + 0.05f), new Vector3(ex, ph, zt));
            // terrace (top of the steps)
            kit.Box(new Vector3(-ex, 0f, zt), new Vector3(ex, TerraceHeight, zp));
            // crown band + parapet
            kit.Sub = StoneLight;
            kit.Box(new Vector3(-hw, crown, -hd), new Vector3(hw, ph, zt));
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
            kit.Sub = GlassLight;
            kit.Box(new Vector3(-ex + 0.2f, TerraceHeight, zt), new Vector3(ex - 0.2f, ph - 0.2f, zt + 0.15f));
            kit.Sub = GlassDark;
            kit.Box(new Vector3(-2.4f, TerraceHeight, zt + 0.15f), new Vector3(2.4f, TerraceHeight + 3.2f, zt + 0.25f));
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
            tower[0].Grid(kit, Stone, front, y0, TowerRows, TowerRowHeight, 1.1f, tr);
            tower[1].Grid(kit, Stone, side, y0, TowerRows, TowerRowHeight, 1.1f, tr);
            tower[2].Grid(kit, Stone, back, y0, TowerRows, TowerRowHeight, 1.1f, tr);
            tower[3].Grid(kit, Stone, side, y0, TowerRows, TowerRowHeight, 1.1f, tr);
            // underside / ring band at the podium line, crown band, roof
            kit.Sub = StoneLight;
            kit.Box(new Vector3(-tx - 0.4f, ph - 0.2f, zb - 0.4f), new Vector3(tx + 0.4f, y0, zf + 0.4f), bottom: true);
            kit.Box(new Vector3(-tx, yTop, zb), new Vector3(tx, crownTop, zf));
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

            // ---------------- plaza paving in front (may extend 5 m past the footprint)
            kit.Sub = Paving;
            kit.Box(new Vector3(-hw, 0f, zp), new Vector3(hw, 0.04f, hd + 5f));

            var mesh = kit.ToMesh($"Library_{ctx.spec.id}");
            AddObject(ctx, "Library_Exterior", mesh, Materials(), collider: true);

            // ---------------- rows of small trees on the plaza in front of the wings
            var trees = new MeshBuilder();
            var trunkPositions = new System.Collections.Generic.List<Vector3>();
            for (int side2 = -1; side2 <= 1; side2 += 2)
                for (float x = ex + 2.2f; x <= hw - 1.2f; x += 4.2f)
                    foreach (float z in new[] { zp + 2.5f, zp + 7f })
                    {
                        var p = new Vector3(side2 * x, 0f, z);
                        trunkPositions.Add(p);
                        trees.Submesh = 1;
                        trees.AddBox(p + Vector3.up * 1.25f, new Vector3(0.25f, 2.5f, 0.25f));
                        trees.Submesh = 0;
                        trees.AddBlob(p + Vector3.up * 3.4f, new Vector3(1.4f, 1.5f, 1.4f), (x * 37f + z * 11f) % 360f);
                    }
            var treeGo = AddObject(ctx, "Plaza_Trees", trees.ToMesh($"LibraryTrees_{ctx.spec.id}"),
                new[] { GreyboxKit.LoadOrCreateMaterial("M_Grey_Canopy", new Color(0.33f, 0.47f, 0.29f)), GreyboxKit.LoadOrCreateMaterial("M_Grey_Trunk", new Color(0.37f, 0.29f, 0.23f)) },
                collider: false);
            foreach (var p in trunkPositions)
            {
                var bc = treeGo.AddComponent<BoxCollider>();
                bc.center = p + Vector3.up * 1.25f;
                bc.size = new Vector3(0.35f, 2.5f, 0.35f);
            }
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

        /// <summary>Inside (none yet). Building-local: +Z = door wall, origin = ground-floor centre.</summary>
        public static void BuildInterior(InteriorContext ctx) { }
    }
}
