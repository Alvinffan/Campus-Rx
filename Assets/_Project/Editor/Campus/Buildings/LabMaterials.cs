using System.IO;
using UnityEditor;
using UnityEngine;

namespace CampusRx.Editor.Campus
{
    /// <summary>
    /// Materials and procedural textures of the lab building (Art/Materials/M_Lab_*, Art/Textures/T_Lab_*).
    /// Colours: reference photos (Reference/实验楼*.jpeg, 实验室.jpeg) and the art sheet's lab props.
    /// </summary>
    internal sealed class LabMaterials
    {
        /// <summary>Width of one mullion bay of the ribbon glazing, in metres.</summary>
        public const float BayWidth = 1.5f;

        public Material band, roof, ribbon, storefront, skylight, skyFrame, plant, stone, metal;
        public Material floor, ceiling, wall, lightPanel, glassClear;
        public Material benchTop, cabinet, cabinetDoor, wood, shelfMetal;
        public Material liquidGreen, liquidRed, liquidAmber, bottleBrown, rubber;
        public Material hoodBody, hoodTrim, hoodInside, instrumentBlue, instrumentWhite, screen, cylinder, stoolSeat;
        public Material stair, board, signPlate, leaf, pot;

        static Color Hex(string hex) => ColorUtility.TryParseHtmlString(hex, out var c) ? c : Color.magenta;
        static Material M(string name, string hex) => GreyboxKit.LoadOrCreateMaterial(name, Hex(hex));

        public static LabMaterials Load()
        {
            var m = new LabMaterials
            {
                band = M("M_Lab_Band", "#F3F3EF"),
                roof = M("M_Lab_Roof", "#B4B7B3"),
                skyFrame = M("M_Lab_SkylightFrame", "#EEEEEA"),
                plant = M("M_Lab_RoofPlant", "#A9AEAD"),
                stone = M("M_Lab_Stone", "#C9C6BE"),
                metal = M("M_Prop_Metal", "#3F4447"),
                floor = M("M_Lab_Floor", "#D3D6D1"),
                ceiling = M("M_Lab_Ceiling", "#F1F1ED"),
                wall = M("M_Lab_Wall", "#EAEBE7"),
                benchTop = M("M_Lab_BenchTop", "#2E3A3F"),
                cabinet = M("M_Lab_Cabinet", "#E1E4E1"),
                cabinetDoor = M("M_Lab_CabinetDoor", "#C6CED0"),
                wood = M("M_Lab_Wood", "#A5774E"),
                shelfMetal = M("M_Lab_ShelfMetal", "#8F989C"),
                liquidGreen = M("M_Lab_LiquidGreen", "#7FB8A8"),
                liquidRed = M("M_Lab_LiquidRed", "#C98B7A"),
                liquidAmber = M("M_Lab_LiquidAmber", "#D6B25E"),
                bottleBrown = M("M_Lab_BottleBrown", "#6E4B30"),
                rubber = M("M_Lab_Rubber", "#2B3134"),
                hoodBody = M("M_Lab_HoodBody", "#E5E7E3"),
                hoodTrim = M("M_Lab_HoodTrim", "#97A1A4"),
                hoodInside = M("M_Lab_HoodInside", "#C3CACB"),
                instrumentBlue = M("M_Lab_InstrumentBlue", "#2F6FA6"),
                instrumentWhite = M("M_Lab_InstrumentWhite", "#EFEFEA"),
                screen = M("M_Lab_Screen", "#22292C"),
                cylinder = M("M_Lab_GasCylinder", "#4F86A6"),
                stoolSeat = M("M_Lab_StoolSeat", "#5F7F8E"),
                stair = M("M_Lab_Stair", "#D9C6A4"),
                board = M("M_Lab_NoticeBoard", "#5E7A6A"),
                signPlate = M("M_Lab_SignPlate", "#3A4448"),
                leaf = M("M_Lab_Leaf", "#55784A"),
                pot = M("M_Lab_Pot", "#EDEBE5"),
            };
            m.ribbon = Textured("M_Lab_Ribbon", "#FFFFFF", "T_Lab_Ribbon", PaintRibbon, 0.55f);
            m.storefront = Textured("M_Lab_Storefront", "#FFFFFF", "T_Lab_Storefront", PaintStorefront, 0.55f);
            m.skylight = M("M_Lab_Skylight", "#5D90C4");
            m.skylight.SetFloat("_Smoothness", 0.8f);
            m.lightPanel = M("M_Lab_LightPanel", "#FFFBF0");
            if (!m.lightPanel.IsKeywordEnabled("_EMISSION"))
            {
                m.lightPanel.EnableKeyword("_EMISSION");
                m.lightPanel.SetColor("_EmissionColor", new Color(0.9f, 0.88f, 0.82f));
                m.lightPanel.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                EditorUtility.SetDirty(m.lightPanel);
            }
            m.glassClear = Transparent(GreyboxKit.LoadOrCreateMaterial("M_Lab_GlassClear", new Color(0.91f, 0.94f, 0.95f, 0.32f)));
            return m;
        }

