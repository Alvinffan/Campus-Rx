using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace CampusRx.Editor.Art
{
    /// <summary>
    /// Environment reflection for glass, water-ish and glossy surfaces: a small cubemap painted from the game's noon
    /// sky gradient (zenith / horizon, a soft sun glow, darker ground below the horizon), used as the scene's custom
    /// reflection. The scene has no baked lighting, so the default skybox reflection was flat grey; DayLighting
    /// scales <c>RenderSettings.reflectionIntensity</c> with the time of day.
    /// </summary>
    internal static class SkyReflection
    {
        const string CubemapPath = GreyboxKit.Root + "/Art/Textures/T_SkyReflection.cubemap";
        const int Size = 64;

        [MenuItem("Campus Rx/Art/Rebuild Sky Reflection")]
        public static void BuildMenu() => Build();

        public static Cubemap Build()
        {
            var day = GreyboxKit.LoadOrCreate<CampusRx.Core.DayLightingConfig>(GreyboxKit.Root + "/Data/Core/DayLightingConfig.asset");
            const float t = 12f / 24f;
            Color zenith = day.skyZenith.Evaluate(t).linear, horizon = day.skyHorizon.Evaluate(t).linear;
            Color ground = day.ambientGround.Evaluate(t).linear * 0.55f;
            Color sunTint = day.sunColor.Evaluate(t).linear;
            // Direction towards the sun (the light points along its forward; the sky glow is opposite).
            Vector3 toSun = -(Quaternion.Euler(day.sunPitch.Evaluate(12f), day.sunYawAtNoon, 0f) * Vector3.forward);

            var cube = AssetDatabase.LoadAssetAtPath<Cubemap>(CubemapPath);
            bool fresh = cube == null || cube.width != Size;
            if (fresh) cube = new Cubemap(Size, TextureFormat.RGBAHalf, true) { name = "T_SkyReflection" };
            var pixels = new Color[Size * Size];
            for (int f = 0; f < 6; f++)
            {
                var face = (CubemapFace)f;
                for (int y = 0; y < Size; y++)
                    for (int x = 0; x < Size; x++)
                    {
                        float u = (x + 0.5f) / Size * 2f - 1f, v = (y + 0.5f) / Size * 2f - 1f;
                        Vector3 d = Direction(face, u, -v).normalized;
                        Color c;
                        if (d.y >= 0f)
                        {
                            float k = Mathf.Pow(d.y, 0.45f);
                            c = Color.Lerp(horizon, zenith, k);
                            float sun = Mathf.Max(0f, Vector3.Dot(d, toSun));
                            c += sunTint * (Mathf.Pow(sun, 24f) * 1.5f + Mathf.Pow(sun, 4f) * 0.15f);
                        }
                        else
                            c = Color.Lerp(horizon * 0.8f, ground, Mathf.Clamp01(-d.y * 4f));
                        c.a = 1f;
                        pixels[y * Size + x] = c;
                    }
                cube.SetPixels(pixels, face);
            }
            cube.Apply(true);
            if (fresh)
            {
                GreyboxKit.EnsureFolder(GreyboxKit.Root + "/Art/Textures");
                AssetDatabase.CreateAsset(cube, CubemapPath);
            }
            else EditorUtility.SetDirty(cube);
            AssetDatabase.SaveAssets();
            Apply(cube);
            return cube;
        }

        public static void Apply(Cubemap cube)
        {
            if (cube == null) return;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            RenderSettings.customReflectionTexture = cube;
            RenderSettings.reflectionIntensity = 1f;
        }

        static Vector3 Direction(CubemapFace face, float u, float v)
        {
            switch (face)
            {
                case CubemapFace.PositiveX: return new Vector3(1f, v, -u);
                case CubemapFace.NegativeX: return new Vector3(-1f, v, u);
                case CubemapFace.PositiveY: return new Vector3(u, 1f, -v);
                case CubemapFace.NegativeY: return new Vector3(u, -1f, v);
                case CubemapFace.PositiveZ: return new Vector3(u, v, 1f);
                default: return new Vector3(-u, v, -1f);
            }
        }
    }
}
