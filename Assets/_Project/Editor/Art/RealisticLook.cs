using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace CampusRx.Editor.Art
{
    /// <summary>
    /// Camera look for the realistic campus (2026-12-19): filmic ACES tonemapping, a little more contrast, warm white
    /// balance, soft bloom, stronger SSAO and longer shadows. Values in <see cref="RealisticLookSettings"/>
    /// (Data/Art/RealisticLook.asset). Runs on every campus build; menu: Campus Rx → Art → Apply Realistic Look.
    /// </summary>
    internal static class RealisticLook
    {
        const string SettingsPath = GreyboxKit.Root + "/Data/Art/RealisticLook.asset";
        const string RendererPath = "Assets/Settings/PC_Renderer.asset";
        const string PipelinePath = "Assets/Settings/PC_RPAsset.asset";

        public static RealisticLookSettings Settings => GreyboxKit.LoadOrCreate<RealisticLookSettings>(SettingsPath);

        [MenuItem("Campus Rx/Art/Apply Realistic Look")]
        public static void Apply()
        {
            var s = GreyboxKit.LoadOrCreate<RealisticLookSettings>(SettingsPath);
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(GreyboxKit.VolumeProfilePath);
            if (profile != null)
            {
                Get<Tonemapping>(profile).mode.Override(s.aces ? TonemappingMode.ACES : TonemappingMode.Neutral);
                var color = Get<ColorAdjustments>(profile);
                color.postExposure.Override(s.postExposure);
                color.contrast.Override(s.contrast);
                color.saturation.Override(s.saturation);
                var wb = Get<WhiteBalance>(profile);
                wb.temperature.Override(s.temperature);
                wb.tint.Override(s.tint);
                var bloom = Get<Bloom>(profile);
                bloom.intensity.Override(s.bloomIntensity);
                bloom.threshold.Override(s.bloomThreshold);
                bloom.scatter.Override(s.bloomScatter);
                Get<Vignette>(profile).intensity.Override(s.vignette);
                var smh = Get<ShadowsMidtonesHighlights>(profile);
                // The trackballs are multipliers around (1,1,1); the settings hold small offsets from neutral.
                smh.shadows.Override(new Vector4(1f + s.shadowTint.r, 1f + s.shadowTint.g, 1f + s.shadowTint.b, 0f));
                smh.highlights.Override(new Vector4(1f + s.highlightTint.r, 1f + s.highlightTint.g, 1f + s.highlightTint.b, 0f));
                EditorUtility.SetDirty(profile);
            }
            else Debug.LogWarning("[Campus Rx] RealisticLook: no volume profile at " + GreyboxKit.VolumeProfilePath);

            var renderer = AssetDatabase.LoadAssetAtPath<ScriptableRendererData>(RendererPath);
            if (renderer != null)
                foreach (var f in renderer.rendererFeatures)
                {
                    if (f == null || f.GetType().Name != "ScreenSpaceAmbientOcclusion") continue;
                    var so = new SerializedObject(f);
                    so.FindProperty("m_Settings.Intensity").floatValue = s.aoIntensity;
                    so.FindProperty("m_Settings.Radius").floatValue = s.aoRadius;
                    so.FindProperty("m_Settings.DirectLightingStrength").floatValue = s.aoDirectLighting;
                    so.FindProperty("m_Settings.Falloff").floatValue = s.aoFalloff;
                    so.ApplyModifiedPropertiesWithoutUndo();
                    f.SetActive(true);
                    EditorUtility.SetDirty(f);
                }

            var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PipelinePath);
            if (pipeline != null)
            {
                pipeline.shadowDistance = s.shadowDistance;
                pipeline.shadowCascadeCount = 4;
                EditorUtility.SetDirty(pipeline);
            }
            int detailed = SurfaceDetail.ApplyMaterials(s).Count;
            if (s.glossRules != null)
                foreach (var g in s.glossRules)
                {
                    var mat = g == null ? null : AssetDatabase.LoadAssetAtPath<Material>($"{GreyboxKit.MaterialsDir}/{g.material}.mat");
                    if (mat == null || !mat.HasProperty("_Smoothness")) continue;
                    mat.SetFloat("_Smoothness", g.smoothness);
                    EditorUtility.SetDirty(mat);
                }
            AssetDatabase.SaveAssets();
            Debug.Log($"[Campus Rx] Realistic look applied ({detailed} materials with wall detail).");
        }

        static T Get<T>(VolumeProfile profile) where T : VolumeComponent
        {
            if (profile.TryGet<T>(out var c)) { c.active = true; return c; }
            c = profile.Add<T>(true);
            c.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
            AssetDatabase.AddObjectToAsset(c, profile);
            return c;
        }
    }
}
