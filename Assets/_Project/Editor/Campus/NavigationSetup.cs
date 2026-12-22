using System.IO;
using CampusRx.UI;
using UnityEditor;
using UnityEngine;

namespace CampusRx.Editor.Campus
{
    /// <summary>
    /// 导航引导线: arrow texture (Art/UI/NavArrow.png, generated), unlit line material, and the
    /// <see cref="NavigationGuide"/> on Game Systems. Config in Data/UI/NavigationConfig.asset.
    /// </summary>
    internal static class NavigationSetup
    {
        const string TexturePath = GreyboxKit.Root + "/Art/UI/NavArrow.png";
        const string MaterialPath = GreyboxKit.Root + "/Art/Materials/M_NavLine.mat";
        const string ConfigPath = GreyboxKit.Root + "/Data/UI/NavigationConfig.asset";

        public static void Build(CampusGameplayBuilder.Result systems)
        {
            var config = GreyboxKit.LoadOrCreate<NavigationConfig>(ConfigPath);
            var material = LineMaterial(config.color);
            var go = new GameObject("Navigation Line");
            go.transform.SetParent(systems.systems.transform, false);
            go.transform.rotation = Quaternion.LookRotation(Vector3.up); // TransformZ alignment: lie flat, face up
            var line = go.AddComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.alignment = LineAlignment.TransformZ;
            line.textureMode = LineTextureMode.Stretch;
            line.numCornerVertices = 3;
            line.numCapVertices = 2;
            line.widthMultiplier = config.width;
            line.sharedMaterial = material;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.positionCount = 0;
            var guide = systems.systems.AddComponent<NavigationGuide>();
            guide.Configure(systems.session, systems.systems.GetComponent<CampusRx.Quests.QuestService>(), config, line);
            EditorUtility.SetDirty(guide);

            // GTA-style pink beams: the navigation target, and the classroom seat to use.
            var beamMat = BeamMaterial();
            var big = Beam(systems.systems.transform, "Nav_Beam", beamMat, 0.9f, 40f, 2.4f);
            var small = Beam(systems.systems.transform, "Nav_SeatBeam", beamMat, 0.35f, 2.4f, 0.9f);
            var seats = Object.FindObjectsByType<CampusRx.Interactions.ClassroomSeat>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            var beacon = systems.systems.AddComponent<NavigationBeacon>();
            beacon.Configure(systems.session, guide, big, small, seats);
            EditorUtility.SetDirty(beacon);
        }

        const string BeamMaterialPath = GreyboxKit.Root + "/Art/Materials/M_NavBeacon.mat";

        /// <summary>A beam with its pivot at the foot: a tall translucent column plus a flat ring on the ground.</summary>
        static Transform Beam(Transform parent, string name, Material mat, float width, float height, float ring)
        {
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);
            var column = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Object.DestroyImmediate(column.GetComponent<Collider>());
            column.name = "Column";
            column.transform.SetParent(root, false);
            column.transform.localPosition = new Vector3(0f, height * 0.5f, 0f);
            column.transform.localScale = new Vector3(width, height * 0.5f, width);
            var disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Object.DestroyImmediate(disc.GetComponent<Collider>());
            disc.name = "Ring";
            disc.transform.SetParent(root, false);
            disc.transform.localPosition = new Vector3(0f, 0.04f, 0f);
            disc.transform.localScale = new Vector3(ring, 0.01f, ring);
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>())
            {
                r.sharedMaterial = mat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
            root.gameObject.SetActive(false);
            return root;
        }

        static Material BeamMaterial()
        {
            var shader = Shader.Find("Universal Render Pipeline/Unlit");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(BeamMaterialPath);
            if (mat == null)
            {
                mat = new Material(shader) { name = "M_NavBeacon" };
                AssetDatabase.CreateAsset(mat, BeamMaterialPath);
            }
            mat.shader = shader;
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 0f);
            mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One); // additive glow
            mat.SetFloat("_ZWrite", 0f);
            mat.SetFloat("_Cull", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            mat.SetColor("_BaseColor", new Color(1f, 0.25f, 0.7f, 0.45f));
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Material LineMaterial(Color color)
        {
            var tex = ArrowTexture(color);
            var mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            var shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (mat == null)
            {
                mat = new Material(shader) { name = "M_NavLine" };
                AssetDatabase.CreateAsset(mat, MaterialPath);
            }
            if (mat.shader != shader) mat.shader = shader;
            mat.SetTexture("_BaseMap", tex);
            mat.SetTexture("_MainTex", tex);
            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_Cull", 0f); // double-sided: a flat line seen from above either way
            mat.renderQueue = 2450; // after opaque ground, so it isn't z-fought away
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>A coloured band with a white chevron pointing along +U (the line's direction).</summary>
        static Texture2D ArrowTexture(Color band)
        {
            const int w = 64, h = 32;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var px = new Color[w * h];
            Color edge = Color.Lerp(band, Color.white, 0.55f);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float v = Mathf.Abs((y + 0.5f) / h - 0.5f) * 2f;     // 0 centre .. 1 edge
                    float u = (x + 0.5f) / w;
                    float tip = 0.62f - v * 0.30f;                       // chevron: tip at the centre line
                    bool chevron = u > tip - 0.16f && u < tip && v < 0.78f;
                    Color c = v > 0.86f ? edge : band;
                    px[y * w + x] = chevron ? Color.white : c;
                }
            tex.SetPixels(px);
            tex.Apply();
            Directory.CreateDirectory(Path.GetDirectoryName(TexturePath));
            File.WriteAllBytes(TexturePath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(TexturePath);
            if (AssetImporter.GetAtPath(TexturePath) is TextureImporter ti)
            {
                ti.wrapMode = TextureWrapMode.Repeat;
                ti.mipmapEnabled = true;
                ti.alphaIsTransparency = false;
                ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath);
        }
    }
}
