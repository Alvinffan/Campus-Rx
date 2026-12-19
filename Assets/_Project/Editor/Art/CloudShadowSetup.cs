using System.IO;
using CampusRx.Core;
using UnityEditor;
using UnityEngine;

namespace CampusRx.Editor.Art
{
    /// <summary>
    /// Cloud-shadow cookie: a tiling 256² fBm of periodic value noise, thresholded into soft cloud patches (lit = 1,
    /// under a cloud = <see cref="ShadeFloor"/>). Saved as Art/Textures/T_CloudShadow.png (Cookie import) and put on the
    /// sun with <see cref="CloudShadows"/>. Menu: Campus Rx/Art/Rebuild Cloud Shadows.
    /// </summary>
    public static class CloudShadowSetup
    {
        const string TexturePath = GreyboxKit.Root + "/Art/Textures/T_CloudShadow.png";
        const int Size = 256;
        const float ShadeFloor = 0.62f;
        const float Coverage = 0.48f;   // noise value where clouds start
        const float Softness = 0.14f;

        [MenuItem("Campus Rx/Art/Rebuild Cloud Shadows")]
        public static void Rebuild()
        {
            if (File.Exists(TexturePath)) AssetDatabase.DeleteAsset(TexturePath);
            Setup();
        }

        /// <summary>Called when the campus is built: make the cookie if missing and wire it to the sun.</summary>
        public static void Setup()
        {
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath) ?? Create();
            var sun = RenderSettings.sun;
            if (sun == null) { Debug.LogWarning("[Campus Rx] Cloud shadows: no sun."); return; }
            var cs = sun.GetComponent<CloudShadows>() ?? sun.gameObject.AddComponent<CloudShadows>();
            cs.Configure(Object.FindAnyObjectByType<DayLighting>(), tex);
            EditorUtility.SetDirty(cs);
            // Also on the sun in the editor, so scene views / screenshots show the clouds.
            sun.cookie = tex;
            var data = sun.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalLightData>() ?? sun.gameObject.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalLightData>();
            data.lightCookieSize = new Vector2(420f, 420f);
            EditorUtility.SetDirty(sun);
            EditorUtility.SetDirty(data);
        }

        static Texture2D Create()
        {
            var t = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
            var px = new Color[Size * Size];
            var rnd = new System.Random(1234);
            var lattice = new float[64 * 64];
            for (int i = 0; i < lattice.Length; i++) lattice[i] = (float)rnd.NextDouble();
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    float u = x / (float)Size, v = y / (float)Size;
                    float n = 0f, amp = 0.5f, norm = 0f;
                    for (int o = 0, period = 4; o < 5; o++, period *= 2, amp *= 0.5f)
                    {
                        n += amp * Periodic(lattice, u * period, v * period, period);
                        norm += amp;
                    }
                    n /= norm;
                    float cloud = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(Coverage - Softness, Coverage + Softness, n));
                    float lit = Mathf.Lerp(1f, ShadeFloor, cloud);
                    px[y * Size + x] = new Color(lit, lit, lit, lit);
                }
            t.SetPixels(px);
            t.Apply();
            GreyboxKit.EnsureFolder(Path.GetDirectoryName(TexturePath).Replace('\\', '/'));
            File.WriteAllBytes(TexturePath, t.EncodeToPNG());
            Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(TexturePath, ImportAssetOptions.ForceUpdate);
            if (AssetImporter.GetAtPath(TexturePath) is TextureImporter imp)
            {
                imp.textureType = TextureImporterType.Cookie;
                imp.wrapMode = TextureWrapMode.Repeat;
                imp.sRGBTexture = false;
                imp.mipmapEnabled = true;
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath);
        }

        /// <summary>Value noise that repeats every <paramref name="period"/> cells (smooth-step interpolated).</summary>
        static float Periodic(float[] lattice, float x, float y, int period)
        {
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0;
            fx = fx * fx * (3f - 2f * fx); fy = fy * fy * (3f - 2f * fy);
            float L(int ix, int iy) => lattice[((iy % period + period) % period) * 64 + ((ix % period + period) % period)];
            float a = Mathf.Lerp(L(x0, y0), L(x0 + 1, y0), fx);
            float b = Mathf.Lerp(L(x0, y0 + 1), L(x0 + 1, y0 + 1), fx);
            return Mathf.Lerp(a, b, fy);
        }
    }
}
