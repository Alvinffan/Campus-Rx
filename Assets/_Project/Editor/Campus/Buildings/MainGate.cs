using UnityEditor;
using UnityEngine;

namespace CampusRx.Editor.Campus
{
    /// <summary>
    /// Campus gates (Reference/校门口.png). Root: on the road, local +Z points into the campus, x across the road.
    /// The main gate is not an archway: a long, low granite name wall stands as a central island set back on a
    /// paved plaza, a hedge strip in front, stone bollards before it and a row of tall slender silver poles behind;
    /// traffic lanes with barrier arms pass either side (wide enough for the NavMesh route through the gate).
    /// The boundary wall is see-through (collider only) for OpeningHalfWidth either side of the gate, and no trees
    /// grow within TreeClearRadius.
    /// </summary>
    internal static class MainGate
    {
        public const float OpeningHalfWidth = 13f;
        public const float TreeClearRadius = 20f;

        // Main gate layout (local metres).
        const float LaneWidth = 4.5f;
        const float WallHeight = 1.9f;
        const float WallDepth = 1.4f;
        const float WallZ = 8.6f;          // centre of the name wall
        const float EndStepLength = 1.6f;  // lower granite step at each end of the wall
        const float PoleSpacing = 1.4f;
        const float PoleZ = 12.2f;
        const float PlazaFrontZ = -4f;     // just outside the boundary line (root is ~3 m inside it)
        const float SignLetterHeight = 0.62f;
        static readonly float[] PoleHeights = { 10.2f, 12.0f, 11.1f, 13.0f, 12.1f, 10.3f, 11.2f }; // as in the photo, left→right
        const string SchoolNameKey = "campus.school_name";

        /// <param name="roadWidth">Width of the road through the gate (game metres).</param>
        public static void Build(Transform root, float roadWidth, bool isMain, Material stone)
        {
            if (isMain) BuildMain(root, roadWidth, stone);
            else BuildSide(root, roadWidth, stone);
        }

