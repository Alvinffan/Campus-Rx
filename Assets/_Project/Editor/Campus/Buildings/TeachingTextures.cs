using System.IO;
using UnityEditor;
using UnityEngine;

namespace CampusRx.Editor.Campus
{
    /// <summary>
    /// Generated textures for the teaching building (Reference/教学楼2.jpeg): dark grey-brown long brick with
    /// punched two-pane windows. One tile = one bay (BayWidth) x one storey (3.6 m); written once per domain
    /// reload into Art/Textures/T_Teach_*.png.
    /// </summary>
    internal static class TeachingTextures
    {
        public const float BayWidth = 3.6f;
        public const float Storey = 3.6f;
        const int Size = 256;
        static readonly System.Collections.Generic.HashSet<string> made = new System.Collections.Generic.HashSet<string>();

        static readonly Color BrickBase = new Color(0.40f, 0.37f, 0.35f);

        static float Hash(int x, int y)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263);
                h = (h ^ (h >> 13)) * 1274126177u;
                return ((h ^ (h >> 16)) & 0xffff) / 65535f;
            }
        }

        /// <summary>Long thin bricks (32 x 8 px), lighter mortar, per-brick tone variation.</summary>
        public static Color Brick(int x, int y)
        {
            int course = y / 8;
            int off = (course & 1) * 16;
            int bx = (x + off) / 32;
            bool mortar = y % 8 == 0 || (x + off) % 32 == 0;
            if (mortar) return new Color(0.50f, 0.48f, 0.45f);
            float v = (Hash(bx, course) - 0.5f) * 0.08f + (Hash(x, y) - 0.5f) * 0.025f;
            return new Color(BrickBase.r + v + 0.01f, BrickBase.g + v, BrickBase.b + v - 0.005f);
        }

        /// <summary>Brick with a window opening at 20–80 % of the bay, sill 0.9 m, head 2.9 m.</summary>
        public static Color Window(int x, int y)
        {
            int x0 = 51, x1 = 205, y0 = 64, y1 = 206;
            var frame = new Color(0.78f, 0.78f, 0.75f);
            if (y >= y0 - 5 && y < y0 && x >= x0 - 4 && x <= x1 + 4) return new Color(0.70f, 0.68f, 0.64f); // sill
            if (x < x0 || x > x1 || y < y0 || y > y1) return Brick(x, y);
            if (y > y1 - 10 || x < x0 + 6) return new Color(0.22f, 0.20f, 0.19f);                      // reveal shadow
            int fx0 = x0 + 6, fy1 = y1 - 10;
            if (x < fx0 + 5 || x > x1 - 5 || y < y0 + 5 || y > fy1 - 5) return frame;
            int mid = (fx0 + x1) / 2;
            if (Mathf.Abs(x - mid) <= 2) return frame;
            if (Mathf.Abs(y - (y0 + (fy1 - y0) * 3 / 4)) <= 2) return frame;
            float g = (y - y0) / (float)(fy1 - y0);
            var glass = Color.Lerp(new Color(0.18f, 0.23f, 0.27f), new Color(0.36f, 0.45f, 0.52f), g);
            if ((x - y + 400) % 90 < 14) glass = Color.Lerp(glass, Color.white, 0.18f);
            return glass;
        }

        public static Color FloorTile(int x, int y)
        {
            if (x % 64 == 0 || y % 64 == 0) return new Color(0.66f, 0.65f, 0.62f);
            float v = (Hash(x / 64, y / 64) - 0.5f) * 0.03f + (Hash(x, y) - 0.5f) * 0.015f;
            return new Color(0.84f + v, 0.83f + v, 0.80f + v);
        }

        public static Color Ceiling(int x, int y)
        {
            if (x % 64 <= 1 || y % 64 <= 1) return new Color(0.80f, 0.80f, 0.78f);
            float v = (Hash(x, y) - 0.5f) * 0.03f;
            return new Color(0.95f + v, 0.95f + v, 0.93f + v);
        }

        /// <summary>Material with a generated texture; <paramref name="tileMetres"/> metres per tile on a cube face of 1 m UV.</summary>
        public static Material Textured(string matName, string texName, System.Func<int, int, Color> paint, Vector2 scale)
        {
            var mat = GreyboxKit.LoadOrCreateMaterial(matName, Color.white);
            var tex = Texture(texName, paint);
            if (mat.mainTexture != tex || mat.mainTextureScale != scale)
            {
                mat.mainTexture = tex;
                mat.mainTextureScale = scale;
                EditorUtility.SetDirty(mat);
            }
            return mat;
        }

        static Texture2D Texture(string texName, System.Func<int, int, Color> paint)
        {
            string path = $"{GreyboxKit.Root}/Art/Textures/{texName}.png";
            var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (existing != null && made.Contains(path)) return existing;
            var t = new Texture2D(Size, Size, TextureFormat.RGB24, false);
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                    t.SetPixel(x, y, paint(x, y));
            t.Apply();
            GreyboxKit.EnsureFolder(Path.GetDirectoryName(path).Replace('\\', '/'));
            File.WriteAllBytes(path, t.EncodeToPNG());
            Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            if (AssetImporter.GetAtPath(path) is TextureImporter importer && importer.wrapMode != TextureWrapMode.Repeat)
            {
                importer.wrapMode = TextureWrapMode.Repeat;
                importer.mipmapEnabled = true;
                importer.SaveAndReimport();
            }
            made.Add(path);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
    }
}