        /// <summary>URP Lit switched to alpha-blended transparency (idempotent).</summary>
        static Material Transparent(Material mat)
        {
            if (mat.GetFloat("_Surface") < 0.5f || mat.renderQueue != (int)UnityEngine.Rendering.RenderQueue.Transparent)
            {
                mat.SetFloat("_Surface", 1f);
                mat.SetFloat("_Blend", 0f);
                mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                mat.SetFloat("_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
                mat.SetFloat("_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                mat.SetFloat("_ZWrite", 0f);
                mat.SetFloat("_Smoothness", 0.85f);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.SetOverrideTag("RenderType", "Transparent");
                mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
                mat.SetShaderPassEnabled("DepthOnly", false);
                mat.SetShaderPassEnabled("SHADOWCASTER", false);
                EditorUtility.SetDirty(mat);
            }
            return mat;
        }

        // ------------------------------------------------------------------ textures (one tile = 1.5 m x one 3.6 m storey)

        const int TexW = 48, TexH = 116;

        /// <summary>Upper-floor ribbon glazing: dark blue-grey glass with thin mullions and a sky reflection.</summary>
        static Color PaintRibbon(int x, int y)
        {
            var mullion = Hex("#B8C1C5");
            var low = Hex("#3B505E");
            var high = Hex("#7690A0");
            if (x <= 1 || x >= TexW - 2) return mullion;
            float t = y / (float)(TexH - 1);
            var c = Color.Lerp(low, high, t * t);
            // A soft diagonal reflection streak.
            float d = (x * 1.6f + y) % 90f;
            if (d < 10f) c = Color.Lerp(c, high, 0.35f);
            return c;
        }

        /// <summary>Ground-floor shop-front glazing: lighter glass, a transom at 2.9 m and a dark base rail.</summary>
        static Color PaintStorefront(int x, int y)
        {
            var frame = Hex("#59646A");
            var glass = Hex("#6F8A99");
            var glassHi = Hex("#A7BCC6");
            float metres = y / (float)TexH * 3.6f;
            if (metres < 0.12f) return frame;
            if (x <= 1 || x >= TexW - 2) return frame;
            if (Mathf.Abs(metres - 2.9f) < 0.05f) return frame;
            float t = metres / 3.6f;
            var c = Color.Lerp(glass, glassHi, t);
            float d = (x * 1.4f + y) % 70f;
            if (d < 8f) c = Color.Lerp(c, glassHi, 0.5f);
            return c;
        }

        static Material Textured(string name, string tint, string texName, System.Func<int, int, Color> paint, float smoothness)
        {
            var mat = M(name, tint);
            var tex = Texture(GreyboxKit.Root + $"/Art/Textures/{texName}.png", paint);
            var scale = new Vector2(1f / BayWidth, 1f / 3.6f);
            if (mat.mainTexture != tex || mat.mainTextureScale != scale || !Mathf.Approximately(mat.GetFloat("_Smoothness"), smoothness))
            {
                mat.mainTexture = tex;
                mat.mainTextureScale = scale;
                mat.SetFloat("_Smoothness", smoothness);
                EditorUtility.SetDirty(mat);
            }
            return mat;
        }

        static Texture2D Texture(string path, System.Func<int, int, Color> paint)
        {
            var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (existing != null) return existing;
            var t = new Texture2D(TexW, TexH, TextureFormat.RGB24, false);
            for (int y = 0; y < TexH; y++)
                for (int x = 0; x < TexW; x++)
                    t.SetPixel(x, y, paint(x, y));
            t.Apply();
            GreyboxKit.EnsureFolder(Path.GetDirectoryName(path).Replace('\\', '/'));
            File.WriteAllBytes(path, t.EncodeToPNG());
            Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            if (AssetImporter.GetAtPath(path) is TextureImporter importer)
            {
                importer.wrapMode = TextureWrapMode.Repeat;
                importer.filterMode = FilterMode.Bilinear;
                importer.mipmapEnabled = true;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
    }
}