        static void BuildMain(Transform root, float roadWidth, Material stone)
        {
            var cap = GreyboxKit.LoadOrCreateMaterial("M_Gate_Cap", new Color(0.84f, 0.83f, 0.80f));
            var trim = GreyboxKit.LoadOrCreateMaterial("M_Gate_Trim", new Color(0.56f, 0.55f, 0.52f));
            var paving = GreyboxKit.LoadOrCreateMaterial("M_Gate_Paving", new Color(0.80f, 0.76f, 0.72f));
            var asphalt = GreyboxKit.LoadOrCreateMaterial("M_Gate_Asphalt", new Color(0.34f, 0.35f, 0.37f));
            var paint = GreyboxKit.LoadOrCreateMaterial("M_Gate_LanePaint", new Color(0.93f, 0.80f, 0.30f));
            var hedge = GreyboxKit.LoadOrCreateMaterial("M_Gate_Hedge", new Color(0.24f, 0.43f, 0.20f));
            var pole = GreyboxKit.LoadOrCreateMaterial("M_Gate_Pole", new Color(0.90f, 0.91f, 0.93f));

            float wallLen = Mathf.Max(13f, roadWidth + 4f);
            float wallHalf = wallLen * 0.5f;
            float islandHalf = wallHalf + EndStepLength + 0.4f;
            float outer = islandHalf + LaneWidth;
            float wallFront = WallZ - WallDepth * 0.5f;
            float islandFront = wallFront - 3.2f;
            float islandBack = PoleZ + 1.6f;

            // --- Ground: granite plaza with asphalt lanes either side of the island ---
            float plazaHalf = outer + 2.5f, plazaBack = islandBack + 4f;
            float plazaLen = plazaBack - PlazaFrontZ;
            GreyboxKit.LocalBlock(root, "Plaza", new Vector3(0f, 0.035f, PlazaFrontZ + plazaLen * 0.5f), new Vector3(plazaHalf * 2f, 0.05f, plazaLen), paving, collider: false);
            float approachLen = islandFront - PlazaFrontZ;
            GreyboxKit.LocalBlock(root, "Approach", new Vector3(0f, 0.04f, PlazaFrontZ + approachLen * 0.5f), new Vector3(outer * 2f, 0.05f, approachLen), asphalt, collider: false);
            float laneLen = islandBack - islandFront;
            foreach (float sx in new[] { -1f, 1f })
            {
                string n = sx < 0f ? "L" : "R";
                GreyboxKit.LocalBlock(root, $"Lane_{n}", new Vector3(sx * (islandHalf + LaneWidth * 0.5f), 0.04f, islandFront + laneLen * 0.5f), new Vector3(LaneWidth, 0.05f, laneLen), asphalt, collider: false);
                // Dashed yellow edge lines along the lane.
                for (float z = islandFront + 0.5f; z < islandBack - 1f; z += 2.4f)
                    GreyboxKit.LocalBlock(root, $"LaneDash_{n}", new Vector3(sx * (outer - 0.3f), 0.067f, z + 0.6f), new Vector3(0.15f, 0.01f, 1.2f), paint, collider: false);
            }
            // Painted lines on the approach, as on the road in the photo: two thin white bands and a stop line per lane.
            var white = GreyboxKit.LoadOrCreateMaterial("M_Gate_LanePaintWhite", new Color(0.93f, 0.93f, 0.91f));
            for (int i = 0; i < 2; i++)
                GreyboxKit.LocalBlock(root, "ApproachStripe", new Vector3(0f, 0.067f, PlazaFrontZ + 1.2f + i * 0.7f), new Vector3(outer * 1.7f, 0.01f, 0.14f), white, collider: false);
            foreach (float sx in new[] { -1f, 1f })
                GreyboxKit.LocalBlock(root, "StopLine", new Vector3(sx * (islandHalf + LaneWidth * 0.5f), 0.067f, islandFront + 0.2f), new Vector3(LaneWidth - 0.4f, 0.01f, 0.3f), white, collider: false);

            // --- Island: kerbed granite base carrying the wall, hedge, bollards and poles ---
            float islandLen = islandBack - islandFront;
            GreyboxKit.LocalBlock(root, "Island", new Vector3(0f, 0.09f, islandFront + islandLen * 0.5f), new Vector3(islandHalf * 2f, 0.18f, islandLen), paving);
            GreyboxKit.LocalBlock(root, "Island_Kerb", new Vector3(0f, 0.1f, islandFront + islandLen * 0.5f), new Vector3(islandHalf * 2f + 0.3f, 0.12f, islandLen + 0.3f), trim, collider: false);

            // Name wall: plinth, body, cap band, lower end steps.
            GreyboxKit.LocalBlock(root, "Wall_Plinth", new Vector3(0f, 0.3f, WallZ), new Vector3(wallLen + 0.4f, 0.24f, WallDepth + 0.4f), trim);
            GreyboxKit.LocalBlock(root, "Wall_Body", new Vector3(0f, WallHeight * 0.5f + 0.18f, WallZ), new Vector3(wallLen, WallHeight, WallDepth), stone);
            GreyboxKit.LocalBlock(root, "Wall_Cap", new Vector3(0f, WallHeight + 0.24f, WallZ), new Vector3(wallLen + 0.12f, 0.12f, WallDepth + 0.12f), cap, collider: false);
            GreyboxKit.LocalBlock(root, "Wall_Back", new Vector3(0f, (WallHeight + 0.45f) * 0.5f + 0.18f, WallZ + WallDepth * 0.5f - 0.2f), new Vector3(wallLen - 2.4f, WallHeight + 0.45f, 0.4f), stone);
            foreach (float sx in new[] { -1f, 1f })
            {
                string n = sx < 0f ? "L" : "R";
                float stepH = WallHeight * 0.55f;
                GreyboxKit.LocalBlock(root, $"Wall_Step_{n}", new Vector3(sx * (wallHalf + EndStepLength * 0.5f), stepH * 0.5f + 0.18f, WallZ), new Vector3(EndStepLength, stepH, WallDepth - 0.2f), stone);
                GreyboxKit.LocalBlock(root, $"Wall_Step_{n}_Cap", new Vector3(sx * (wallHalf + EndStepLength * 0.5f), stepH + 0.22f, WallZ), new Vector3(EndStepLength + 0.08f, 0.08f, WallDepth - 0.12f), cap, collider: false);
            }
            AddName(root, "SchoolName_Out", new Vector3(0f, 0.18f + WallHeight * 0.66f, wallFront - 0.02f), 0f);
            AddName(root, "SchoolName_In", new Vector3(0f, 0.18f + WallHeight * 0.62f, WallZ + WallDepth * 0.5f + 0.02f), 180f);

            // Hedge strip in a low granite planter along the front of the wall.
            float hedgeZ = wallFront - 1.0f;
            GreyboxKit.LocalBlock(root, "Planter", new Vector3(0f, 0.32f, hedgeZ), new Vector3(wallLen - 0.6f, 0.28f, 1.0f), cap);
            GreyboxKit.LocalBlock(root, "Hedge", new Vector3(0f, 0.6f, hedgeZ), new Vector3(wallLen - 0.9f, 0.3f, 0.8f), hedge, collider: false);

            // Small square stone bollards across the front of the island.
            float bollardZ = islandFront + 0.7f;
            int bollards = 5;
            for (int i = 0; i < bollards; i++)
            {
                float x = Mathf.Lerp(-wallHalf + 1.2f, wallHalf - 1.2f, i / (float)(bollards - 1));
                GreyboxKit.LocalBlock(root, $"Bollard_{i}", new Vector3(x, 0.18f + 0.25f, bollardZ), new Vector3(0.5f, 0.5f, 0.5f), cap);
            }

            // Row of tall slender white/silver poles behind the wall.
            for (int i = 0; i < PoleHeights.Length; i++)
            {
                float x = (i - (PoleHeights.Length - 1) * 0.5f) * PoleSpacing;
                float h = PoleHeights[i];
                var p = new GameObject($"Pole_{i}").transform;
                p.SetParent(root, false);
                p.localPosition = new Vector3(x, 0.18f, PoleZ);
                GreyboxKit.LocalBlock(p, "Base", new Vector3(0f, 0.2f, 0f), new Vector3(0.55f, 0.4f, 0.55f), trim);
                GreyboxKit.LocalBlock(p, "Sleeve", new Vector3(0f, 0.8f, 0f), new Vector3(0.3f, 0.8f, 0.3f), pole, collider: false);
                GreyboxKit.LocalBlock(p, "Shaft", new Vector3(0f, h * 0.5f, 0f), new Vector3(0.18f, h, 0.18f), pole);
                GreyboxKit.LocalBlock(p, "Collar", new Vector3(0f, h - 0.35f, 0f), new Vector3(0.24f, 0.12f, 0.24f), pole, collider: false);
                GreyboxKit.LocalBlock(p, "Finial", new Vector3(0f, h + 0.12f, 0f), new Vector3(0.26f, 0.24f, 0.26f), pole, collider: false);
            }

            // Barrier arms across each lane (visual only: the lanes stay passable), posts on the island corners.
            foreach (float sx in new[] { -1f, 1f })
                BuildBarrier(root, sx < 0f ? "Barrier_L" : "Barrier_R", new Vector3(sx * (islandHalf - 0.3f), 0.18f, islandFront + 0.6f), sx, LaneWidth - 0.6f);

            BuildGatehouse(root, new Vector3(-(outer + 3.2f), 0f, 1.5f)); // the delivery rack stands on the other side
        }

