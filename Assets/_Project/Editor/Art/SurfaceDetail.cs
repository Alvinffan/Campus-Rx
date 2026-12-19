using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace CampusRx.Editor.Art
{
    /// <summary>
    /// Fine plaster / concrete grain on building walls: a URP Lit detail layer (CC0 ambientCG textures in
    /// Art/Textures/Walls, see CREDITS.md) on top of each material's own colour or facade texture, plus metre-scale
    /// box-projected UVs on the meshes that use the untextured wall materials so the grain keeps a real-world size.
    /// Which materials get which grain is <see cref="RealisticLookSettings.detailRules"/>.
    /// </summary>
    internal static class SurfaceDetail
    {
        public const string TextureDir = GreyboxKit.Root + "/Art/Textures/Walls";
        const string DefaultResources = "Library/unity default resources";

        /// <summary>Sets (or, when switched off, clears) the detail maps on every rule's material; returns them.</summary>
        public static HashSet<Material> ApplyMaterials(RealisticLookSettings s)
        {
            var result = new HashSet<Material>();
            if (s.detailRules == null) return result;
            foreach (var rule in s.detailRules)
            {
                if (rule == null || string.IsNullOrEmpty(rule.material)) continue;
                var mat = AssetDatabase.LoadAssetAtPath<Material>($"{GreyboxKit.MaterialsDir}/{rule.material}.mat");
                if (mat == null || !mat.HasProperty("_DetailAlbedoMap")) continue;
                Texture2D albedo = null, normal = null;
                if (s.surfaceDetail)
                {
                    albedo = LoadTexture($"{TextureDir}/T_{TextureName(rule.kind)}_Detail.png", false);
                    normal = LoadTexture($"{TextureDir}/T_{TextureName(rule.kind)}_Normal.jpg", true);
                    if (albedo == null) { Debug.LogWarning($"[Campus Rx] Missing {rule.kind} detail texture in {TextureDir}"); continue; }
                }
                mat.SetTexture("_DetailAlbedoMap", albedo);
                mat.SetTexture("_DetailNormalMap", normal);
                // URP samples the detail map at (base UV) x detail tiling, and base UV already includes the base map's
                // tiling (facades tile once per window bay): divide it out so one tile is tileMetres on any material.
                Vector2 baseScale = mat.mainTexture != null ? mat.mainTextureScale : Vector2.one;
                float t = 1f / Mathf.Max(0.1f, rule.tileMetres);
                mat.SetTextureScale("_DetailAlbedoMap", new Vector2(t / Mathf.Max(1e-4f, Mathf.Abs(baseScale.x)), t / Mathf.Max(1e-4f, Mathf.Abs(baseScale.y))));
                mat.SetFloat("_DetailAlbedoMapScale", 1f);
                mat.SetFloat("_DetailNormalMapScale", rule.normalStrength);
                bool on = albedo != null;
                if (on) mat.EnableKeyword("_DETAIL_MULX2"); else mat.DisableKeyword("_DETAIL_MULX2");
                mat.DisableKeyword("_DETAIL_SCALED");
                EditorUtility.SetDirty(mat);
                if (on) result.Add(mat);
            }
            // Materials taken out of the rules keep the maps they were given: clear those.
            foreach (var guid in AssetDatabase.FindAssets("t:Material", new[] { GreyboxKit.MaterialsDir }))
            {
                var mat = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
                if (mat == null || result.Contains(mat) || !mat.HasProperty("_DetailAlbedoMap")) continue;
                var tex = mat.GetTexture("_DetailAlbedoMap");
                if (tex == null || !AssetDatabase.GetAssetPath(tex).StartsWith(TextureDir)) continue;
                mat.SetTexture("_DetailAlbedoMap", null);
                mat.SetTexture("_DetailNormalMap", null);
                mat.DisableKeyword("_DETAIL_MULX2");
                EditorUtility.SetDirty(mat);
            }
            return result;
        }

        static string TextureName(RealisticLookSettings.DetailKind kind) =>
            kind == RealisticLookSettings.DetailKind.Concrete ? "Concrete034" : "Plaster001";

        static Texture2D LoadTexture(string path, bool normalMap)
        {
            if (AssetImporter.GetAtPath(path) is TextureImporter imp)
            {
                bool dirty = false;
                if (normalMap && imp.textureType != TextureImporterType.NormalMap) { imp.textureType = TextureImporterType.NormalMap; dirty = true; }
                // Detail albedo is a ×2 multiplier around mid grey: it must be read linearly (URP warns otherwise).
                if (!normalMap && imp.sRGBTexture) { imp.sRGBTexture = false; dirty = true; }
                if (imp.maxTextureSize != 1024) { imp.maxTextureSize = 1024; dirty = true; }
                if (dirty) imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>
        /// Gives every mesh under <paramref name="root"/> drawn with an untextured detail material metre UVs
        /// (projected along the face's main axis), and tangents for the detail normal map. Built-in cubes get a
        /// per-size copy (added to <paramref name="meshes"/> so it is saved with the campus meshes).
        /// </summary>
        public static int ApplyUVs(Transform root, HashSet<Material> mats, List<Mesh> meshes, Dictionary<(Mesh, Vector3Int), Mesh> cubeCache, HashSet<Mesh> done)
        {
            int count = 0;
            if (mats.Count == 0) return 0;
            var subs = new List<int>();
            foreach (var mr in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                var shared = mr.sharedMaterials;
                subs.Clear();
                bool textured = false;
                for (int i = 0; i < shared.Length; i++)
                    if (shared[i] != null && mats.Contains(shared[i]))
                    {
                        if (shared[i].mainTexture == null) subs.Add(i);
                        else textured = true;
                    }
                if (subs.Count == 0 && !textured) continue;
                if (!mr.TryGetComponent<MeshFilter>(out var mf) || mf.sharedMesh == null) continue;
                var mesh = mf.sharedMesh;
                Vector3 scale = mr.transform.lossyScale;
                if (AssetDatabase.GetAssetPath(mesh) == DefaultResources)
                {
                    if (subs.Count == 0 || shared.Length != 1) continue;
                    var key = (mesh, Vector3Int.RoundToInt(scale * 100f));
                    if (!cubeCache.TryGetValue(key, out var copy))
                    {
                        copy = Object.Instantiate(mesh);
                        copy.name = mesh.name + "_MetreUV";
                        Project(copy, null, scale);
                        meshes.Add(copy);
                        cubeCache[key] = copy;
                    }
                    mf.sharedMesh = copy;
                    count++;
                }
                else if (!AssetDatabase.Contains(mesh) && done.Add(mesh))
                {
                    if (subs.Count > 0) Project(mesh, subs, scale);
                    else if (mesh.normals.Length == mesh.vertexCount && mesh.uv.Length == mesh.vertexCount && mesh.tangents.Length != mesh.vertexCount)
                        mesh.RecalculateTangents();
                    count++;
                }
            }
            return count;
        }

        static void Project(Mesh mesh, List<int> subs, Vector3 scale)
        {
            var v = mesh.vertices;
            var n = mesh.normals;
            if (n.Length != v.Length) { mesh.RecalculateNormals(); n = mesh.normals; }
            var uv = new List<Vector2>(v.Length);
            mesh.GetUVs(0, uv);
            if (uv.Count != v.Length) { uv.Clear(); for (int i = 0; i < v.Length; i++) uv.Add(Vector2.zero); }
            void One(int i)
            {
                Vector3 p = Vector3.Scale(v[i], scale);
                Vector3 a = new Vector3(Mathf.Abs(n[i].x), Mathf.Abs(n[i].y), Mathf.Abs(n[i].z));
                uv[i] = a.x >= a.y && a.x >= a.z ? new Vector2(n[i].x >= 0f ? -p.z : p.z, p.y)
                    : a.y >= a.z ? new Vector2(p.x, p.z)
                    : new Vector2(n[i].z >= 0f ? p.x : -p.x, p.y);
            }
            if (subs == null)
                for (int i = 0; i < v.Length; i++) One(i);
            else
                foreach (int s in subs)
                {
                    if (s >= mesh.subMeshCount) continue;
                    foreach (int i in mesh.GetIndices(s)) One(i);
                }
            mesh.SetUVs(0, uv);
            mesh.RecalculateTangents();
        }
    }
}
