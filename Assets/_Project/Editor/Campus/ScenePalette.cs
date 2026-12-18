using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace CampusRx.Editor.Campus
{
    /// <summary>
    /// Scene colour palette from the 「场景设定」 sheet (low-saturation natural colours; only focal things
    /// such as the school name, black swans and cherry blossom get strong colour). Every greybox material
    /// created through <see cref="GreyboxKit.LoadOrCreateMaterial"/> takes its colour from here by name,
    /// so restyling the campus means editing Data/Campus/ScenePalette.asset and rebuilding.
    /// </summary>
    public class ScenePalette : ScriptableObject
    {
        public const string AssetPath = GreyboxKit.Root + "/Data/Campus/ScenePalette.asset";

        [Serializable]
        public struct Entry
        {
            public string material;
            public Color color;
        }

        [Header("Atmosphere")]
        public bool fog = true;
        public Color fogColor = Hex("#DCE6EA");
        [Range(0f, 0.02f)] public float fogDensity = 0.0018f;
        public Color sunColor = Hex("#FFF4E0");
        [Tooltip("Daytime sky at the top (sheet: #A9C7DA, a touch deeper overhead).")]
        public Color skyZenith = Hex("#5B8FCB");
        public Color skyHorizon = Hex("#D3E2EC");
        [Tooltip("Below-horizon colour of the sky: keep it close to the fog so the map edge melts away.")]
        public Color skyGround = Hex("#D3DDE0");

        [Tooltip("Material asset name → base colour. Names not listed keep the colour the builder asks for.")]
        public List<Entry> materials = Defaults();

        /// <summary>Photo texture for a ground material (CC0 ambientCG, see CREDITS.md). Overrides the flat colour.</summary>
        [Serializable]
        public struct Surface
        {
            public string material;
            public Texture2D albedo;
            public Texture2D normal;
            [Tooltip("Metres covered by one repeat of the texture (mesh UVs are in metres).")]
            [Min(0.1f)] public float tileMetres;
            [Tooltip("Multiplied with the texture.")]
            public Color tint;
            [Range(0f, 2f)] public float normalStrength;
            [Range(0f, 1f)] public float smoothness;
        }

        [Tooltip("Ground materials that use a tiled photo texture instead of a flat colour.")]
        public List<Surface> surfaces = new List<Surface>(); // filled from DefaultSurfaces() in Get()

        static ScenePalette cached;

        public static ScenePalette Get()
        {
            if (cached != null) return cached;
            cached = AssetDatabase.LoadAssetAtPath<ScenePalette>(AssetPath);
            if (cached != null)
            {
                // Pick up entries added to the code defaults since the asset was made.
                var have = new HashSet<string>();
                foreach (var e in cached.materials) have.Add(e.material);
                bool added = false;
                foreach (var e in Defaults())
                    if (have.Add(e.material)) { cached.materials.Add(e); added = true; }
                if (MergeSurfaces(cached)) added = true;
                if (added) EditorUtility.SetDirty(cached);
                return cached;
            }
            cached = CreateInstance<ScenePalette>();
            GreyboxKit.EnsureFolder(System.IO.Path.GetDirectoryName(AssetPath).Replace('\\', '/'));
            MergeSurfaces(cached);
            AssetDatabase.CreateAsset(cached, AssetPath);
            return cached;
        }

        /// <summary>Puts the ground surfaces and tree tints in the asset back to the code defaults (after tuning them in code).</summary>
        [MenuItem("Campus Rx/Art/Reset Ground And Tree Palette To Defaults")]
        public static void ResetSurfaceDefaults()
        {
            var p = Get();
            p.surfaces = DefaultSurfaces();
            foreach (var d in Defaults())
            {
                if (!d.material.StartsWith("M_Tree_")) continue;
                int i = p.materials.FindIndex(e => e.material == d.material);
                if (i >= 0) p.materials[i] = d; else p.materials.Add(d);
            }
            EditorUtility.SetDirty(p);
            AssetDatabase.SaveAssets();
            Debug.Log("[Campus Rx] Ground surfaces and tree tints reset. Rebuild the campus to apply.");
        }

        /// <summary>Adds code-default surfaces the asset lacks, and fills ones whose texture went missing.</summary>
        static bool MergeSurfaces(ScenePalette p)
        {
            bool changed = false;
            foreach (var d in DefaultSurfaces())
            {
                int i = p.surfaces.FindIndex(e => e.material == d.material);
                if (i < 0) { p.surfaces.Add(d); changed = true; }
                else if (p.surfaces[i].albedo == null && d.albedo != null) { p.surfaces[i] = d; changed = true; }
            }
            return changed;
        }

        public static Color Resolve(string materialName, Color fallback)
        {
            foreach (var e in Get().materials)
                if (e.material == materialName) return e.color;
            return fallback;
        }

        /// <summary>
        /// Puts the palette's photo texture (if any) on a material: base map + normal map, tiled per metre.
        /// Materials without a surface entry get their texture slots cleared only if they were set by this.
        /// </summary>
        public static void ApplySurface(Material mat)
        {
            if (mat == null || !mat.HasProperty("_BaseMap")) return;
            foreach (var e in Get().surfaces)
            {
                if (e.material != mat.name || e.albedo == null) continue;
                EnsureNormalMap(e.normal);
                float k = 1f / Mathf.Max(0.1f, e.tileMetres);
                mat.SetTexture("_BaseMap", e.albedo);
                mat.SetTextureScale("_BaseMap", new Vector2(k, k));
                mat.SetColor("_BaseColor", e.tint);
                mat.SetFloat("_Smoothness", e.smoothness);
                if (e.normal != null)
                {
                    mat.SetTexture("_BumpMap", e.normal);
                    mat.SetFloat("_BumpScale", e.normalStrength);
                    mat.EnableKeyword("_NORMALMAP");
                }
                EditorUtility.SetDirty(mat);
                return;
            }
        }

        static void EnsureNormalMap(Texture2D tex)
        {
            if (tex == null) return;
            var importer = AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(tex)) as TextureImporter;
            if (importer == null || importer.textureType == TextureImporterType.NormalMap) return;
            importer.textureType = TextureImporterType.NormalMap;
            importer.SaveAndReimport();
        }

        const string GroundTex = GreyboxKit.Root + "/Art/Textures/Ground/";

        static Surface S(string material, string texture, float tile, string tintHex, float normal = 1f, float smooth = 0.1f) => new Surface
        {
            material = material,
            albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(GroundTex + $"T_{texture}_Color.jpg"),
            normal = AssetDatabase.LoadAssetAtPath<Texture2D>(GroundTex + $"T_{texture}_Normal.jpg"),
            tileMetres = tile,
            tint = Hex(tintHex),
            normalStrength = normal,
            smoothness = smooth,
        };

        static List<Surface> DefaultSurfaces() => new List<Surface>
        {
            S("M_Grey_Ground", "Grass004", 3f, "#C9CDB2"),
            S("M_Grey_Area_grass", "Grass004", 3f, "#D0D4BA"),
            S("M_Grey_Area_stadium", "Grass004", 3f, "#D0D4BA"),
            S("M_Grey_Area_pitch", "Grass004", 2.5f, "#BCCDAE"),
            S("M_Grey_Area_wood", "Grass004", 3f, "#A9B497"),
            S("M_Grey_Area_scrub", "Grass004", 3f, "#BCC2A6"),
            S("M_Grey_Path", "PavingStones128", 2f, "#E8E6E1", 0.8f, 0.15f),
            S("M_Road_Asphalt", "Asphalt031", 4f, "#C9C9C9", 0.6f, 0.12f),
            S("M_Grey_Area_parking", "Asphalt031", 4f, "#D6D6D6", 0.6f, 0.12f),
            S("M_Grey_Area_track", "Asphalt031", 3f, "#C46A5A", 0.5f, 0.08f),
            S("M_Sports_Turf", "Grass004", 2f, "#9CCF84"),
            S("M_Sports_TurfStripe", "Grass004", 2f, "#B4E09A"),
        };

        public static void ApplyAtmosphere()
        {
            var p = Get();
            RenderSettings.fog = p.fog;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = p.fogColor;
            RenderSettings.fogDensity = p.fogDensity;
            if (RenderSettings.sun != null) RenderSettings.sun.color = p.sunColor;
            const string skyPath = GreyboxKit.Root + "/Art/Materials/M_Sky.mat";
            var shader = Shader.Find("CampusRx/Sky");
            var sky = AssetDatabase.LoadAssetAtPath<Material>(skyPath);
            if (sky == null)
            {
                sky = new Material(shader) { name = "M_Sky" };
                GreyboxKit.EnsureFolder(GreyboxKit.Root + "/Art/Materials");
                AssetDatabase.CreateAsset(sky, skyPath);
            }
            if (sky.shader != shader) sky.shader = shader;
            Shader.SetGlobalColor("_CampusSkyZenith", p.skyZenith); // water reflections in edit mode
            Shader.SetGlobalColor("_CampusSkyHorizon", p.skyHorizon);
            sky.SetColor("_Zenith", p.skyZenith);
            sky.SetColor("_Horizon", p.skyHorizon);
            sky.SetColor("_Ground", p.skyGround);
            if (RenderSettings.sun != null) sky.SetVector("_SunDir", -RenderSettings.sun.transform.forward);
            EditorUtility.SetDirty(sky);
            RenderSettings.skybox = sky;
            DynamicGI.UpdateEnvironment();
        }

        static Color Hex(string hex) => ColorUtility.TryParseHtmlString(hex, out var c) ? c : Color.magenta;

        static Entry E(string material, string hex) => new Entry { material = material, color = Hex(hex) };

        static List<Entry> Defaults() => new List<Entry>
        {
            // Ground, paving, water, trees
            E("M_Grey_Ground", "#869E70"),        // 草地
            E("M_Grey_Path", "#CBC6BB"),          // 石材铺地
            E("M_Grey_Water", "#6F8E98"),         // 湖水
            E("M_Grey_Trunk", "#5E4A3A"),
            E("M_Grey_Canopy", "#55784A"),        // 树冠
            E("M_Grey_Canopy_Cherry", "#EDC6CF"), // 樱花
            E("M_Grey_Canopy_Cedar", "#3E5E48"),  // 雪松
            E("M_Grey_Canopy_Osmanthus", "#3F6237"), // 桂花
            E("M_Grey_Canopy_Willow", "#86A863"), // 垂柳
            // Card trees (TreeKit): tints multiply the leaf textures
            E("M_Tree_Bark", "#8C847C"),
            E("M_Tree_Leaf_Broad", "#A9B993"),
            E("M_Tree_Leaf_Osmanthus", "#7E9070"),  // 桂花: darker, glossier
            E("M_Tree_Leaf_Blossom", "#FFFFFF"),
            E("M_Tree_Leaf_Willow", "#D5E0BE"),
            E("M_Tree_Leaf_Cedar", "#B4BDB0"),
            E("M_Grey_Area_grass", "#869E70"),
            E("M_Grey_Area_wood", "#6E8F5E"),
            E("M_Grey_Area_scrub", "#7E9A68"),
            E("M_Grey_Area_stadium", "#869E70"),
            E("M_Grey_Area_track", "#B5574A"),
            E("M_Grey_Area_pitch", "#6E8F5E"),
            E("M_Grey_Area_pool", "#8FA9B6"),
            E("M_Grey_Area_parking", "#A3A098"),
            // Buildings: off-white blocks, glass bands, grey roofs; dorms a little warmer
            E("M_Facade_Dorm", "#EDE4D6"),
            E("M_Facade_University", "#9EA0A1"),
            E("M_Facade_University_Light", "#C2C3C0"),
            E("M_Facade_University_Dark", "#7E8183"),
            E("M_Roof_Parts", "#A9A9A5"),
            E("M_Facade_Other", "#ABA9A4"),
            E("M_Facade_Teaching", "#E6E5E0"),
            E("M_Facade_Canteen", "#E9DFD2"),
            E("M_Facade_Lab", "#DFE5E1"),
            E("M_Facade_Library", "#E4E2DC"),
            E("M_Facade_Library_Glass", "#F4F4F2"),  // 玻璃幕墙 (texture carries the glass colour)
            E("M_Facade_Museum", "#E3DCCF"),
            E("M_Grey_Dorm", "#D9CDB8"),
            E("M_Grey_Teaching", "#C9C6BE"),
            E("M_Grey_Canteen", "#D2BFA8"),
            E("M_Grey_Lab", "#BFCBC4"),
            E("M_Grey_Library", "#C9C6BE"),
            E("M_Grey_Museum", "#CFC3AE"),
            E("M_Grey_Roof", "#A3A098"),
            E("M_Grey_Railing", "#C9C6BE"),
            E("M_Grey_Fence", "#3F4447"),
            E("M_Grey_Gate", "#C9C6BE"),          // 花岗岩门楼
            E("M_Grey_Block", "#C9C6BE"),
            E("M_Gate_Cap", "#D6D3CB"),
            E("M_Gate_Trim", "#8F8C85"),
            E("M_Gatehouse_Wall", "#E7E5DF"),
            E("M_Gatehouse_Window", "#9DB4C1"),
            E("M_Grey_InteriorFloor", "#B9B4A9"), // 水磨石
            // Props
            E("M_Grey_Prop", "#B58A5E"),          // 木材
            E("M_Grey_Counter", "#ECEAE4"),
            E("M_Delivery_Rack", "#BFC4C6"),      // 智能外卖柜
            // Street props (常用道具)
            E("M_Prop_Metal", "#3F4447"),
            E("M_Prop_BenchWood", "#A5774E"),
            E("M_Prop_LampGlow", "#F3E3B0"),
            E("M_Prop_BinLid", "#8A8D90"),
            E("M_Prop_BinBlue", "#3F6FA6"),
            E("M_Prop_BinGreen", "#4E8A52"),
            E("M_Prop_BinRed", "#B8453A"),
            E("M_Prop_BinGrey", "#6E7174"),
            E("M_Prop_VendingBody", "#2F5D50"),
            E("M_Prop_VendingWindow", "#D9E2E3"),
            E("M_Prop_VendingDark", "#1E3F36"),
            E("M_Prop_BikeFrame", "#5F7F8E"),
            E("M_Prop_Tyre", "#2F3336"),
            E("M_Prop_Saddle", "#8A7660"),
            // Classroom (标准教室)
            E("M_Class_DeskTop", "#C9A27A"),
            E("M_Class_DeskFront", "#A9835E"),
            E("M_Class_Chair", "#6F8392"),
            E("M_Class_Blackboard", "#3D5649"),
            E("M_Class_BoardFrame", "#8A7660"),
            // Dorm room
            E("M_Dorm_Wall", "#ECEAE4"),
            E("M_Dorm_Floor", "#C4B9A6"),
            E("M_Dorm_Wood", "#B58A5E"),
            E("M_Dorm_Frame", "#7D8E9C"),         // 铁架床
            E("M_Dorm_Glass", "#C8DDE8"),
            E("M_Dorm_Bedding_0", "#7E9BB5"),
            E("M_Dorm_Bedding_1", "#D9B8B0"),
            E("M_Dorm_Bedding_2", "#7E9A72"),
            E("M_Dorm_Bedding_3", "#C98B7A"),
            E("M_Dorm_Linen", "#E6E2D8"),
            E("M_Dorm_Laptop", "#3A3F44"),
            E("M_Dorm_Book_0", "#B5574A"),
            E("M_Dorm_Book_1", "#6C8EAD"),
            E("M_Dorm_Book_2", "#D6B25E"),
            E("M_Dorm_Book_3", "#7E9A72"),
        };
    }
}
