using System.Linq;
using CampusRx.Core;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace CampusRx.Editor.Art
{
    /// <summary>
    /// Wires <see cref="PlanarReflection"/> for the lakes (run by the campus builder after the water and lighting
    /// exist): puts every CampusRx/Water renderer on the built-in "Water" layer (the mirror camera skips it),
    /// and makes sure the PC URP asset has a second renderer without renderer features (no SSAO) for the mirror.
    /// </summary>
    static class ReflectionSetup
    {
        const string PipelinePath = "Assets/Settings/PC_RPAsset.asset";
        const string SourceRendererPath = "Assets/Settings/PC_Renderer.asset";
        const string MirrorRendererPath = "Assets/Settings/PC_Reflection_Renderer.asset";

        public static void Wire(Transform campusRoot)
        {
            var water = Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(r => r.sharedMaterial != null && r.sharedMaterial.shader != null && r.sharedMaterial.shader.name == "CampusRx/Water")
                .ToArray<Renderer>();
            if (water.Length == 0) { Debug.LogWarning("[Campus Rx] Reflections: no water renderers."); return; }
            int waterLayer = LayerMask.NameToLayer("Water");
            if (waterLayer < 0) waterLayer = 4;
            foreach (var w in water) w.gameObject.layer = waterLayer;
            float planeY = water.Max(w => w.bounds.max.y);

            int rendererIndex = EnsureMirrorRenderer();
            var lighting = Object.FindAnyObjectByType<DayLighting>();
            if (lighting == null) { Debug.LogWarning("[Campus Rx] Reflections: no DayLighting."); return; }
            var pr = lighting.GetComponent<PlanarReflection>();
            if (pr == null) pr = lighting.gameObject.AddComponent<PlanarReflection>();
            int ui = LayerMask.NameToLayer("UI");
            LayerMask mask = ~((1 << waterLayer) | (ui >= 0 ? 1 << ui : 0));
            pr.Configure(water, planeY, mask, rendererIndex);
            EditorUtility.SetDirty(pr);
            Debug.Log($"[Campus Rx] Reflections: {water.Length} water surfaces at y={planeY:0.00}, mirror renderer #{rendererIndex}.");
        }

        /// <summary>Index of the feature-less copy of PC_Renderer in the PC pipeline asset (created on first use).</summary>
        static int EnsureMirrorRenderer()
        {
            var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PipelinePath);
            if (pipeline == null) return -1;
            var mirror = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(MirrorRendererPath);
            if (mirror == null)
            {
                if (!AssetDatabase.CopyAsset(SourceRendererPath, MirrorRendererPath)) return -1;
                mirror = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(MirrorRendererPath);
                if (mirror == null) return -1;
                foreach (var f in mirror.rendererFeatures.ToList())
                    if (f != null) AssetDatabase.RemoveObjectFromAsset(f);
                var so = new SerializedObject(mirror);
                so.FindProperty("m_RendererFeatures").ClearArray();
                so.FindProperty("m_RendererFeatureMap").ClearArray();
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(mirror);
                AssetDatabase.SaveAssets();
            }
            var pso = new SerializedObject(pipeline);
            var list = pso.FindProperty("m_RendererDataList");
            for (int i = 0; i < list.arraySize; i++)
                if (list.GetArrayElementAtIndex(i).objectReferenceValue == mirror) return i;
            list.InsertArrayElementAtIndex(list.arraySize);
            list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = mirror;
            pso.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(pipeline);
            AssetDatabase.SaveAssets();
            return list.arraySize - 1;
        }
    }
}
