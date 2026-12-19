using UnityEngine;

namespace CampusRx.Editor.Campus
{
    /// <summary>Switches a leaf / grass card material to CampusRx/Foliage (wind sway) and sets its wind.</summary>
    internal static class FoliageShader
    {
        public const string ShaderName = "CampusRx/Foliage";

        /// <param name="uvWeight">1 = only the top of the card bends (grass), 0 = the whole card moves (leaf clusters).</param>
        public static void Apply(Material mat, float uvWeight, float sway, float flutter)
        {
            var shader = Shader.Find(ShaderName);
            if (shader == null) { Debug.LogWarning($"[Campus Rx] {ShaderName} not found; foliage stays on URP Lit."); return; }
            if (mat.shader != shader) mat.shader = shader;
            mat.SetFloat("_UVWeight", uvWeight);
            mat.SetFloat("_WindStrength", sway);
            mat.SetFloat("_Flutter", flutter);
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
        }
    }
}
