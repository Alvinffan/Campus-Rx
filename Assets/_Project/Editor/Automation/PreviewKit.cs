using System.Collections.Generic;
using System.IO;
using System.Linq;
using CampusRx.Editor.Campus;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CampusRx.Editor.Automation
{
    /// <summary>
    /// Fast look at one gameplay building without rebuilding the campus: an empty scratch scene with
    /// ground, sun, sky and the scene palette, the building built by its own builder (exterior and,
    /// optionally, interior), and screenshots into Temp/EditorBridge/preview/. Sizes come from the last
    /// campus build (Data/Campus/CampusLayout_Osm.asset), so the preview matches the real footprint.
    /// Typical use from a builder file:
    ///   public static void Preview() { var b = PreviewKit.Begin("dorm_a", interior: true); PreviewKit.Shoot(...); }
    /// and then EditorBridge: call CampusRx.Editor.Campus.DormBuilding.Preview
    /// </summary>
    public static class PreviewKit
    {
        public static string Dir => Path.Combine(Directory.GetCurrentDirectory(), "Temp/EditorBridge/preview");

        /// <summary>Opens a new empty scene with ground, sun and sky only (for gates and other non-buildings).</summary>
        internal static Transform BeginEmpty()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            GreyboxKit.CreateSunAndVolume();
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";
            ground.transform.localScale = Vector3.one * 20f;
            ground.GetComponent<Renderer>().sharedMaterial = GreyboxKit.LoadOrCreateMaterial("M_Grey_Ground", Color.green);
            InitSigns();
            return new GameObject("Preview").transform;
        }

        /// <summary>Loads localization in edit mode and refreshes every WorldSign, so lettering shows in shots.</summary>
        internal static void InitSigns()
        {
            if (!CampusRx.Core.Loc.IsReady)
                CampusRx.Core.Loc.Init(AssetDatabase.LoadAssetAtPath<CampusRx.Core.LocalizationConfig>(GreyboxKit.Root + "/Data/Core/LocalizationConfig.asset"));
            foreach (var sign in Object.FindObjectsByType<CampusRx.UI.WorldSign>(FindObjectsSortMode.None))
            {
                sign.enabled = false;
                sign.enabled = true;
            }
        }

        /// <summary>Opens a new empty scene and builds the building with this place id at the origin (yaw 0, door +Z).</summary>
        internal static Transform Begin(string placeId, bool interior)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            GreyboxKit.CreateSunAndVolume();
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";
            ground.transform.localScale = Vector3.one * 20f;
            ground.GetComponent<Renderer>().sharedMaterial = GreyboxKit.LoadOrCreateMaterial("M_Grey_Ground", Color.green);
            var layout = AssetDatabase.LoadAssetAtPath<CampusLayout>(OsmCampusBuilder.LayoutPath);
            var src = layout != null ? layout.buildings.FirstOrDefault(b => b.id == placeId) : null;
            if (src == null)
            {
                Debug.LogError($"[Preview] no building '{placeId}' in {OsmCampusBuilder.LayoutPath}: build the campus once first.");
                return null;
            }
            var spec = new BuildingSpec(src.id, src.objectName, src.kind, Vector2.zero, 0f, src.size, src.floors, src.enterable || interior);
            var parent = new GameObject("Preview").transform;
            var root = OsmCampusBuilder.BuildSingleBuilding(parent, layout, spec, new List<Mesh>());
            if (interior)
            {
                var props = new GameObject("Props").transform;
                props.SetParent(root, false);
                BuildingStyles.Interior(new InteriorContext
                {
                    props = props, spec = spec, w = spec.size.x, d = spec.size.y,
                    storeyHeight = layout.floorHeight, wallThickness = layout.wallThickness,
                    matProp = GreyboxKit.LoadOrCreateMaterial("M_Grey_Prop", Color.grey),
                    matCounter = GreyboxKit.LoadOrCreateMaterial("M_Grey_Counter", Color.grey),
                });
            }
            InitSigns();
            Debug.Log($"[Preview] {placeId}: size {spec.size.x:0.0} x {spec.size.y:0.0} m, {spec.floors} floors of {layout.floorHeight} m");
            return root;
        }

        /// <summary>Standard four views of a building: front, front three-quarter, back, aerial → preview/&lt;name&gt;_*.png.</summary>
        internal static void Orbit(Transform root, string name)
        {
            if (root == null) return;
            var b = new Bounds(root.position, Vector3.one);
            foreach (var r in root.GetComponentsInChildren<Renderer>()) b.Encapsulate(r.bounds);
            float size = Mathf.Max(b.size.x, b.size.z, b.size.y);
            Vector3 c = b.center, eye = Vector3.up * 1.6f;
            Shoot(new Vector3(c.x, 0f, b.max.z + size * 1.1f) + eye, c, $"{name}_front");
            Shoot(new Vector3(b.max.x + size * 0.8f, 0f, b.max.z + size * 0.8f) + eye, c, $"{name}_34");
            Shoot(new Vector3(c.x - size * 0.3f, 0f, b.min.z - size * 1.1f) + eye, c, $"{name}_back");
            Shoot(c + new Vector3(size * 0.7f, size * 1.1f, size * 0.9f), c, $"{name}_aerial");
        }

        /// <summary>Renders from <paramref name="from"/> towards <paramref name="lookAt"/> into preview/&lt;file&gt;.png.</summary>
        public static void Shoot(Vector3 from, Vector3 lookAt, string file, float fov = 60f, int w = 1280, int h = 720)
        {
            var go = new GameObject("_PreviewCam");
            try
            {
                var cam = go.AddComponent<Camera>();
                cam.fieldOfView = fov; cam.nearClipPlane = 0.05f; cam.farClipPlane = 2000f;
                go.transform.SetPositionAndRotation(from, Quaternion.LookRotation(lookAt - from));
                var rt = new RenderTexture(w, h, 24);
                var prev = RenderTexture.active;
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                tex.Apply();
                Directory.CreateDirectory(Dir);
                File.WriteAllBytes(Path.Combine(Dir, file.EndsWith(".png") ? file : file + ".png"), tex.EncodeToPNG());
                RenderTexture.active = prev;
                cam.targetTexture = null;
                Object.DestroyImmediate(tex);
                rt.Release();
                Object.DestroyImmediate(rt);
            }
            finally { Object.DestroyImmediate(go); }
        }
    }
}
