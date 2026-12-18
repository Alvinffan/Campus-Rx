using UnityEngine;

namespace CampusRx.Editor.Campus
{
    /// <summary>
    /// Campus gates (Reference/校门口.png). Root: on the road, local +Z points into the campus, x across the road.
    /// The boundary wall is see-through (collider only) for OpeningHalfWidth either side of the gate, and no trees
    /// grow within TreeClearRadius.
    /// </summary>
    internal static class MainGate
    {
        public const float OpeningHalfWidth = 9f;
        public const float TreeClearRadius = 14f;

        /// <param name="roadWidth">Width of the road through the gate (game metres).</param>
        public static void Build(Transform root, float roadWidth, bool isMain, Material stone)
        {
            float half = roadWidth * 0.5f + 1.5f;
            float h = isMain ? 6f : 4f;
            var cap = GreyboxKit.LoadOrCreateMaterial("M_Gate_Cap", new Color(0.84f, 0.83f, 0.80f));
            var trim = GreyboxKit.LoadOrCreateMaterial("M_Gate_Trim", new Color(0.56f, 0.55f, 0.52f));
            foreach (float sx in new[] { -1f, 1f })
            {
                string n = sx < 0f ? "L" : "R";
                GreyboxKit.LocalBlock(root, $"Pillar_{n}", new Vector3(sx * half, h * 0.5f, 0f), new Vector3(2f, h, 2f), stone);
                GreyboxKit.LocalBlock(root, $"Pillar_{n}_Plinth", new Vector3(sx * half, 0.3f, 0f), new Vector3(2.4f, 0.6f, 2.4f), trim, collider: false);
            }
            if (isMain)
            {
                float beamW = half * 2f + 3f;
                GreyboxKit.LocalBlock(root, "Beam", new Vector3(0f, h + 0.8f, 0f), new Vector3(beamW, 1.6f, 1.5f), stone);
                GreyboxKit.LocalBlock(root, "Beam_Cap", new Vector3(0f, h + 1.68f, 0f), new Vector3(beamW + 0.3f, 0.18f, 1.7f), cap, collider: false);
                GreyboxKit.LocalBlock(root, "Beam_Under", new Vector3(0f, h + 0.06f, 0f), new Vector3(beamW, 0.14f, 1.55f), trim, collider: false);
                // School name (fictional, localized) on both faces of the lintel.
                foreach (float sz in new[] { -1f, 1f })
                {
                    var sign = new GameObject(sz < 0f ? "SchoolName_Out" : "SchoolName_In");
                    sign.transform.SetParent(root, false);
                    sign.transform.localPosition = new Vector3(0f, h + 0.85f, sz * 0.77f);
                    sign.transform.localRotation = Quaternion.Euler(0f, sz < 0f ? 0f : 180f, 0f);
                    sign.AddComponent<TextMesh>();
                    var ws = sign.AddComponent<CampusRx.UI.WorldSign>();
                    GreyboxKit.SetRef(ws, "shader", Shader.Find("CampusRx/WorldText"));
                }
                BuildGatehouse(root, new Vector3(-(half + 5f), 0f, 3f)); // the delivery rack stands on the other side
            }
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

    }
}
