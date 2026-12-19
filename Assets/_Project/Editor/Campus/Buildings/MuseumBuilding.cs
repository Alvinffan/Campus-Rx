using UnityEngine;

namespace CampusRx.Editor.Campus
{
    /// <summary>
    /// Pharmacy museum (药学博物馆) beside the library, Reference/图书馆和镜湖.png: a lower light stone building whose
    /// thick roof slab sweeps down in a curve from a tall left end to the right, a big dark glass wall under it on
    /// the front (+Z), a solid stone panel at the tall end (where the vertical name sign hangs; abstract plaques here).
    /// </summary>
    internal static class MuseumBuilding
    {
        const int Stone = 0, StoneLight = 1, GlassDark = 2, GlassLight = 3, Paving = 4, DarkWall = 5;
        const float HighEnd = 15.5f, LowEnd = 8.5f, RoofThickness = 0.8f;

        const float WallT = 0.3f, DoorHalf = 1.6f, DoorHeight = 3.4f;
        static float FrontZ(float hd) => hd - 1.2f;

        public static void Build(ExteriorContext ctx)
        {
            float W = ctx.spec.size.x, D = ctx.spec.size.y, hw = W * 0.5f, hd = D * 0.5f;
            float Roof(float x) => LowEnd + (HighEnd - LowEnd) * Mathf.Pow(1f - Mathf.InverseLerp(-hw, hw, x), 1.5f);
            float Under(float x) => Roof(x) - RoofThickness + 0.02f;
            float Zero(float x) => 0f;
            const int n = 16;
            var kit = new LibraryMeshKit(7);

            // body: hollow exhibition hall. Dark glass front (set back under the roof edge) with an open doorway in
            // the middle, stone back wall; the dark name panel and the end fin close the sides.
            float panel = Mathf.Min(3.4f, W * 0.18f);
            kit.Sub = GlassDark;
            kit.Swept(Zero, Under, -hw + panel, -DoorHalf, n / 2, FrontZ(hd) - WallT, FrontZ(hd), alongX: true, capSub: GlassDark, bottom: true);
            kit.Swept(Zero, Under, DoorHalf, hw - 0.5f, n / 2, FrontZ(hd) - WallT, FrontZ(hd), alongX: true, capSub: GlassDark, bottom: true);
            kit.Swept(_ => DoorHeight, Under, -DoorHalf, DoorHalf, 2, FrontZ(hd) - WallT, FrontZ(hd), alongX: true, capSub: GlassDark, bottom: true);
            kit.Sub = Stone;
            kit.Swept(Zero, Under, -hw + panel, hw - 0.5f, n, -hd + 0.3f, -hd + 0.3f + WallT, alongX: true, bottom: true);
            kit.Sub = Paving;
            kit.Box(new Vector3(-hw + panel, 0f, -hd + 0.3f), new Vector3(hw - 0.5f, 0.03f, FrontZ(hd)));
            // sweeping roof slab
            kit.Sub = StoneLight;
            kit.Swept(x => Roof(x) - RoofThickness, Roof, -hw, hw, n, -hd, hd, alongX: true, bottom: true);
            // solid stone panel at the tall end, thin fin at the low end
            kit.Sub = DarkWall; // dark grey name panel (Reference/图书馆和镜湖.png, right edge)
            kit.Swept(Zero, Under, -hw, -hw + panel, 2, -hd, hd, alongX: true);
            kit.Sub = StoneLight;
            kit.Swept(Zero, Under, hw - 0.5f, hw, 1, -hd, hd, alongX: true);
            // floor slab bands across the glass, and a plinth
            kit.Box(new Vector3(-hw + panel, 4.1f, hd - 1.25f), new Vector3(hw - 0.5f, 4.7f, hd - 0.9f));
            float x2 = hw - 0.5f;
            float upperEnd = Mathf.Lerp(-hw, hw, 1f - Mathf.Pow(Mathf.Clamp01((9.2f - LowEnd) / (HighEnd - LowEnd)), 1f / 1.5f));
            if (upperEnd > -hw + panel + 1f) x2 = Mathf.Min(x2, upperEnd);
            kit.Box(new Vector3(-hw + panel, 8.3f, hd - 1.25f), new Vector3(x2, 8.9f, hd - 0.9f));
            kit.Sub = Stone; // plinth, open at the doorway
            kit.Box(new Vector3(-hw + 0.3f, 0f, hd - 1.3f), new Vector3(-DoorHalf, 0.5f, hd - 0.8f));
            kit.Box(new Vector3(DoorHalf, 0f, hd - 1.3f), new Vector3(hw - 0.3f, 0.5f, hd - 0.8f));
            // door frame
            kit.Sub = DarkWall;
            kit.Box(new Vector3(-DoorHalf - 0.12f, 0f, FrontZ(hd) - WallT), new Vector3(-DoorHalf, DoorHeight, hd - 0.8f));
            kit.Box(new Vector3(DoorHalf, 0f, FrontZ(hd) - WallT), new Vector3(DoorHalf + 0.12f, DoorHeight, hd - 0.8f));
            kit.Box(new Vector3(-DoorHalf - 0.12f, DoorHeight, FrontZ(hd) - WallT), new Vector3(DoorHalf + 0.12f, DoorHeight + 0.15f, hd - 0.8f), bottom: true);
            float px = -hw + panel * 0.5f, top = Roof(px) - RoofThickness - 1.2f;
            // paving in front
            kit.Sub = Paving;
            kit.Box(new Vector3(-hw, 0f, hd - 0.8f), new Vector3(hw, 0.04f, hd + 3.5f));

            LibraryBuilding.AddObject(ctx, "Museum_Exterior", kit.ToMesh($"Museum_{ctx.spec.id}"), LibraryBuilding.Materials(), collider: true);

            // vertical white name on the dark panel
            var sign = new GameObject("Museum_Sign");
            sign.transform.SetParent(ctx.root, false);
            sign.transform.localPosition = new Vector3(px, top - 2.6f, hd + 0.06f);
            sign.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            sign.AddComponent<TextMesh>();
            var so = new UnityEditor.SerializedObject(sign.AddComponent<CampusRx.UI.WorldSign>());
            so.FindProperty("textKey").stringValue = "building.museum.sign";
            so.FindProperty("shader").objectReferenceValue = Shader.Find("CampusRx/WorldText");
            so.FindProperty("letterHeight").floatValue = 1.1f;
            so.FindProperty("vertical").boolValue = true;
            so.FindProperty("color").colorValue = new Color(0.93f, 0.93f, 0.90f);
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    
        /// <summary>Exhibition hall: a 百子柜 (herbal medicine cabinet) on the back wall, display tables with a mortar,
        /// jars and a balance, specimen wall panels. Each exhibit is a <see cref="CampusRx.Interactions.MuseumExhibit"/>.</summary>
        public static void BuildInterior(InteriorContext ctx)
        {
            float hw = ctx.w * 0.5f, hd = ctx.d * 0.5f;
            float panel = Mathf.Min(3.4f, ctx.w * 0.18f);
            float x0 = -hw + panel + 0.2f, x1 = hw - 0.8f, z0 = -hd + 0.3f + WallT, z1 = FrontZ(hd) - WallT;
            const int Wood = LibraryInterior.Wood, White = LibraryInterior.White, Metal = LibraryInterior.Metal,
                Lamp = LibraryInterior.Lamp, Chair = LibraryInterior.Chair, Books = LibraryInterior.Books;
            var kit = new LibraryMeshKit(8);
            float f = 0.03f;

            // 百子柜 against the back wall: drawers 0.4 m square with brass knobs, a counter in front.
            float cw = Mathf.Min(7f, (x1 - x0) - 2f), cx0 = (x0 + x1) * 0.5f - cw * 0.5f, cx1 = cx0 + cw;
            kit.Sub = Wood;
            kit.Box(new Vector3(cx0, f, z0), new Vector3(cx1, f + 2.4f, z0 + 0.5f));
            for (float x = cx0 + 0.05f; x + 0.4f <= cx1 - 0.04f; x += 0.42f)
                for (float y = f + 0.15f; y + 0.4f <= f + 2.35f; y += 0.42f)
                {
                    kit.Box(new Vector3(x, y, z0 + 0.5f), new Vector3(x + 0.38f, y + 0.38f, z0 + 0.53f));
                    kit.Sub = Metal;
                    kit.Box(new Vector3(x + 0.17f, y + 0.17f, z0 + 0.53f), new Vector3(x + 0.21f, y + 0.21f, z0 + 0.57f));
                    kit.Sub = Wood;
                }
            kit.Box(new Vector3(cx0 + 0.5f, f, z0 + 1.4f), new Vector3(cx1 - 0.5f, f + 0.85f, z0 + 2.0f));

            // Display tables (white plinths) down the middle with objects on top.
            var tables = new System.Collections.Generic.List<Vector3>();
            float zMid = (z0 + 3f + z1 - 3f) * 0.5f;
            for (float x = x0 + 2f; x < x1 - 1.5f; x += 4f)
                tables.Add(new Vector3(x, f, zMid));
            foreach (var t in tables)
            {
                kit.Sub = White;
                kit.Box(t + new Vector3(-0.7f, 0f, -0.5f), t + new Vector3(0.7f, 0.85f, 0.5f));
                kit.Sub = Metal; // mortar / balance / jars, abstract
                kit.Box(t + new Vector3(-0.45f, 0.85f, -0.15f), t + new Vector3(-0.15f, 1.05f, 0.15f));
                kit.Sub = Chair;
                kit.Box(t + new Vector3(0.05f, 0.85f, -0.2f), t + new Vector3(0.25f, 1.15f, 0f));
                kit.Box(t + new Vector3(0.3f, 0.85f, 0.05f), t + new Vector3(0.5f, 1.1f, 0.25f));
                kit.Sub = Wood;
                kit.Box(t + new Vector3(-0.1f, 0.85f, 0.15f), t + new Vector3(0.1f, 0.95f, 0.35f));
            }
            // Specimen panels and old books on the side walls.
            kit.Sub = White;
            kit.Box(new Vector3(x0 - 0.05f, f + 0.9f, z0 + 2f), new Vector3(x0 + 0.05f, f + 2.6f, z1 - 2f));
            kit.Sub = Books;
            kit.Box(new Vector3(x1 - 0.45f, f, z0 + 2f), new Vector3(x1, f + 1.6f, z0 + 5f));
            // Ceiling-hung lamps.
            kit.Sub = Lamp;
            foreach (var t in tables)
                kit.Box(t + new Vector3(-0.5f, 5.2f, -0.2f), t + new Vector3(0.5f, 5.25f, 0.2f), bottom: true);

            var mesh = kit.ToMesh($"MuseumHall_{ctx.spec.id}");
            ctx.meshes?.Add(mesh);
            var go = new GameObject("Exhibition_Hall");
            go.transform.SetParent(ctx.props, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = LibraryInterior.Materials();
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
            go.isStatic = true;

            foreach (float lx in new[] { x0 + (x1 - x0) * 0.25f, x0 + (x1 - x0) * 0.75f })
            {
                var lg = new GameObject("Light_Museum");
                lg.transform.SetParent(ctx.props, false);
                lg.transform.localPosition = new Vector3(lx, 5f, (z0 + z1) * 0.5f);
                var l = lg.AddComponent<Light>();
                l.type = LightType.Point; l.intensity = 2.4f; l.range = 12f;
                l.color = new Color(1f, 0.95f, 0.86f); l.shadows = LightShadows.None;
            }

            var dark = new Color(0.25f, 0.22f, 0.20f);
            CanteenExterior.Sign(ctx.props, "Sign_Title", "museum.hall.title", new Vector3((cx0 + cx1) * 0.5f, f + 3.1f, z0 + 0.1f), 180f, 0.42f, dark, sans: false);
            CanteenExterior.Sign(ctx.props, "Sign_Specimens", "museum.hall.specimens", new Vector3(x0 + 0.08f, f + 2.85f, (z0 + z1) * 0.5f), 270f, 0.26f, dark, sans: true);

            // Exhibits: the cabinet, each table, the specimen wall.
            Exhibit(ctx.props, "Exhibit_Cabinet", new Vector3((cx0 + cx1) * 0.5f, f, z0 + 2.6f), 180f,
                new[] { "museum.fact.cabinet.0", "museum.fact.cabinet.1", "museum.fact.cabinet.2" });
            var topics = new[]
            {
                new[] { "museum.fact.mortar.0", "museum.fact.mortar.1" },
                new[] { "museum.fact.balance.0", "museum.fact.balance.1" },
                new[] { "museum.fact.jars.0", "museum.fact.jars.1" },
                new[] { "museum.fact.tablets.0", "museum.fact.tablets.1" },
            };
            for (int i = 0; i < tables.Count; i++)
                Exhibit(ctx.props, "Exhibit_" + i, tables[i] + new Vector3(0f, 0f, 1.1f), 180f, topics[i % topics.Length]);
            Exhibit(ctx.props, "Exhibit_Specimens", new Vector3(x0 + 1.2f, f, (z0 + z1) * 0.5f), 90f,
                new[] { "museum.fact.specimens.0", "museum.fact.specimens.1", "museum.fact.specimens.2" });
        }

        static void Exhibit(Transform parent, string name, Vector3 standAt, float yaw, string[] keys)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = standAt;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            go.AddComponent<CampusRx.Interactions.MuseumExhibit>().Configure(keys, 2f);
        }
    }
}
