using System.IO;
using UnityEditor;
using UnityEngine;

namespace CampusRx.Editor.Campus
{
    /// <summary>
    /// Procedural textures for the canteen (Reference/2食堂2, 2食堂5): grey aluminium-and-glass curtain wall on the
    /// upper floors, a glazed shop-front ground floor, the dark grey facing-brick stair tower and the terrazzo
    /// floor tiles inside. Generated once into Art/Textures/T_Canteen_*.png (delete a file to regenerate it).
    /// All are tiled in metres (the facade meshes carry metre UVs).
    /// </summary>
    internal static class CanteenTextures
    {
        const string Dir = GreyboxKit.Root + "/Art/Textures";
        public const float BayWidth = 3.2f;

        /// <summary>Upper floors: slab band, dark mullions, glass with a grey spandrel panel on top.</summary>
        public static Material Curtain(float storey) => Mat("M_Canteen_Curtain", "T_Canteen_Curtain", new Vector2(BayWidth, storey), 128, 128, (x, y) =>
        {
            var slab = new Color(0.80f, 0.81f, 0.80f);
            var mullion = new Color(0.36f, 0.38f, 0.40f);
            var panel = new Color(0.55f, 0.58f, 0.60f);
            var glass = new Color(0.34f, 0.47f, 0.56f);
            var glassHi = new Color(0.58f, 0.70f, 0.77f);
            if (y < 16) return slab;
            if (y < 19) return mullion;
            if (x < 3 || x > 124 || (x >= 62 && x <= 65)) return mullion;
            if (y >= 95 && y <= 98) return mullion;
            if (y > 98) return (x % 32 == 0) ? Color.Lerp(panel, mullion, 0.5f) : panel;
            float t = (y - 19) / 76f;
            float sheen = Mathf.Repeat(x + y * 0.7f, 90f);
            var c = Color.Lerp(glass, glassHi, t * 0.6f);
            if (sheen < 10f) c = Color.Lerp(c, glassHi, 0.6f);
            return c;
        });

        /// <summary>Ground floor: dark plinth, tall glazing with a transom, dark fascia band above (banners hang there).</summary>
        public static Material Storefront(float storey) => Mat("M_Canteen_Storefront", "T_Canteen_Storefront", new Vector2(BayWidth, storey), 128, 128, (x, y) =>
        {
            var plinth = new Color(0.40f, 0.42f, 0.43f);
            var frame = new Color(0.30f, 0.32f, 0.34f);
            var fascia = new Color(0.86f, 0.86f, 0.84f);
            var glass = new Color(0.30f, 0.42f, 0.48f);
            var warm = new Color(0.62f, 0.58f, 0.50f);
            if (y < 7) return plinth;
            if (y >= 104) return y < 107 ? frame : fascia;
            if (x < 3 || x > 124 || (x >= 62 && x <= 64)) return frame;
            if (y < 9 || (y >= 98 && y <= 101)) return frame;
            if (y > 101) return Color.Lerp(glass, Color.white, 0.25f);
            // Glass with a hint of the warm-lit dining hall in its lower half.
            float t = (y - 9) / 89f;
            var c = Color.Lerp(Color.Lerp(warm, glass, 0.55f), glass, t);
            if (Mathf.Repeat(x - y * 0.6f, 70f) < 7f) c = Color.Lerp(c, Color.white, 0.25f);
            return c;
        });

        /// <summary>Dark grey facing brick (0.4 x 0.2 m stretcher bond, light mortar), tile 1.6 x 1.6 m.</summary>
        public static Material Brick() => Mat("M_Canteen_Brick", "T_Canteen_Brick", new Vector2(1.6f, 1.6f), 128, 128, (x, y) =>
        {
            var mortar = new Color(0.62f, 0.63f, 0.63f);
            int row = y / 16;
            int bx = x + (row % 2 == 1 ? 16 : 0);
            if (y % 16 == 0 || bx % 32 == 0) return mortar;
            int brick = (bx / 32) * 31 + row * 17;
            float n = Hash(brick) * 0.10f - 0.05f;
            float g = 0.37f + n;
            return new Color(g, g + 0.01f, g + 0.025f);
        });

        /// <summary>Light terrazzo floor tile, 0.8 m with grout line and speckles.</summary>
        public static Material FloorTile(Vector2 area) => Mat("M_Canteen_FloorTile", "T_Canteen_FloorTile", new Vector2(0.8f, 0.8f), 64, 64, (x, y) =>
        {
            var baseC = new Color(0.86f, 0.83f, 0.77f);
            if (x == 0 || y == 0) return new Color(0.72f, 0.70f, 0.66f);
            float h = Hash(x * 73 + y * 151);
            if (h > 0.93f) return new Color(0.55f, 0.53f, 0.50f);
            if (h < 0.05f) return new Color(0.96f, 0.95f, 0.92f);
            return baseC;
        }, area);

        static float Hash(int n)
        {
            unchecked
            {
                uint h = (uint)n * 2654435761u;
                h ^= h >> 15; h *= 2246822519u; h ^= h >> 13;
                return (h & 0xFFFF) / 65535f;
            }
        }

        /// <param name="tileMetres">Size of one texture tile in metres.</param>
        /// <param name="area">For cube faces (0..1 UVs): the face size, so the tile still measures tileMetres.</param>
        static Material Mat(string matName, string texName, Vector2 tileMetres, int w, int h, System.Func<int, int, Color> paint, Vector2 area = default)
        {
            var mat = GreyboxKit.LoadOrCreateMaterial(matName, Color.white);
            var tex = Texture($"{Dir}/{texName}.png", w, h, paint);
            var scale = area == default
                ? new Vector2(1f / tileMetres.x, 1f / tileMetres.y)
                : new Vector2(area.x / tileMetres.x, area.y / tileMetres.y);
            if (mat.mainTexture != tex || mat.mainTextureScale != scale)
            {
                mat.mainTexture = tex;
                mat.mainTextureScale = scale;
                EditorUtility.SetDirty(mat);
            }
            return mat;
        }

        static Texture2D Texture(string path, int w, int h, System.Func<int, int, Color> paint)
        {
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (tex != null) return tex;
            var t = new Texture2D(w, h, TextureFormat.RGB24, false);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    t.SetPixel(x, y, paint(x, y));
            t.Apply();
            GreyboxKit.EnsureFolder(Dir);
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