        /// <summary>Side gate: two low stone posts either side of the road and a barrier arm.</summary>
        static void BuildSide(Transform root, float roadWidth, Material stone)
        {
            var cap = GreyboxKit.LoadOrCreateMaterial("M_Gate_Cap", new Color(0.84f, 0.83f, 0.80f));
            float half = roadWidth * 0.5f + 0.8f;
            foreach (float sx in new[] { -1f, 1f })
            {
                string n = sx < 0f ? "L" : "R";
                GreyboxKit.LocalBlock(root, $"Post_{n}", new Vector3(sx * half, 0.7f, 0f), new Vector3(1.0f, 1.4f, 1.0f), stone);
                GreyboxKit.LocalBlock(root, $"Post_{n}_Cap", new Vector3(sx * half, 1.46f, 0f), new Vector3(1.15f, 0.12f, 1.15f), cap, collider: false);
            }
            BuildBarrier(root, "Barrier", new Vector3(half - 0.8f, 0f, 0.9f), -1f, roadWidth * 0.6f);
        }

        /// <summary>Boom barrier: post at <paramref name="local"/>, red/white arm reaching <paramref name="armLength"/> towards side <paramref name="sx"/>.</summary>
        static void BuildBarrier(Transform parent, string name, Vector3 local, float sx, float armLength)
        {
            var body = GreyboxKit.LoadOrCreateMaterial("M_Gate_BarrierBody", new Color(0.86f, 0.86f, 0.84f));
            var red = GreyboxKit.LoadOrCreateMaterial("M_Gate_BarrierRed", new Color(0.80f, 0.18f, 0.14f));
            var white = GreyboxKit.LoadOrCreateMaterial("M_Gate_BarrierWhite", new Color(0.95f, 0.95f, 0.94f));
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);
            root.localPosition = local;
            GreyboxKit.LocalBlock(root, "Post", new Vector3(0f, 0.5f, 0f), new Vector3(0.35f, 1.0f, 0.3f), body);
            const float seg = 0.6f;
            int count = Mathf.Max(1, Mathf.RoundToInt(armLength / seg));
            for (int i = 0; i < count; i++)
                GreyboxKit.LocalBlock(root, $"Arm_{i}", new Vector3(sx * (0.2f + seg * (i + 0.5f)), 0.9f, 0f), new Vector3(seg, 0.08f, 0.08f), i % 2 == 0 ? red : white, collider: false);
        }

