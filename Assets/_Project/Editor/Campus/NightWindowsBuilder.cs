using System.Collections.Generic;
using CampusRx.Core;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace CampusRx.Editor.Campus
{
    /// <summary>
    /// Lit windows at night for the generic facade shells (M_Facade_* with T_Facade_Window3, UVs in metres: one
    /// window per BayWidth × StoreyHeight tile). For each building, wall triangles are grouped by plane; every
    /// window whose glass rectangle lies on the wall gets, with probability <see cref="LitChance"/> (stable hash of
    /// its position), a warm unlit quad 3 cm in front of the glass. <see cref="NightWindows"/> shows them at night.
    /// </summary>
    internal static class NightWindowsBuilder
    {
        const float LitChance = 0.42f;
        const float Offset = 0.03f;
        // Window textures (one window per UV tile) and the glass rectangle inside a tile, as tile fractions.
        static readonly Dictionary<string, (Vector2 min, Vector2 max)> GlassByTexture = new Dictionary<string, (Vector2, Vector2)>
        {
            { "T_Facade_Window3", (new Vector2(15f / 64f, 20f / 64f), new Vector2(50f / 64f, 53f / 64f)) },        // FacadeTextures
            { "T_Teach_FacadeWindow", (new Vector2(62f / 256f, 69f / 256f), new Vector2(201f / 256f, 192f / 256f)) }, // TeachingTextures.Window
        };

        public static void Build(Transform buildingsRoot, List<Mesh> meshes)
        {
            var mat = GreyboxKit.LoadOrCreateMaterial("M_NightWindow", new Color(1f, 0.8f, 0.52f));
            var unlit = Shader.Find("Universal Render Pipeline/Unlit");
            if (unlit != null && mat.shader != unlit) mat.shader = unlit;
            mat.SetColor("_BaseColor", new Color(1f, 0.8f, 0.52f));
            EditorUtility.SetDirty(mat);

            var renderers = new List<Renderer>();
            int windows = 0;
            foreach (Transform building in buildingsRoot)
            {
                var verts = new List<Vector3>();
                var tris = new List<int>();
                foreach (var mr in building.GetComponentsInChildren<MeshRenderer>(true))
                {
                    var mf = mr.GetComponent<MeshFilter>();
                    if (mf == null || mf.sharedMesh == null) continue;
                    var mesh = mf.sharedMesh;
                    var mats = mr.sharedMaterials;
                    for (int s = 0; s < mesh.subMeshCount && s < mats.Length; s++)
                    {
                        var m = mats[s];
                        if (m == null || m.mainTexture == null || !GlassByTexture.TryGetValue(m.mainTexture.name, out var glass)) continue;
                        windows += Collect(mesh, s, mr.transform.localToWorldMatrix, m.mainTextureScale, m.mainTextureOffset, glass.min, glass.max, verts, tris);
                    }
                }
                if (tris.Count == 0) continue;
                var go = new GameObject("NightWindows");
                go.transform.SetParent(building, false);
                go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                go.transform.localScale = Vector3.one;
                var local = go.transform.worldToLocalMatrix;
                for (int i = 0; i < verts.Count; i++) verts[i] = local.MultiplyPoint3x4(verts[i]);
                var winMesh = new Mesh { name = building.name + "_NightWindows", indexFormat = verts.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                winMesh.SetVertices(verts);
                winMesh.SetTriangles(tris, 0);
                winMesh.RecalculateNormals();
                winMesh.RecalculateBounds();
                meshes.Add(winMesh);
                go.AddComponent<MeshFilter>().sharedMesh = winMesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = mat;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                r.enabled = false; // NightWindows turns them on at night
                r.lightProbeUsage = LightProbeUsage.Off;
                r.reflectionProbeUsage = ReflectionProbeUsage.Off;
                GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
                renderers.Add(r);
            }

            // Window glow made by other builders (the dorm shells) uses the same material.
            foreach (var mr in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include))
                if (mr.sharedMaterial == mat && !renderers.Contains(mr)) renderers.Add(mr);

            var lighting = Object.FindAnyObjectByType<DayLighting>();
            if (lighting == null) { Debug.LogWarning("[Campus Rx] Night windows: no DayLighting."); return; }
            var nw = lighting.GetComponent<NightWindows>() ?? lighting.gameObject.AddComponent<NightWindows>();
            // The library's glass walls glow as a whole (reading hall lights).
            var glowing = new List<NightWindows.GlowMaterial>();
            void Glow(string matName, Color c)
            {
                foreach (var guid in AssetDatabase.FindAssets(matName + " t:Material"))
                {
                    var m = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
                    if (m == null || m.name != matName) continue;
                    m.EnableKeyword("_EMISSION");
                    m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                    m.SetColor("_EmissionColor", Color.black);
                    EditorUtility.SetDirty(m);
                    glowing.Add(new NightWindows.GlowMaterial { material = m, color = c });
                    return;
                }
                Debug.LogWarning($"[Campus Rx] Night windows: material {matName} not found.");
            }
            Glow("M_Lib_GlassLight", new Color(0.62f, 0.45f, 0.26f));
            Glow("M_Lib_GlassDark", new Color(0.42f, 0.31f, 0.18f));
            nw.Configure(lighting, renderers.ToArray(), glowing.ToArray());
            EditorUtility.SetDirty(nw);
            Debug.Log($"[Campus Rx] Night windows: {windows} lit windows in {renderers.Count} buildings.");
        }

        struct Tri { public Vector3 p0, p1, p2; public Vector2 t0, t1, t2; public Vector3 n; }

        static int Collect(Mesh mesh, int sub, Matrix4x4 toWorld, Vector2 scale, Vector2 offset, Vector2 GlassMin, Vector2 GlassMax, List<Vector3> outVerts, List<int> outTris)
        {
            int added = 0;
            Enumerate(mesh, sub, toWorld, scale, offset, GlassMin, GlassMax, (corners, n) =>
            {
                var centre = (corners[0] + corners[2]) * 0.5f;
                if (Hash01(centre) >= LitChance) return;
                int b = outVerts.Count;
                for (int c = 0; c < 4; c++) outVerts.Add(corners[c] + n * Offset);
                bool flip = Vector3.Dot(Vector3.Cross(corners[1] - corners[0], corners[2] - corners[0]), n) < 0f;
                if (!flip) { outTris.Add(b); outTris.Add(b + 1); outTris.Add(b + 2); outTris.Add(b); outTris.Add(b + 2); outTris.Add(b + 3); }
                else { outTris.Add(b); outTris.Add(b + 2); outTris.Add(b + 1); outTris.Add(b); outTris.Add(b + 3); outTris.Add(b + 2); }
                added++;
            });
            return added;
        }

        /// <summary>
        /// Every window of a renderer's window-textured submeshes: glass corners in world space (texture order:
        /// bottom-left, bottom-right, top-right, top-left) and the outward wall normal. Used by FacadeClutterBuilder too.
        /// </summary>
        internal static void ForEachWindow(MeshRenderer mr, System.Action<Vector3[], Vector3> onWindow)
        {
            var mf = mr.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) return;
            var mats = mr.sharedMaterials;
            for (int s = 0; s < mf.sharedMesh.subMeshCount && s < mats.Length; s++)
            {
                var m = mats[s];
                if (m == null || m.mainTexture == null || !GlassByTexture.TryGetValue(m.mainTexture.name, out var glass)) continue;
                Enumerate(mf.sharedMesh, s, mr.transform.localToWorldMatrix, m.mainTextureScale, m.mainTextureOffset, glass.min, glass.max, onWindow);
            }
        }

        static void Enumerate(Mesh mesh, int sub, Matrix4x4 toWorld, Vector2 scale, Vector2 offset, Vector2 GlassMin, Vector2 GlassMax, System.Action<Vector3[], Vector3> onWindow)
        {
            var v = mesh.vertices;
            var uv = mesh.uv;
            if (uv == null || uv.Length != v.Length) return;
            var idx = mesh.GetTriangles(sub);
            // Group wall triangles by plane.
            var groups = new Dictionary<(int, int, int, int), List<Tri>>();
            for (int k = 0; k + 2 < idx.Length; k += 3)
            {
                var t = new Tri
                {
                    p0 = toWorld.MultiplyPoint3x4(v[idx[k]]), p1 = toWorld.MultiplyPoint3x4(v[idx[k + 1]]), p2 = toWorld.MultiplyPoint3x4(v[idx[k + 2]]),
                    t0 = Vector2.Scale(uv[idx[k]], scale) + offset, t1 = Vector2.Scale(uv[idx[k + 1]], scale) + offset, t2 = Vector2.Scale(uv[idx[k + 2]], scale) + offset,
                };
                var n = Vector3.Cross(t.p1 - t.p0, t.p2 - t.p0);
                if (n.sqrMagnitude < 1e-6f) continue;
                n.Normalize();
                if (Mathf.Abs(n.y) > 0.2f) continue; // walls only
                t.n = n;
                float d = Vector3.Dot(n, t.p0);
                var key = (Mathf.RoundToInt(n.x * 20f), Mathf.RoundToInt(n.y * 20f), Mathf.RoundToInt(n.z * 20f), Mathf.RoundToInt(d * 10f));
                if (!groups.TryGetValue(key, out var list)) groups[key] = list = new List<Tri>();
                list.Add(t);
            }
            var seen = new HashSet<(int, int)>();
            foreach (var group in groups.Values)
            {
                seen.Clear();
                foreach (var t in group)
                {
                    var min = Vector2.Min(t.t0, Vector2.Min(t.t1, t.t2));
                    var max = Vector2.Max(t.t0, Vector2.Max(t.t1, t.t2));
                    int x0 = Mathf.FloorToInt(min.x), x1 = Mathf.FloorToInt(max.x), y0 = Mathf.FloorToInt(min.y), y1 = Mathf.FloorToInt(max.y);
                    if ((x1 - x0 + 1) * (y1 - y0 + 1) > 4000) continue;
                    for (int cy = y0; cy <= y1; cy++)
                        for (int cx = x0; cx <= x1; cx++)
                        {
                            if (!seen.Add((cx, cy))) continue;
                            var corners = new Vector3[4];
                            if (!ToWorld(group, new Vector2(cx + GlassMin.x, cy + GlassMin.y), out corners[0]) ||
                                !ToWorld(group, new Vector2(cx + GlassMax.x, cy + GlassMin.y), out corners[1]) ||
                                !ToWorld(group, new Vector2(cx + GlassMax.x, cy + GlassMax.y), out corners[2]) ||
                                !ToWorld(group, new Vector2(cx + GlassMin.x, cy + GlassMax.y), out corners[3])) continue;
                            onWindow(corners, t.n);
                        }
                }
            }
        }

        /// <summary>Texture-space point → world, through whichever triangle of the plane contains it.</summary>
        static bool ToWorld(List<Tri> group, Vector2 q, out Vector3 p)
        {
            foreach (var t in group)
            {
                Vector2 e0 = t.t1 - t.t0, e1 = t.t2 - t.t0, e2 = q - t.t0;
                float d00 = Vector2.Dot(e0, e0), d01 = Vector2.Dot(e0, e1), d11 = Vector2.Dot(e1, e1);
                float d20 = Vector2.Dot(e2, e0), d21 = Vector2.Dot(e2, e1);
                float den = d00 * d11 - d01 * d01;
                if (Mathf.Abs(den) < 1e-8f) continue;
                float b1 = (d11 * d20 - d01 * d21) / den, b2 = (d00 * d21 - d01 * d20) / den, b0 = 1f - b1 - b2;
                const float eps = -1e-3f;
                if (b0 < eps || b1 < eps || b2 < eps) continue;
                p = t.p0 * b0 + t.p1 * b1 + t.p2 * b2;
                return true;
            }
            p = default;
            return false;
        }

        internal static float Hash01(Vector3 p)
        {
            unchecked
            {
                int h = Mathf.RoundToInt(p.x * 4f) * 73856093 ^ Mathf.RoundToInt(p.y * 4f) * 19349663 ^ Mathf.RoundToInt(p.z * 4f) * 83492791;
                h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15;
                return (h & 0xffff) / 65536f;
            }
        }
    }
}
