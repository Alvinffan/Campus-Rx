using UnityEngine;
using UnityEngine.Rendering;

namespace CampusRx.Core
{
    /// <summary>
    /// Builds the ambient light probe (spherical harmonics) for a sky / equator / ground gradient. Setting
    /// RenderSettings' trilight colours alone does not refresh the probe URP shades with (there is no baked
    /// lighting), which left every shadow pitch black; <see cref="DayLighting"/> and the campus builder set
    /// <c>RenderSettings.ambientProbe</c> from this instead. No allocation after the first call.
    /// </summary>
    public static class TrilightProbe
    {
        static bool ready;
        static SphericalHarmonicsL2 ambientBasis, upBasis, downBasis;
        static float eUp, eDown, eSide; // up-light seen from up / down / the horizon

        public static SphericalHarmonicsL2 Build(Color sky, Color equator, Color ground)
        {
            if (!ready) Init();
            var sh = new SphericalHarmonicsL2();
            float denomS = eUp + eDown - 2f * eSide;
            float denomD = eUp - eDown;
            for (int c = 0; c < 3; c++)
            {
                float s = sky[c], e = equator[c], g = ground[c];
                // Solve a + cu*eUp + cd*eDown = sky, a + cu*eDown + cd*eUp = ground, a + (cu+cd)*eSide = equator.
                float sum = Mathf.Abs(denomS) > 1e-4f ? (s + g - 2f * e) / denomS : 0f;
                float diff = Mathf.Abs(denomD) > 1e-4f ? (s - g) / denomD : 0f;
                float a = e - sum * eSide;
                float cu = (sum + diff) * 0.5f, cd = (sum - diff) * 0.5f;
                for (int k = 0; k < 9; k++)
                    sh[c, k] = a * ambientBasis[0, k] + cu * upBasis[0, k] + cd * downBasis[0, k];
            }
            return sh;
        }

        /// <summary>Builds the probe and applies it (and the trilight colours, for the editor's Lighting window).</summary>
        public static void Apply(Color sky, Color equator, Color ground)
        {
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = sky;
            RenderSettings.ambientEquatorColor = equator;
            RenderSettings.ambientGroundColor = ground;
            RenderSettings.ambientProbe = Build(sky, equator, ground);
        }

        static void Init()
        {
            ambientBasis = new SphericalHarmonicsL2();
            ambientBasis.AddAmbientLight(Color.white);
            upBasis = new SphericalHarmonicsL2();
            upBasis.AddDirectionalLight(Vector3.up, Color.white, 1f);
            downBasis = new SphericalHarmonicsL2();
            downBasis.AddDirectionalLight(Vector3.down, Color.white, 1f);
            // Normalise the ambient basis so it evaluates to exactly 1 everywhere.
            var dirs = new[] { Vector3.up, Vector3.down, Vector3.right };
            var res = new Color[3];
            ambientBasis.Evaluate(dirs, res);
            if (res[0].r > 1e-4f) ambientBasis *= 1f / res[0].r;
            upBasis.Evaluate(dirs, res);
            eUp = res[0].r; eDown = res[1].r; eSide = res[2].r;
            ready = true;
        }
    }
}