        static void AddName(Transform root, string name, Vector3 local, float yaw)
        {
            var sign = new GameObject(name);
            sign.transform.SetParent(root, false);
            sign.transform.localPosition = local;
            sign.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            sign.AddComponent<TextMesh>();
            var ws = sign.AddComponent<CampusRx.UI.WorldSign>();
            var so = new SerializedObject(ws);
            so.FindProperty("textKey").stringValue = SchoolNameKey;
            so.FindProperty("shader").objectReferenceValue = Shader.Find("CampusRx/WorldText");
            so.FindProperty("letterHeight").floatValue = SignLetterHeight;
            so.FindProperty("color").colorValue = new Color(0.20f, 0.20f, 0.21f); // dark carved lettering, as in the photo
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>门卫室 beside the main gate (also where delivery riders wait in the sheet).</summary>
        public static void BuildGatehouse(Transform gate, Vector3 local)
        {
            var wall = GreyboxKit.LoadOrCreateMaterial("M_Gatehouse_Wall", new Color(0.91f, 0.90f, 0.87f));
            var glass = GreyboxKit.LoadOrCreateMaterial("M_Gatehouse_Window", new Color(0.62f, 0.71f, 0.76f));
            var roof = GreyboxKit.LoadOrCreateMaterial("M_Gate_Trim", new Color(0.56f, 0.55f, 0.52f));
            var root = new GameObject("Gatehouse").transform;
            root.SetParent(gate, false);
            root.localPosition = local;
            GreyboxKit.LocalBlock(root, "Walls", new Vector3(0f, 1.5f, 0f), new Vector3(4.2f, 3f, 3.4f), wall);
            GreyboxKit.LocalBlock(root, "Roof", new Vector3(0f, 3.1f, 0f), new Vector3(4.8f, 0.2f, 4.0f), roof, collider: false);
            GreyboxKit.LocalBlock(root, "Window_Road", new Vector3(2.11f, 1.7f, 0f), new Vector3(0.04f, 1.0f, 2.2f), glass, collider: false);
            GreyboxKit.LocalBlock(root, "Window_Out", new Vector3(0f, 1.7f, -1.71f), new Vector3(2.6f, 1.0f, 0.04f), glass, collider: false);
        }

        /// <summary>EditorBridge: call CampusRx.Editor.Campus.MainGate.Preview → Temp/EditorBridge/preview/gate_*.png.</summary>
        public static void Preview()
        {
            var parent = CampusRx.Editor.Automation.PreviewKit.BeginEmpty();
            var road = GreyboxKit.LoadOrCreateMaterial("M_Gate_Asphalt", new Color(0.34f, 0.35f, 0.37f));
            GreyboxKit.LocalBlock(parent, "Road", new Vector3(0f, 0.025f, 0f), new Vector3(8f, 0.05f, 120f), road, collider: false);
            var stone = GreyboxKit.LoadOrCreateMaterial("M_Grey_Gate", new Color(0.79f, 0.78f, 0.75f));
            var root = new GameObject("MainGate").transform;
            root.SetParent(parent, false);
            Build(root, 8f, true, stone);
            var side = new GameObject("SideGate").transform;
            side.SetParent(parent, false);
            side.localPosition = new Vector3(40f, 0f, 0f);
            GreyboxKit.LocalBlock(side, "Road", new Vector3(0f, 0.025f, 0f), new Vector3(6f, 0.05f, 30f), road, collider: false);
            Build(side, 6f, false, stone);
            CampusRx.Editor.Automation.PreviewKit.InitSigns();
            CampusRx.Editor.Automation.PreviewKit.Shoot(new Vector3(-3f, 1.6f, -26f), new Vector3(0f, 5f, 8f), "gate_approach");
            CampusRx.Editor.Automation.PreviewKit.Shoot(new Vector3(0f, 1.7f, -2f), new Vector3(0f, 1.3f, 8f), "gate_name");
            CampusRx.Editor.Automation.PreviewKit.Shoot(new Vector3(22f, 26f, -18f), new Vector3(0f, 0f, 6f), "gate_aerial");
            CampusRx.Editor.Automation.PreviewKit.Shoot(new Vector3(0f, 2.2f, 26f), new Vector3(0f, 3f, 6f), "gate_inside");
            CampusRx.Editor.Automation.PreviewKit.Shoot(new Vector3(40f, 2f, -12f), new Vector3(40f, 0.8f, 0f), "gate_side");
        }
    }
}
