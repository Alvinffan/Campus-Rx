using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace CampusRx.Editor.Campus
{
    /// <summary>
    /// Lab building (实验楼, Reference/实验楼*.jpeg, 实验室.jpeg): a rounded-corner white block with deep horizontal
    /// floor bands over dark ribbon glazing, a glass ground floor, a white entrance canopy and a blue glazed atrium
    /// skylight on the roof. Inside (LabInterior): a lobby with the beige spiral stair and the teaching lab.
    /// </summary>
    internal static class LabBuilding
    {
        const string ExteriorSignKey = "buildings_lab.sign";

        public const float DoorWidth = 3f, DoorHeight = 2.8f;
        /// <summary>How far the white floor bands stand proud of the glazing.</summary>
        public const float BandDepth = 0.3f;
        /// <summary>Thickness of the glazed ground-floor wall.</summary>
        public const float WallThickness = 0.3f;
        const int CornerSegs = 6;

        /// <summary>Corner radius of the plan (the real building has big rounded ends).</summary>
        public static float CornerRadius(Vector2 size) => Mathf.Min(6f, Mathf.Min(size.x, size.y) * 0.25f);

        /// <summary>Outside of the building. Replaces the default greybox shell.</summary>
        public static bool BuildExterior(ExteriorContext ctx)
        {
            var root = ctx.root;
            var mats = LabMaterials.Load();
            float hx = ctx.spec.size.x * 0.5f, hz = ctx.spec.size.y * 0.5f, h = ctx.storeyHeight;
            int floors = Mathf.Max(1, ctx.spec.floors);
            float top = floors * h;
            float r = CornerRadius(ctx.spec.size);

            // Default greybox pieces: keep the upper mass only as an invisible collider, replace the rest.
            foreach (var n in new[] { "Wall_Back", "Wall_Left", "Wall_Right", "Wall_Front_L", "Wall_Front_R", "Door_Lintel", "Floor_Interior", "Interior_Light", "Roof" })
            {
                var t = root.Find(n);
                if (t != null) Object.DestroyImmediate(t.gameObject);
            }
            var upper = root.Find("Upper_Floors");
            if (upper != null && upper.TryGetComponent<MeshRenderer>(out var upperRenderer))
                upperRenderer.enabled = false;

            var kit = new LabMeshKit();
            float g = BandDepth, t2 = BandDepth + WallThickness;
            var footprint = LabMeshKit.RoundRect(hx, hz, r, CornerSegs);
            var core = LabMeshKit.RoundRect(hx - g, hz - g, r - g, CornerSegs);

            // Ground floor: a glazed wall ring with the doorway in the middle of the front.
            var groundOuter = LabMeshKit.RoundRectOpenFront(hx - g, hz - g, r - g, CornerSegs, DoorWidth);
            var groundInner = LabMeshKit.RoundRectOpenFront(hx - t2, hz - t2, r - t2, CornerSegs, DoorWidth);
            kit.Strip(mats.storefront, mats.storefront, mats.band, groundOuter, groundInner, 0f, h, closed: false);
            kit.Box(mats.band, new Vector3(0f, (DoorHeight + h) * 0.5f, hz - g - WallThickness * 0.5f), new Vector3(DoorWidth, h - DoorHeight, WallThickness));
            // Door frame (dark aluminium) and a stone threshold.
            foreach (float sx in new[] { -1f, 1f })
                kit.Box(mats.metal, new Vector3(sx * (DoorWidth * 0.5f - 0.05f), DoorHeight * 0.5f, hz - g - 0.04f), new Vector3(0.1f, DoorHeight, 0.12f));
            kit.Box(mats.metal, new Vector3(0f, DoorHeight - 0.05f, hz - g - 0.04f), new Vector3(DoorWidth, 0.1f, 0.12f));

            // Upper floors: ribbon glazing core with the white bands wrapped round it at every floor line.
            if (floors > 1)
                kit.Prism(mats.ribbon, mats.roof, core, h, top);
            else
                kit.Polygon(mats.roof, core, top, up: true);
            for (int f = 1; f < floors; f++)
                kit.Prism(mats.band, mats.band, footprint, f * h - 0.25f, f * h + 0.95f, bottom: true);
            // Parapet: a taller band ring round the roof.
            var parapetInner = LabMeshKit.RoundRect(hx - g, hz - g, r - g, CornerSegs);
            kit.Strip(mats.band, mats.band, mats.band, footprint, parapetInner, top - 0.25f, top + 1.0f, closed: true);
            kit.Prism(mats.band, mats.band, footprint, top - 0.25f, top - 0.01f, bottom: true); // underside of the top band

            // Plinth: a low stone skirt so the glass doesn't sit straight on the grass.
            var plinthOuter = LabMeshKit.RoundRectOpenFront(hx - g + 0.08f, hz - g + 0.08f, r - g + 0.08f, CornerSegs, DoorWidth);
            var plinthInner = LabMeshKit.RoundRectOpenFront(hx - g - 0.01f, hz - g - 0.01f, r - g - 0.01f, CornerSegs, DoorWidth);
            kit.Strip(mats.stone, mats.stone, mats.stone, plinthOuter, plinthInner, 0f, 0.18f, closed: false);

            BuildEntrance(kit, mats, hz);
            BuildSkylight(kit, mats, hx, hz, top);

            // Interior shell: floor and ceiling of the ground storey.
            var inner = LabMeshKit.RoundRect(hx - t2, hz - t2, r - t2, CornerSegs);
            kit.Polygon(mats.floor, inner, 0.012f, up: true);
            kit.Polygon(mats.ceiling, inner, h - 0.02f, up: false);

            kit.Build(root, "Lab_Shell", $"Lab_Shell_{ctx.spec.id}", ctx.meshes);

            // Colliders for the glazed ground-floor ring (one box per wall segment) and the entrance.
            var colliders = new GameObject("Lab_Colliders").transform;
            colliders.SetParent(root, false);
            var mid = LabMeshKit.RoundRectOpenFront(hx - g - WallThickness * 0.5f, hz - g - WallThickness * 0.5f, r - g - WallThickness * 0.5f, CornerSegs, DoorWidth);
            for (int i = 0; i + 1 < mid.Count; i++)
                SegmentCollider(colliders, $"Wall_{i:00}", mid[i], mid[i + 1], 0f, h, WallThickness + 0.04f);
            ColliderBox(colliders, "Door_Lintel", new Vector3(0f, (DoorHeight + h) * 0.5f, hz - g - WallThickness * 0.5f), new Vector3(DoorWidth, h - DoorHeight, WallThickness));
            ColliderBox(colliders, "Entrance_Steps", new Vector3(0f, 0.06f, hz + 1.6f), new Vector3(8f, 0.12f, 3.2f));
            foreach (float sx in new[] { -1f, 1f })
                ColliderBox(colliders, sx < 0 ? "Canopy_Post_L" : "Canopy_Post_R", new Vector3(sx * 3.5f, 1.5f, hz + 3.1f), new Vector3(0.22f, 3f, 0.22f));

            // Name on the band above the entrance (localized).
            Sign(root, "Lab_Sign", new Vector3(0f, h + 0.35f, hz + 0.03f), 180f, ExteriorSignKey, new Color(0.23f, 0.27f, 0.28f), 0.55f);
            return true;
        }

        /// <summary>White flat canopy on two slim posts, stone steps, the doorway.</summary>
        static void BuildEntrance(LabMeshKit kit, LabMaterials mats, float hz)
        {
            // Steps / landing (≤ 4 m in front of the facade).
            kit.Box(mats.stone, new Vector3(0f, 0.06f, hz + 1.6f), new Vector3(8f, 0.12f, 3.2f));
            kit.Box(mats.stone, new Vector3(0f, 0.03f, hz + 3.45f), new Vector3(8.4f, 0.06f, 0.5f));
            // Canopy slab hung from the first band.
            kit.Box(mats.band, new Vector3(0f, 3.15f, hz + 1.8f), new Vector3(7.6f, 0.28f, 3.6f));
            kit.Box(mats.ceiling, new Vector3(0f, 3.0f, hz + 1.8f), new Vector3(7.4f, 0.02f, 3.4f));
            foreach (float sx in new[] { -1f, 1f })
                kit.Box(mats.band, new Vector3(sx * 3.5f, 1.5f, hz + 3.1f), new Vector3(0.2f, 3f, 0.2f));
            // Two downlights under the canopy.
            foreach (float sx in new[] { -1.6f, 1.6f })
                kit.Box(mats.lightPanel, new Vector3(sx, 2.985f, hz + 1.8f), new Vector3(0.5f, 0.02f, 0.5f));
        }

        /// <summary>Blue glazed atrium roof (gabled) with white ribs, plus a plant box behind it.</summary>
        static void BuildSkylight(LabMeshKit kit, LabMaterials mats, float hx, float hz, float top)
        {
            float sx = Mathf.Min(5f, hx - 4f), sz = hz - 6.5f;
            if (sx < 1.5f || sz < 2f) return;
            float y0 = top + 0.45f, y1 = y0 + 1.6f;
            kit.Box(mats.skyFrame, new Vector3(0f, top + 0.22f, 0f), new Vector3(sx * 2f + 0.4f, 0.45f, sz * 2f + 0.4f));
            foreach (float side in new[] { -1f, 1f })
            {
                var a = new Vector3(side * sx, y0, -sz);
                var b = new Vector3(side * sx, y0, sz);
                var c = new Vector3(0f, y1, sz);
                var d = new Vector3(0f, y1, -sz);
                var outward = new Vector3(side * (y1 - y0), sx, 0f).normalized;
                kit.Quad(mats.skylight, a, b, c, d, outward, new Vector2(-sz, 0f), new Vector2(sz, 0f), new Vector2(sz, sx), new Vector2(-sz, sx));
            }
            foreach (float end in new[] { -1f, 1f })
                kit.Tri(mats.skylight, new Vector3(-sx, y0, end * sz), new Vector3(sx, y0, end * sz), new Vector3(0f, y1, end * sz),
                    new Vector3(0f, 0f, end), new Vector2(-sx, 0f), new Vector2(sx, 0f), new Vector2(0f, 1.6f));
            // Ribs across the slopes and a ridge beam.
            float slopeLen = Mathf.Sqrt(sx * sx + (y1 - y0) * (y1 - y0));
            float angle = Mathf.Atan2(y1 - y0, sx) * Mathf.Rad2Deg;
            int ribs = Mathf.Max(2, Mathf.RoundToInt(sz * 2f / 1.8f));
            for (int i = 0; i <= ribs; i++)
            {
                float z = -sz + i * (sz * 2f / ribs);
                foreach (float side in new[] { -1f, 1f })
                    kit.Box(mats.skyFrame, new Vector3(side * sx * 0.5f, (y0 + y1) * 0.5f + 0.04f, z), new Vector3(slopeLen, 0.08f, 0.12f),
                        Quaternion.Euler(0f, 0f, -side * angle));
            }
            kit.Box(mats.skyFrame, new Vector3(0f, y1 + 0.03f, 0f), new Vector3(0.2f, 0.12f, sz * 2f + 0.1f));
            // Rooftop plant at the back.
            kit.Box(mats.plant, new Vector3(0f, top + 0.8f, -hz + 3.1f), new Vector3(5f, 1.6f, 1.8f));
            kit.Box(mats.metal, new Vector3(-1.2f, top + 1.65f, -hz + 3.1f), new Vector3(1.2f, 0.1f, 1.2f));
            kit.Box(mats.metal, new Vector3(1.2f, top + 1.65f, -hz + 3.1f), new Vector3(1.2f, 0.1f, 1.2f));
        }

        // ------------------------------------------------------------------ helpers (also used by LabInterior)

        internal static GameObject ColliderBox(Transform parent, string name, Vector3 centre, Vector3 size, Quaternion? rot = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = centre;
            go.transform.localRotation = rot ?? Quaternion.identity;
            go.AddComponent<BoxCollider>().size = size;
            go.isStatic = true;
            return go;
        }

        static void SegmentCollider(Transform parent, string name, Vector2 a, Vector2 b, float y0, float y1, float thickness)
        {
            Vector2 e = b - a;
            float len = e.magnitude;
            if (len < 0.01f) return;
            Vector2 m = (a + b) * 0.5f;
            var rot = Quaternion.LookRotation(new Vector3(e.x, 0f, e.y));
            ColliderBox(parent, name, new Vector3(m.x, (y0 + y1) * 0.5f, m.y), new Vector3(thickness, y1 - y0, len + thickness * 0.5f), rot);
        }

        /// <summary>A localized 3D lettering sign (WorldSign) facing local yaw <paramref name="yaw"/>.</summary>
        internal static void Sign(Transform parent, string name, Vector3 localPos, float yaw, string key, Color color, float letterHeight)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            go.AddComponent<TextMesh>();
            var ws = go.AddComponent<CampusRx.UI.WorldSign>();
            var so = new SerializedObject(ws);
            so.FindProperty("textKey").stringValue = key;
            so.FindProperty("color").colorValue = color;
            so.FindProperty("letterHeight").floatValue = letterHeight;
            so.FindProperty("shader").objectReferenceValue = Shader.Find("CampusRx/WorldText");
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>EditorBridge: call CampusRx.Editor.Campus.LabBuilding.Preview → Temp/EditorBridge/preview/lab_*.png</summary>
        public static void Preview()
        {
            try
            {
                var root = CampusRx.Editor.Automation.PreviewKit.Begin("lab", interior: true);
                if (root == null) return;
                CampusRx.Editor.Automation.PreviewKit.Orbit(root, "lab");
                LabInterior.PreviewShots(root);
            }
            catch (System.Exception e)
            {
                Debug.LogError("[LabPreview] " + e);
                throw;
            }
        }

        /// <summary>Inside of the building (props, interactions). Building-local: +Z = door wall, origin = ground-floor centre.</summary>
        public static void BuildInterior(InteriorContext ctx) => LabInterior.Build(ctx);
    }
}
