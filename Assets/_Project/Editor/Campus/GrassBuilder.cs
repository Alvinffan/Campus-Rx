using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace CampusRx.Editor.Campus
{
    /// <summary>
    /// Lawn grass tufts: small crossed alpha-cut cards (a code-painted blade texture, some with little white /
    /// yellow flowers) scattered in Perlin-noise patches over open ground, so lawns stop looking like flat paint.
    /// Merged into chunk meshes that a LODGroup culls beyond <see cref="OsmCampusConfig.grassCullDistance"/>.
    /// Every candidate is raycast: it must land on the Ground collider itself (not a building, plaza, step or
    /// bridge), off roads and outside non-lawn OSM areas. Numbers in OsmCampusConfig ("Lawn grass tufts").
    /// </summary>
    internal static class GrassBuilder
    {
        const string TexturePath = GreyboxKit.Root + "/Art/Textures/Grass/T_GrassTuft.png";
        const int TexH = 128, TexW = 256; // left half: grass, right half: grass with flowers

        public static int Build(Transform env, OsmCampusConfig config, List<Vector2> boundary,
            List<(List<Vector2> pts, float width)> roads, List<List<Vector2>> excludedAreas, List<Mesh> meshes)
        {
            if (!config.grassTufts) return 0;
            var ground = env.Find("Ground");
            var groundCollider = ground != null ? ground.GetComponent<Collider>() : null;
            if (groundCollider == null) { Debug.LogWarning("[Campus Rx] GrassBuilder: no Ground collider."); return 0; }
            var mat = Material();
            var root = new GameObject("Grass").transform;
            root.SetParent(env, false);

            // Road segments in a coarse spatial hash, for the "off the road" test.
            const float Cell = 16f;
            var roadHash = new Dictionary<Vector2Int, List<(Vector2 a, Vector2 b, float half)>>();
            foreach (var r in roads)
                for (int i = 1; i < r.pts.Count; i++)
                {
                    Vector2 a = r.pts[i - 1], b = r.pts[i];
                    float half = r.width * 0.5f + config.grassRoadMargin;
                    var min = Vector2.Min(a, b) - Vector2.one * half;
                    var max = Vector2.Max(a, b) + Vector2.one * half;
                    for (int x = Mathf.FloorToInt(min.x / Cell); x <= Mathf.FloorToInt(max.x / Cell); x++)
                        for (int y = Mathf.FloorToInt(min.y / Cell); y <= Mathf.FloorToInt(max.y / Cell); y++)
                        {
                            var key = new Vector2Int(x, y);
                            if (!roadHash.TryGetValue(key, out var list)) roadHash[key] = list = new List<(Vector2, Vector2, float)>();
                            list.Add((a, b, half));
                        }
                }

            var bmin = new Vector2(float.MaxValue, float.MaxValue);
            var bmax = new Vector2(float.MinValue, float.MinValue);
            foreach (var p in boundary) { bmin = Vector2.Min(bmin, p); bmax = Vector2.Max(bmax, p); }

            var rng = new System.Random(4242);
            var chunks = new Dictionary<Vector2Int, Chunk>();
            float step = config.grassSpacing;
            int count = 0;
            for (float x = bmin.x; x <= bmax.x; x += step)
                for (float z = bmin.y; z <= bmax.y; z += step)
                {
                    var p = new Vector2(x + (float)(rng.NextDouble() - 0.5) * step, z + (float)(rng.NextDouble() - 0.5) * step);
                    float n = Mathf.PerlinNoise(p.x * config.grassPatchScale + 31.7f, p.y * config.grassPatchScale + 11.3f);
                    double roll = rng.NextDouble(); // always drawn, so the layout does not shift when settings change
                    if (n < config.grassPatchThreshold) continue;
                    // Thin out towards the patch edges.
                    if (roll > Mathf.InverseLerp(config.grassPatchThreshold, config.grassPatchThreshold + 0.12f, n)) continue;
                    if (!PolygonUtil.Contains(boundary, p)) continue;
                    if (OnRoad(p, roadHash, Cell)) continue;
                    bool excluded = false;
                    foreach (var a in excludedAreas) if (PolygonUtil.Contains(a, p)) { excluded = true; break; }
                    if (excluded) continue;
                    if (!Physics.Raycast(new Vector3(p.x, 80f, p.y), Vector3.down, out var hit, 120f, ~0, QueryTriggerInteraction.Ignore)) continue;
                    if (hit.collider != groundCollider || hit.normal.y < 0.9f) continue;

                    var key = new Vector2Int(Mathf.FloorToInt(p.x / config.grassChunk), Mathf.FloorToInt(p.y / config.grassChunk));
                    if (!chunks.TryGetValue(key, out var chunk)) chunks[key] = chunk = new Chunk();
                    float h = Mathf.Lerp(config.grassHeight.x, config.grassHeight.y, (float)rng.NextDouble()) * Mathf.Lerp(0.8f, 1.15f, n);
                    float w = config.grassWidth * Mathf.Lerp(0.8f, 1.2f, (float)rng.NextDouble());
                    bool flowers = rng.NextDouble() < config.grassFlowerChance;
                    chunk.AddTuft(hit.point + Vector3.down * 0.02f, (float)rng.NextDouble() * 180f, w, h, flowers, rng.NextDouble() < 0.5);
                    count++;
                }

            float fovTan = Mathf.Tan(30f * Mathf.Deg2Rad); // the follow camera is ~60° vertical FOV
            foreach (var kv in chunks)
            {
                var mesh = kv.Value.ToMesh($"Grass_{kv.Key.x}_{kv.Key.y}");
                meshes.Add(mesh);
                var go = new GameObject($"Grass_{kv.Key.x}_{kv.Key.y}");
                go.transform.SetParent(root, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = true;
                go.isStatic = true;
                var lod = go.AddComponent<LODGroup>();
                float size = Mathf.Max(mesh.bounds.size.x, mesh.bounds.size.z);
                // Screen-relative height at the cull distance (LODGroup uses the bounds' largest side).
                float relative = Mathf.Clamp(size / (2f * config.grassCullDistance * fovTan), 0.005f, 0.99f);
                lod.SetLODs(new[] { new LOD(relative, new Renderer[] { mr }) });
                lod.size = size;
                lod.localReferencePoint = mesh.bounds.center;
                lod.fadeMode = LODFadeMode.None;
            }
            Debug.Log($"[Campus Rx] Grass: {count} tufts in {chunks.Count} chunks.");
            return count;
        }

        static bool OnRoad(Vector2 p, Dictionary<Vector2Int, List<(Vector2 a, Vector2 b, float half)>> hash, float cell)
        {
            if (!hash.TryGetValue(new Vector2Int(Mathf.FloorToInt(p.x / cell), Mathf.FloorToInt(p.y / cell)), out var list)) return false;
            foreach (var s in list)
            {
                Vector2 ab = s.b - s.a;
                float t = ab.sqrMagnitude > 1e-6f ? Mathf.Clamp01(Vector2.Dot(p - s.a, ab) / ab.sqrMagnitude) : 0f;
                if ((s.a + ab * t - p).sqrMagnitude < s.half * s.half) return true;
            }
            return false;
        }

        sealed class Chunk
        {
            readonly List<Vector3> verts = new List<Vector3>();
            readonly List<Vector3> normals = new List<Vector3>();
            readonly List<Vector2> uvs = new List<Vector2>();
            readonly List<int> tris = new List<int>();

            /// <summary>Two crossed cards; normals point up so the tuft lights like the lawn under it.</summary>
            public void AddTuft(Vector3 at, float yaw, float width, float height, bool flowers, bool flip)
            {
                float u0 = flowers ? 0.5f : 0f, u1 = u0 + 0.5f;
                if (flip) (u0, u1) = (u1, u0);
                for (int k = 0; k < 2; k++)
                {
                    var right = Quaternion.Euler(0f, yaw + k * 90f, 0f) * Vector3.right * (width * 0.5f);
                    // A slight lean so the tops are not a perfect fence.
                    var lean = Quaternion.Euler(0f, yaw + k * 90f, 0f) * Vector3.forward * (height * 0.12f);
                    int i = verts.Count;
                    verts.Add(at - right); verts.Add(at + right);
                    verts.Add(at + right + Vector3.up * height + lean); verts.Add(at - right + Vector3.up * height + lean);
                    for (int j = 0; j < 4; j++) normals.Add(Vector3.up);
                    uvs.Add(new Vector2(u0, 0f)); uvs.Add(new Vector2(u1, 0f)); uvs.Add(new Vector2(u1, 1f)); uvs.Add(new Vector2(u0, 1f));
                    tris.Add(i); tris.Add(i + 2); tris.Add(i + 1);
                    tris.Add(i); tris.Add(i + 3); tris.Add(i + 2);
                }
            }

            public Mesh ToMesh(string name)
            {
                var mesh = new Mesh { name = name, indexFormat = verts.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                mesh.SetVertices(verts);
                mesh.SetNormals(normals);
                mesh.SetUVs(0, uvs);
                mesh.SetTriangles(tris, 0);
                mesh.RecalculateBounds();
                return mesh;
            }
        }

        // ------------------------------------------------------------------ material / texture

        static Material Material()
        {
            var mat = GreyboxKit.LoadOrCreateMaterial("M_Grass_Tuft", Color.white);
            mat.SetTexture("_BaseMap", Texture());
            mat.SetTextureScale("_BaseMap", Vector2.one);
            mat.SetFloat("_AlphaClip", 1f);
            mat.SetFloat("_Cutoff", 0.45f);
            mat.EnableKeyword("_ALPHATEST_ON");
            mat.SetFloat("_Cull", 0f);
            mat.SetFloat("_Smoothness", 0.1f);
            mat.renderQueue = (int)RenderQueue.AlphaTest;
            mat.SetOverrideTag("RenderType", "TransparentCutout");
            mat.doubleSidedGI = true;
            FoliageShader.Apply(mat, 1f, 0.07f, 0.012f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Texture2D Texture()
        {
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath);
            if (tex != null) return tex;
            var px = new Color[TexW * TexH];
            for (int i = 0; i < px.Length; i++) px[i] = new Color(0.2f, 0.27f, 0.1f, 0f); // grass-coloured clear (no dark mip fringes)
            var rng = new System.Random(7);
            // Colours sit around the lawn photo (Grass004 × ScenePalette tint ≈ sRGB 76, 87, 34).
            var baseCol = new Color(0.18f, 0.24f, 0.08f);
            var tipCol = new Color(0.50f, 0.56f, 0.24f);
            for (int half = 0; half < 2; half++)
            {
                int x0 = half * TexH;
                for (int b = 0; b < 46; b++)
                {
                    float bx = x0 + 10 + (float)rng.NextDouble() * (TexH - 20);
                    float len = Mathf.Lerp(0.45f, 0.98f, (float)rng.NextDouble()) * (TexH - 2);
                    float bend = ((float)rng.NextDouble() - 0.5f) * 0.6f; // tip offset per height
                    float w = Mathf.Lerp(1.4f, 2.6f, (float)rng.NextDouble());
                    float shade = Mathf.Lerp(0.8f, 1.15f, (float)rng.NextDouble());
                    for (int y = 0; y < len; y++)
                    {
                        float t = y / len;
                        float cx = bx + bend * y * t;
                        float hw = w * (1f - t * 0.92f);
                        var c = Color.Lerp(baseCol, tipCol, Mathf.Pow(t, 0.8f)) * shade;
                        c.a = 1f;
                        for (int x = Mathf.FloorToInt(cx - hw); x <= Mathf.CeilToInt(cx + hw); x++)
                        {
                            if (x < x0 || x >= x0 + TexH) continue;
                            float cov = Mathf.Clamp01(hw + 0.5f - Mathf.Abs(x - cx));
                            int i = y * TexW + x;
                            if (cov > px[i].a) px[i] = new Color(c.r, c.g, c.b, cov);
                        }
                    }
                }
                if (half == 1)
                    for (int f = 0; f < 7; f++)
                    {
                        float fx = x0 + 16 + (float)rng.NextDouble() * (TexH - 32), fy = TexH * Mathf.Lerp(0.4f, 0.75f, (float)rng.NextDouble());
                        var petal = rng.NextDouble() < 0.6 ? new Color(0.95f, 0.95f, 0.9f) : new Color(0.98f, 0.85f, 0.25f);
                        for (int y = -5; y <= 5; y++)
                            for (int x = -5; x <= 5; x++)
                            {
                                float d = Mathf.Sqrt(x * x + y * y);
                                if (d > 4.5f) continue;
                                int ix = Mathf.RoundToInt(fx) + x, iy = Mathf.RoundToInt(fy) + y;
                                if (ix < x0 || ix >= x0 + TexH || iy < 0 || iy >= TexH) continue;
                                var c = d < 1.6f ? new Color(0.95f, 0.75f, 0.2f) : petal;
                                c.a = 1f;
                                px[iy * TexW + ix] = c;
                            }
                    }
            }
            var t2 = new Texture2D(TexW, TexH, TextureFormat.RGBA32, false);
            t2.SetPixels(px);
            t2.Apply();
            GreyboxKit.EnsureFolder(Path.GetDirectoryName(TexturePath).Replace('\\', '/'));
            File.WriteAllBytes(TexturePath, t2.EncodeToPNG());
            Object.DestroyImmediate(t2);
            AssetDatabase.ImportAsset(TexturePath, ImportAssetOptions.ForceUpdate);
            if (AssetImporter.GetAtPath(TexturePath) is TextureImporter imp)
            {
                imp.alphaIsTransparency = true;
                imp.wrapMode = TextureWrapMode.Clamp;
                imp.mipmapEnabled = true;
                imp.mipMapsPreserveCoverage = true;
                imp.alphaTestReferenceValue = 0.45f;
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath);
        }
    }
}
