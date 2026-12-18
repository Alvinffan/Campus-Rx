using System;
using System.IO;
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
