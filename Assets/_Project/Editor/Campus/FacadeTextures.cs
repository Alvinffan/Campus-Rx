using System.IO;
using UnityEditor;
using UnityEngine;

namespace CampusRx.Editor.Campus
{
    /// <summary>
    /// Procedural greybox facade: one window bay per tile (3.2 m wide x 3 m storey), generated once into
    /// Art/Textures/T_Facade_Window3.png. Materials tint it per building type. Placeholder until the art pass.
    /// </summary>
    internal static class FacadeTextures
    {
        const string TexturePath = GreyboxKit.Root + "/Art/Textures/T_Facade_Window3.png";
        public const float BayWidth = 3.2f;
        public const float StoreyHeight = 3.0f;

        public static Material Material(string name, Color tint)
        {
            var mat = GreyboxKit.LoadOrCreateMaterial(name, tint);
            var tex = Texture();
            if (mat.mainTexture != tex)
            {
                mat.mainTexture = tex;
                mat.mainTextureScale = new Vector2(1f / BayWidth, 1f / StoreyHeight);
            }
            GlossFromAlpha(mat, 0.92f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>Smoothness = texture alpha × <paramref name="max"/>: the glass panes reflect the sky, the wall stays matte.</summary>
        static void GlossFromAlpha(Material mat, float max)
        {
            mat.SetFloat("_SmoothnessTextureChannel", 1f);
            mat.EnableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
            mat.SetFloat("_Smoothness", max);
        }

        const string CurtainPath = GreyboxKit.Root + "/Art/Textures/T_Facade_CurtainWall2.png";

        /// <summary>
        /// Glass curtain wall (library in the 「场景设定」 sheet): a white floor slab band per storey and
        /// full-height glass with mullions between. Keep the tint near white so the glass keeps its colour.
        /// </summary>
        public static Material CurtainWall(string name, Color tint)
        {
            var mat = GreyboxKit.LoadOrCreateMaterial(name, tint);
            var tex = Texture(CurtainPath, (x, y) =>
            {
                var slab = new Color(0.90f, 0.89f, 0.86f, 0.15f);
                var mullion = new Color(0.82f, 0.81f, 0.78f, 0.5f);
                var glass = new Color(0.40f, 0.49f, 0.55f, 0.97f);
                var glassHi = new Color(0.52f, 0.60f, 0.65f, 0.97f);
                if (y <= 9) return slab;                        // floor slab band
                if (x <= 1 || x >= 62 || x == 31 || x == 32) return mullion;
                if (y == 40) return mullion;                    // transom
                float sheen = (x + y * 0.6f) % 64f;
                return Color.Lerp(glass, glassHi, (y - 10) / 108f + (sheen < 6f ? 0.25f : 0f));
            });
            if (mat.mainTexture != tex)
            {
                mat.mainTexture = tex;
                mat.mainTextureScale = new Vector2(1f / BayWidth, 1f / StoreyHeight);
            }
            GlossFromAlpha(mat, 0.92f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Texture2D Texture() => Texture(TexturePath, null);

        static Texture2D Texture(string texturePath, System.Func<int, int, Color> paint)
        {
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
            if (tex != null) return tex;
            const int w = 64, h = 64;
            // Alpha = smoothness (wall matte, frames satin, glass glossy); the glass is darker than before because it
            // now reflects the sky cubemap (Art/SkyReflection) on top.
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var wall = new Color(1f, 1f, 1f, 0.12f);
            var frame = new Color(0.77f, 0.75f, 0.72f, 0.45f);
            var glass = new Color(0.36f, 0.44f, 0.50f, 0.97f);
            var glassHi = new Color(0.42f, 0.50f, 0.56f, 0.97f);
            var sill = new Color(0.70f, 0.69f, 0.66f, 0.2f);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    Color c = wall;
                    bool inFrame = x >= 13 && x <= 51 && y >= 18 && y <= 54;
                    bool inGlass = x >= 15 && x <= 49 && y >= 20 && y <= 52;
                    if (inFrame) c = frame;
                    if (inGlass) c = (x - y > 0) ? glass : glassHi; // a diagonal sheen
                    if (inGlass && (x == 32 || x == 33)) c = frame;  // mullion
                    if (x >= 11 && x <= 53 && y >= 15 && y <= 17) c = sill;
                    if (y <= 1) c = sill; // storey line
                    if (paint != null) c = paint(x, y);
                    t.SetPixel(x, y, c);
                }
            t.Apply();
            GreyboxKit.EnsureFolder(Path.GetDirectoryName(texturePath).Replace('\\', '/'));
            File.WriteAllBytes(texturePath, t.EncodeToPNG());
            Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(texturePath, ImportAssetOptions.ForceUpdate);
            if (AssetImporter.GetAtPath(texturePath) is TextureImporter importer)
            {
                importer.wrapMode = TextureWrapMode.Repeat;
                importer.filterMode = FilterMode.Bilinear;
                importer.mipmapEnabled = true;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
        }
    }
}
