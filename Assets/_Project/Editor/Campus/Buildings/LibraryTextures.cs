using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace CampusRx.Editor.Campus
{
    /// <summary>
    /// Procedural textures for the library and museum (Art/Textures/T_Lib_*.png), painted in their true colours;
    /// the materials stay white so the texture carries the colour. Same approach as FacadeTextures (metre UVs).
    /// Bump the file name version when the painting changes (existing files are not regenerated).
    /// </summary>
    internal static class LibraryTextures
    {
        const string Dir = GreyboxKit.Root + "/Art/Textures/";

        static Color Hex(string h) => ColorUtility.TryParseHtmlString(h, out var c) ? c : Color.magenta;

        /// <summary>Light grey stone cladding: 1.6 m x 0.8 m panels with fine joints.</summary>
        public static Material Stone(string name, string hex)
        {
            var baseC = Hex(hex);
            var joint = baseC * 0.9f; joint.a = 1f;
            return Make(name, $"T_Lib_Stone_{hex.TrimStart('#')}_v1", new Vector2(1.6f, 0.8f), 0.15f, (x, y) =>
            {
                if (y == 0 || x == 0) return joint;
                float noise = Mathf.PerlinNoise(x * 0.21f, y * 0.37f) * 0.03f - 0.015f;
                return new Color(baseC.r + noise, baseC.g + noise, baseC.b + noise);
            });
        }

        /// <summary>Glass with mullions: one pane 1.6 m wide x 2 m tall, a gentle vertical sheen.</summary>
        public static Material Glass(string name, string hex, string mullionHex, float smooth)
        {
            var g = Hex(hex);
            var m = Hex(mullionHex);
            return Make(name, $"T_Lib_Glass_{hex.TrimStart('#')}_v1", new Vector2(1.6f, 2.0f), smooth, (x, y) =>
            {
                if (x <= 1 || y <= 1) return m;
                float s = Mathf.Lerp(0.92f, 1.12f, y / 63f);
                if ((x + y) % 64 < 7) s += 0.08f;
                return new Color(Mathf.Clamp01(g.r * s), Mathf.Clamp01(g.g * s), Mathf.Clamp01(g.b * s));
            });
        }

        /// <summary>Plaza paving: 1.2 m square slabs.</summary>
        public static Material Paving(string name, string hex)
        {
            var p = Hex(hex);
            var j = p * 0.86f; j.a = 1f;
            return Make(name, $"T_Lib_Paving_{hex.TrimStart('#')}_v1", new Vector2(1.2f, 1.2f), 0.1f, (x, y) =>
            {
                if (x == 0 || y == 0) return j;
                float noise = Mathf.PerlinNoise(x * 0.13f + 3f, y * 0.11f) * 0.05f - 0.025f;
                return new Color(p.r + noise, p.g + noise, p.b + noise);
            });
        }

        /// <summary>Rows of book spines, one shelf level (1 m wide x 0.4 m tall) per tile: board shadow at the bottom,
        /// spines of random width, height and colour, dark shelf back above them.</summary>
        public static Material Books(string name)
        {
            var palette = new[] { "#8E3B32", "#2F5D7C", "#3D6B47", "#C9A54A", "#6B4E8A", "#D8D2C2", "#A6603A", "#2E3440", "#B7453F", "#4F7F8F" }
                .Select(Hex).ToArray();
            var back = Hex("#3A2D24");
            var board = Hex("#6E5440");
            // Precompute the spines across the 64 px: width 2-4 px, height 70-95 % of the level.
            var spineColor = new Color[64];
            var spineTop = new int[64];
            var rng = new System.Random(77);
            for (int x = 0; x < 64;)
            {
                int w = rng.Next(2, 5);
                var c = palette[rng.Next(palette.Length)];
                int top = 4 + (int)(52 * (0.7f + 0.25f * (float)rng.NextDouble()));
                for (int i = 0; i < w && x < 64; i++, x++)
                {
                    float edge = i == 0 ? 0.78f : 1f; // a dark line between books
                    spineColor[x] = new Color(c.r * edge, c.g * edge, c.b * edge);
                    spineTop[x] = top;
                }
            }
            return Make(name, "T_Lib_Books_v1", new Vector2(1.0f, 0.4f), 0.05f, (x, y) =>
            {
                if (y < 4) return board;
                if (y >= spineTop[x]) return back;
                var c = spineColor[x];
                if (y > spineTop[x] - 6 && y < spineTop[x] - 3) c *= 1.25f; // label band near the top
                c.a = 1f;
                return c;
            });
        }

        /// <summary>Low-pile carpet tiles (0.5 m) in a muted blue grey.</summary>
        public static Material Carpet(string name, string hex)
        {
            var c = Hex(hex);
            return Make(name, $"T_Lib_Carpet_{hex.TrimStart('#')}_v1", new Vector2(1.0f, 1.0f), 0.02f, (x, y) =>
            {
                float n = Mathf.PerlinNoise(x * 0.9f, y * 0.9f) * 0.06f - 0.03f;
                float seam = (x % 32 == 0 || y % 32 == 0) ? -0.04f : 0f;
                return new Color(c.r + n + seam, c.g + n + seam, c.b + n + seam);
            });
        }

        /// <summary>Light oak: planks 0.2 m wide with grain, for desks and shelves.</summary>
        public static Material Wood(string name, string hex)
        {
            var c = Hex(hex);
            return Make(name, $"T_Lib_Wood_{hex.TrimStart('#')}_v1", new Vector2(1.2f, 1.2f), 0.25f, (x, y) =>
            {
                float grain = Mathf.Sin(x * 0.9f + Mathf.PerlinNoise(x * 0.05f, y * 0.3f) * 6f) * 0.03f;
                float plank = (y % 11 == 0) ? -0.06f : 0f;
                return new Color(c.r + grain + plank, c.g + grain * 0.8f + plank, c.b + grain * 0.5f + plank);
            });
        }

        static Material Make(string matName, string texName, Vector2 tileMetres, float smooth, Func<int, int, Color> paint)
        {
            var mat = GreyboxKit.LoadOrCreateMaterial(matName, Color.white);
            var tex = Texture(Dir + texName + ".png", paint);
            var scale = new Vector2(1f / tileMetres.x, 1f / tileMetres.y);
            if (mat.mainTexture != tex || mat.mainTextureScale != scale || !Mathf.Approximately(mat.GetFloat("_Smoothness"), smooth))
            {
                mat.mainTexture = tex;
                mat.mainTextureScale = scale;
                mat.SetFloat("_Smoothness", smooth);
                EditorUtility.SetDirty(mat);
            }
            return mat;
        }

        static Texture2D Texture(string path, Func<int, int, Color> paint)
        {
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (tex != null) return tex;
            const int n = 64;
            var t = new Texture2D(n, n, TextureFormat.RGB24, false);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                    t.SetPixel(x, y, paint(x, y));
            t.Apply();
            GreyboxKit.EnsureFolder(Path.GetDirectoryName(path).Replace('\\', '/'));
            File.WriteAllBytes(path, t.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(t);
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
