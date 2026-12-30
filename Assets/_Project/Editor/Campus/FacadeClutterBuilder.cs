using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace CampusRx.Editor.Campus
{
    /// <summary>
    /// Lived-in details on the generic dorm blocks (OSM extrusions with the M_Facade_Dorm material): air-conditioner
    /// units under some windows, laundry on poles outside others (not on the ground floor) and a row of solar water
    /// heaters on some roofs, as on real Chinese dorms. One material with a small colour-palette texture; all pieces are
    /// merged into chunkSize-metre chunks so the whole campus costs a few dozen draw calls. Runs after the night windows.
    /// </summary>
    internal static class FacadeClutterBuilder
    {
        const string DormMaterial = "M_Facade_Dorm";
        const string TexturePath = GreyboxKit.Root + "/Art/Textures/T_FacadeClutter.png";
        const string MaterialPath = GreyboxKit.Root + "/Art/Materials/M_FacadeClutter.mat";
        const float ChunkSize = 60f;
        const float AcChance = 0.2f;        // per window
        const float LaundryChance = 0.16f;  // per window above the ground floor
        const float SolarRoofChance = 0.55f; // per dorm roof
        const int Cell = 4;                 // palette pixels per colour

        // Palette: 0 AC casing, 1 steel, 2 solar tube blue, 3 tank silver, 4 fan grille, 5.. clothes.
        static readonly Color[] Palette =
        {
            new Color(0.86f, 0.86f, 0.84f), new Color(0.38f, 0.39f, 0.4f), new Color(0.13f, 0.17f, 0.26f), new Color(0.74f, 0.75f, 0.77f),
            new Color(0.25f, 0.26f, 0.27f),
            new Color(0.93f, 0.93f, 0.9f), new Color(0.55f, 0.7f, 0.86f), new Color(0.9f, 0.62f, 0.68f), new Color(0.16f, 0.2f, 0.35f),
            new Color(0.92f, 0.8f, 0.38f), new Color(0.74f, 0.22f, 0.2f), new Color(0.55f, 0.56f, 0.58f), new Color(0.35f, 0.55f, 0.38f),
            new Color(0.12f, 0.12f, 0.13f), new Color(0.62f, 0.5f, 0.75f), new Color(0.95f, 0.6f, 0.3f),
        };
        const int FirstCloth = 5;

        sealed class Chunk
        {
            public readonly List<Vector3> v = new List<Vector3>();
            public readonly List<Vector3> n = new List<Vector3>();
            public readonly List<Vector2> uv = new List<Vector2>();
            public readonly List<int> t = new List<int>();
        }

        public static void Build(Transform buildingsRoot, List<Mesh> meshes)
        {
            var other = buildingsRoot.Find("Other_Buildings");
            if (other == null) { Debug.LogWarning("[Campus Rx] Facade clutter: no Other_Buildings."); return; }
            var mat = LoadMaterial();
            var chunks = new Dictionary<Vector2Int, Chunk>();
            Chunk ChunkAt(Vector3 p)
            {
                var key = new Vector2Int(Mathf.FloorToInt(p.x / ChunkSize), Mathf.FloorToInt(p.z / ChunkSize));
                if (!chunks.TryGetValue(key, out var c)) chunks[key] = c = new Chunk();
                return c;
            }
            int ac = 0, laundry = 0, solar = 0, dorms = 0;
            foreach (Transform b in other)
            {
                var mr = b.GetComponent<MeshRenderer>();
                if (mr == null || mr.sharedMaterials.Length == 0 || mr.sharedMaterials[0] == null || mr.sharedMaterials[0].name != DormMaterial) continue;
                dorms++;
                float groundY = mr.bounds.min.y;
                NightWindowsBuilder.ForEachWindow(mr, (c, n) =>
                {
                    Vector3 right = c[1] - c[0], up = c[3] - c[0];
                    float w = right.magnitude, h = up.magnitude;
                    if (w < 0.3f || h < 0.3f) return;
                    right /= w; up /= h;
                    if (up.y < 0.7f) return;
                    var centre = (c[0] + c[2]) * 0.5f;
                    float r = NightWindowsBuilder.Hash01(centre + new Vector3(3.1f, 0f, 7.7f));
                    var rot = Quaternion.LookRotation(n, Vector3.up); // +z out of the wall
                    var chunk = ChunkAt(centre);
                    if (r < AcChance)
                    {
                        // Outdoor unit on a bracket, below one side of the window.
                        float side = NightWindowsBuilder.Hash01(centre + Vector3.up * 5f) < 0.5f ? -1f : 1f;
                        var pos = centre + right * side * (w * 0.22f) - up * (h * 0.5f + 0.42f) + n * 0.2f;
                        if (pos.y - groundY < 0.6f) return;
                        Box(chunk, pos, new Vector3(0.78f, 0.52f, 0.3f), rot, 0);
                        Box(chunk, pos + n * 0.152f + right * 0.12f, new Vector3(0.36f, 0.36f, 0.01f), rot, 4); // fan grille
                        Box(chunk, pos - up * 0.29f, new Vector3(0.82f, 0.04f, 0.36f), rot, 1);                   // bracket
                        ac++;
                    }
                    else if (r < AcChance + LaundryChance && centre.y - groundY > 2.6f)
                    {
                        // Pole across the top of the window, a few clothes hanging from it.
                        var top = centre + up * (h * 0.5f + 0.05f) + n * 0.45f;
                        float poleLen = w + 0.5f;
                        Box(chunk, top, new Vector3(poleLen, 0.03f, 0.03f), rot, 1);
                        Box(chunk, top - n * 0.22f + right * (poleLen * 0.5f - 0.02f), new Vector3(0.03f, 0.03f, 0.44f), rot, 1);
                        Box(chunk, top - n * 0.22f - right * (poleLen * 0.5f - 0.02f), new Vector3(0.03f, 0.03f, 0.44f), rot, 1);
                        int items = 2 + Mathf.FloorToInt(NightWindowsBuilder.Hash01(centre + Vector3.right * 9f) * 3f);
                        for (int i = 0; i < items; i++)
                        {
                            float k = (i + 0.5f) / items;
                            float hk = NightWindowsBuilder.Hash01(centre + new Vector3(i * 1.7f, 2f, 0f));
                            float cw = Mathf.Lerp(0.32f, 0.55f, hk), ch = Mathf.Lerp(0.45f, 0.85f, NightWindowsBuilder.Hash01(centre + new Vector3(0f, i * 2.3f, 1f)));
                            int colour = FirstCloth + Mathf.FloorToInt(NightWindowsBuilder.Hash01(centre + new Vector3(i * 4.1f, 0f, 3f)) * (Palette.Length - FirstCloth));
                            var pos = top + right * ((k - 0.5f) * (poleLen - 0.4f)) - up * (ch * 0.5f + 0.02f);
                            var twist = rot * Quaternion.Euler(0f, (hk - 0.5f) * 30f, 0f);
                            Box(chunk, pos, new Vector3(cw, ch, 0.02f), twist, colour);
                        }
                        laundry++;
                    }
                });
                if (NightWindowsBuilder.Hash01(mr.bounds.center + new Vector3(1.3f, 0f, 2.9f)) < SolarRoofChance)
                    solar += SolarRow(mr, ChunkAt(mr.bounds.center));
            }

            var root = new GameObject("FacadeClutter").transform;
            root.SetParent(buildingsRoot, false);
            foreach (var kv in chunks)
            {
                var c = kv.Value;
                if (c.t.Count == 0) continue;
                var mesh = new Mesh { name = $"FacadeClutter_{kv.Key.x}_{kv.Key.y}", indexFormat = c.v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                mesh.SetVertices(c.v);
                mesh.SetNormals(c.n);
                mesh.SetUVs(0, c.uv);
                mesh.SetTriangles(c.t, 0);
                mesh.RecalculateBounds();
                meshes.Add(mesh);
                var go = new GameObject(mesh.name);
                go.transform.SetParent(root, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = mat;
                r.shadowCastingMode = ShadowCastingMode.On;
                r.lightProbeUsage = LightProbeUsage.Off;
                r.reflectionProbeUsage = ReflectionProbeUsage.Off;
                GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
            }
            Debug.Log($"[Campus Rx] Facade clutter on {dorms} dorm blocks: {ac} AC units, {laundry} laundry poles, {solar} solar heaters, {root.childCount} chunks.");
        }

        /// <summary>A row of solar water heaters (tilted tube panel facing south, tank on top, two legs) along the roof's long axis.</summary>
        static int SolarRow(MeshRenderer mr, Chunk chunk)
        {
            var mf = mr.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null || mf.sharedMesh.subMeshCount < 2) return 0;
            var mesh = mf.sharedMesh;
            var v = mesh.vertices;
            var tris = mesh.GetTriangles(1);
            var toWorld = mr.transform.localToWorldMatrix;
            var roofTris = new List<(Vector2, Vector2, Vector2)>();
            var pts = new List<Vector2>();
            float roofY = float.MinValue;
            for (int k = 0; k + 2 < tris.Length; k += 3)
            {
                Vector3 a = toWorld.MultiplyPoint3x4(v[tris[k]]), b = toWorld.MultiplyPoint3x4(v[tris[k + 1]]), c = toWorld.MultiplyPoint3x4(v[tris[k + 2]]);
                var nrm = Vector3.Cross(b - a, c - a);
                if (nrm.sqrMagnitude < 1e-6f || Mathf.Abs(nrm.normalized.y) < 0.9f) continue;
                roofY = Mathf.Max(roofY, a.y);
                roofTris.Add((new Vector2(a.x, a.z), new Vector2(b.x, b.z), new Vector2(c.x, c.z)));
                pts.Add(new Vector2(a.x, a.z)); pts.Add(new Vector2(b.x, b.z)); pts.Add(new Vector2(c.x, c.z));
            }
            if (roofTris.Count == 0) return 0;
            PolygonUtil.OrientedBox(pts, out var centre, out var axis, out var size);
            if (size.y > size.x) { axis = new Vector2(-axis.y, axis.x); size = new Vector2(size.y, size.x); }
            if (size.x < 8f || size.y < 6f) return 0;
            bool OnRoof(Vector2 p)
            {
                foreach (var (a, b, c) in roofTris)
                {
                    float d1 = Cross(b - a, p - a), d2 = Cross(c - b, p - b), d3 = Cross(a - c, p - c);
                    bool neg = d1 < 0 || d2 < 0 || d3 < 0, pos = d1 > 0 || d2 > 0 || d3 > 0;
                    if (!(neg && pos)) return true;
                }
                return false;
            }
            // Panels face south (-z); along the long axis, on the half of the roof nearer the north edge.
            Vector2 across = new Vector2(-axis.y, axis.x);
            if (across.y < 0f) across = -across; // points north
            var south = Quaternion.LookRotation(Vector3.back, Vector3.up);
            int count = Mathf.FloorToInt((size.x - 4f) / 2.3f);
            int placed = 0;
            for (int i = 0; i < count; i++)
            {
                Vector2 p = centre + axis * ((i - (count - 1) * 0.5f) * 2.3f) + across * (size.y * 0.18f);
                if (!OnRoof(p) || !OnRoof(p + Vector2.up * 1.6f) || !OnRoof(p - Vector2.up * 1.6f)) continue;
                var basePos = new Vector3(p.x, roofY, p.y);
                var tilt = south * Quaternion.Euler(50f, 0f, 0f); // south edge low, rising to the tank on the north side
                Box(chunk, basePos + new Vector3(0f, 0.72f, 0.42f), new Vector3(1.8f, 0.05f, 1.9f), tilt, 2);
                Box(chunk, basePos + new Vector3(0f, 1.45f, 0.95f), new Vector3(1.9f, 0.46f, 0.46f), south, 3); // tank
                Box(chunk, basePos + new Vector3(-0.8f, 0.6f, 1.0f), new Vector3(0.05f, 1.2f, 0.05f), south, 1);
                Box(chunk, basePos + new Vector3(0.8f, 0.6f, 1.0f), new Vector3(0.05f, 1.2f, 0.05f), south, 1);
                Box(chunk, basePos + new Vector3(0f, 0.03f, 0.3f), new Vector3(1.9f, 0.05f, 1.6f), south, 1);  // frame
                placed++;
            }
            return placed;
        }

        static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;

        static void Box(Chunk c, Vector3 centre, Vector3 size, Quaternion rot, int colour)
        {
            var uv = new Vector2((colour * Cell + Cell * 0.5f) / (Palette.Length * Cell), 0.5f);
            Vector3 h = size * 0.5f;
            Vector3 P(float x, float y, float z) => centre + rot * new Vector3(x * h.x, y * h.y, z * h.z);
            void Quad(Vector3 a, Vector3 b, Vector3 cc, Vector3 d, Vector3 n)
            {
                int i = c.v.Count;
                c.v.Add(a); c.v.Add(b); c.v.Add(cc); c.v.Add(d);
                for (int k = 0; k < 4; k++) { c.n.Add(n); c.uv.Add(uv); }
                if (Vector3.Dot(Vector3.Cross(b - a, cc - a), n) >= 0f) { c.t.Add(i); c.t.Add(i + 1); c.t.Add(i + 2); c.t.Add(i); c.t.Add(i + 2); c.t.Add(i + 3); }
                else { c.t.Add(i); c.t.Add(i + 2); c.t.Add(i + 1); c.t.Add(i); c.t.Add(i + 3); c.t.Add(i + 2); }
            }
            Vector3 X = rot * Vector3.right, Y = rot * Vector3.up, Z = rot * Vector3.forward;
            Quad(P(-1, 1, -1), P(1, 1, -1), P(1, 1, 1), P(-1, 1, 1), Y);
            Quad(P(-1, -1, -1), P(-1, -1, 1), P(1, -1, 1), P(1, -1, -1), -Y);
            Quad(P(-1, -1, 1), P(-1, 1, 1), P(1, 1, 1), P(1, -1, 1), Z);
            Quad(P(-1, -1, -1), P(1, -1, -1), P(1, 1, -1), P(-1, 1, -1), -Z);
            Quad(P(1, -1, -1), P(1, -1, 1), P(1, 1, 1), P(1, 1, -1), X);
            Quad(P(-1, -1, -1), P(-1, 1, -1), P(-1, 1, 1), P(-1, -1, 1), -X);
        }

        static Material LoadMaterial()
        {
            var tex = new Texture2D(Palette.Length * Cell, Cell, TextureFormat.RGBA32, false);
            for (int i = 0; i < Palette.Length; i++)
                for (int x = 0; x < Cell; x++)
                    for (int y = 0; y < Cell; y++)
                        tex.SetPixel(i * Cell + x, y, Palette[i]);
            tex.Apply();
            File.WriteAllBytes(TexturePath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(TexturePath, ImportAssetOptions.ForceSynchronousImport);
            if (AssetImporter.GetAtPath(TexturePath) is TextureImporter imp)
            {
                imp.filterMode = FilterMode.Point;
                imp.mipmapEnabled = false;
                imp.textureCompression = TextureImporterCompression.Uncompressed;
                imp.sRGBTexture = true;
                imp.wrapMode = TextureWrapMode.Clamp;
                imp.SaveAndReimport();
            }
            var mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat, MaterialPath);
            }
            mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath));
            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_Smoothness", 0.25f);
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }
    }
}
