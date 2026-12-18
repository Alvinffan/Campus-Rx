using System.IO;
using UnityEditor;
using UnityEngine;

namespace CampusRx.Editor.Campus
{
    /// <summary>
    /// Procedural greybox facade: one window bay per tile (3.2 m wide x 3 m storey), generated once into
    /// Art/Textures/T_Facade_Window2.png. Materials tint it per building type. Placeholder until the art pass.
    /// </summary>
    internal static class FacadeTextures
    {
        const string TexturePath = GreyboxKit.Root + "/Art/Textures/T_Facade_Window2.png";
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
                EditorUtility.SetDirty(mat);
            }
            return mat;
        }

        static Texture2D Texture()
        {
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath);
            if (tex != null) return tex;
            const int w = 64, h = 64;
            var t = new Texture2D(w, h, TextureFormat.RGB24, false);
            var wall = new Color(1f, 1f, 1f);
            var frame = new Color(0.77f, 0.75f, 0.72f);
            var glass = new Color(0.56f, 0.65f, 0.70f);
            var glassHi = new Color(0.62f, 0.71f, 0.76f);
            var sill = new Color(0.70f, 0.69f, 0.66f);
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
                    t.SetPixel(x, y, c);
                }
            t.Apply();
            GreyboxKit.EnsureFolder(Path.GetDirectoryName(TexturePath).Replace('\\', '/'));
            File.WriteAllBytes(TexturePath, t.EncodeToPNG());
            Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(TexturePath, ImportAssetOptions.ForceUpdate);
            if (AssetImporter.GetAtPath(TexturePath) is TextureImporter importer)
            {
                importer.wrapMode = TextureWrapMode.Repeat;
                importer.filterMode = FilterMode.Bilinear;
                importer.mipmapEnabled = true;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath);
        }
    }
}
