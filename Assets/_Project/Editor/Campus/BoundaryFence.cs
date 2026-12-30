using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace CampusRx.Editor.Campus
{
    /// <summary>
    /// The look of the campus boundary (as in Reference/校门口.png): a low granite plinth, granite piers every few
    /// metres and see-through black iron railings between them (an alpha-cut texture painted here), so the street,
    /// the metro and the towers outside show through. The invisible collider walls are built separately.
    /// </summary>
    internal static class BoundaryFence
    {
        const string TexPath = GreyboxKit.Root + "/Art/Textures/T_IronFence.png";
        const string MatPath = GreyboxKit.Root + "/Art/Materials/M_IronFence.mat";
        const float Plinth = 0.5f, PierStep = 3.2f, PierSize = 0.42f, Chunk = 80f;

        public static void Build(Transform root, List<(Vector2 a, Vector2 b)> pieces, float height, List<Mesh> meshes)
        {
            var stone = GreyboxKit.LoadOrCreateMaterial("M_Fence_Stone", new Color(0.70f, 0.69f, 0.66f));
            var iron = IronMaterial();
            // Chunked so far-away pieces cull.
            var stoneChunks = new Dictionary<Vector2Int, MeshBuilder>();
            var ironChunks = new Dictionary<Vector2Int, MeshBuilder>();
            MeshBuilder Get(Dictionary<Vector2Int, MeshBuilder> d, Vector2 p)
            {
                var k = new Vector2Int(Mathf.FloorToInt(p.x / Chunk), Mathf.FloorToInt(p.y / Chunk));
                if (!d.TryGetValue(k, out var mb)) d[k] = mb = new MeshBuilder();
                return mb;
            }
            float top = height;
            foreach (var (a, b) in pieces)
            {
                float len = Vector2.Distance(a, b);
                if (len < 0.3f) continue;
                var dir = (b - a) / len;
                var rot = Quaternion.LookRotation(new Vector3(dir.x, 0f, dir.y));
                int bays = Mathf.Max(1, Mathf.RoundToInt(len / PierStep));
                float step = len / bays;
                for (int i = 0; i < bays; i++)
                {
                    Vector2 p0 = a + dir * (i * step), p1 = a + dir * ((i + 1) * step), mid = (p0 + p1) * 0.5f;
                    var s = Get(stoneChunks, mid);
                    s.AddOrientedBox(new Vector3(mid.x, Plinth * 0.5f, mid.y), new Vector3(0.36f, Plinth, step), rot);
                    s.AddOrientedBox(new Vector3(p0.x, top * 0.5f, p0.y), new Vector3(PierSize, top, PierSize), rot);
                    s.AddOrientedBox(new Vector3(p0.x, top + 0.06f, p0.y), new Vector3(PierSize + 0.1f, 0.12f, PierSize + 0.1f), rot);
                    // Railing panel between the piers, both faces (alpha-cut texture, 1 u per metre).
                    float inset = PierSize * 0.5f;
                    Vector2 r0 = p0 + dir * inset, r1 = p1 - dir * inset;
                    float w = Vector2.Distance(r0, r1);
                    if (w < 0.1f) continue;
                    var n = new Vector3(-dir.y, 0f, dir.x);
                    Vector3 A = new Vector3(r0.x, Plinth, r0.y), B = new Vector3(r1.x, Plinth, r1.y);
                    Vector3 up = Vector3.up * (top - 0.1f - Plinth);
                    var f = Get(ironChunks, mid);
                    f.AddQuadUV(A, B, B + up, A + up, n, new Vector2(0f, 0f), new Vector2(w, 0f), new Vector2(w, 1f), new Vector2(0f, 1f));
                    f.AddQuadUV(B, A, A + up, B + up, -n, new Vector2(w, 0f), new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(w, 1f));
                }
                var e = Get(stoneChunks, b);
                e.AddOrientedBox(new Vector3(b.x, top * 0.5f, b.y), new Vector3(PierSize, top, PierSize), rot);
                e.AddOrientedBox(new Vector3(b.x, top + 0.06f, b.y), new Vector3(PierSize + 0.1f, 0.12f, PierSize + 0.1f), rot);
            }
            int k = 0;
            foreach (var kv in stoneChunks) Add(root, "FenceStone_" + k++, kv.Value, stone, meshes);
            k = 0;
            foreach (var kv in ironChunks) Add(root, "FenceIron_" + k++, kv.Value, iron, meshes);
        }

        static void Add(Transform root, string name, MeshBuilder mb, Material mat, List<Mesh> meshes)
        {
            var mesh = mb.ToMesh(name);
            if (mesh.vertexCount == 0) return;
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.On;
            go.isStatic = true;
            meshes.Add(mesh);
        }

        static Material IronMaterial()
        {
            var tex = IronTexture();
            var mat = GreyboxKit.LoadOrCreateMaterial("M_IronFence", new Color(0.13f, 0.14f, 0.15f));
            mat.SetTexture("_BaseMap", tex);
            mat.SetFloat("_AlphaClip", 1f);
            mat.SetFloat("_Cutoff", 0.5f);
            mat.EnableKeyword("_ALPHATEST_ON");
            mat.SetFloat("_Metallic", 0.5f);
            mat.SetFloat("_Smoothness", 0.45f);
            mat.renderQueue = (int)RenderQueue.AlphaTest;
            mat.SetOverrideTag("RenderType", "TransparentCutout");
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>One metre of railing (u) by the panel height (v): bars every 12.5 cm, two rails, spear tips.</summary>
        static Texture2D IronTexture()
        {
            if (!File.Exists(TexPath))
            {
                const int W = 128, H = 128;
                var t = new Texture2D(W, H, TextureFormat.RGBA32, false);
                for (int y = 0; y < H; y++)
                    for (int x = 0; x < W; x++)
                    {
                        float u = (x + 0.5f) / W, v = (y + 0.5f) / H;
                        float bu = Mathf.Repeat(u * 8f, 1f);
                        bool bar = Mathf.Abs(bu - 0.5f) < 0.11f && v < 0.93f;
                        bool tip = v >= 0.93f && Mathf.Abs(bu - 0.5f) < 0.11f + (0.99f - v) * 1.4f && v < 0.99f;
                        bool rail = (v > 0.06f && v < 0.12f) || (v > 0.80f && v < 0.85f);
                        float a = bar || tip || rail ? 1f : 0f;
                        t.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                    }
                File.WriteAllBytes(TexPath, t.EncodeToPNG());
                Object.DestroyImmediate(t);
                AssetDatabase.ImportAsset(TexPath);
                var imp = (TextureImporter)AssetImporter.GetAtPath(TexPath);
                imp.alphaIsTransparency = true;
                imp.wrapModeU = TextureWrapMode.Repeat;
                imp.wrapModeV = TextureWrapMode.Clamp;
                imp.mipmapEnabled = true;
                imp.mipMapsPreserveCoverage = true;
                imp.alphaTestReferenceValue = 0.5f;
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(TexPath);
        }
    }
}
