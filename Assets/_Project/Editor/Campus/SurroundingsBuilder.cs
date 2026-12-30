using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace CampusRx.Editor.Campus
{
    /// <summary>
    /// What lies outside the campus wall, so the world does not end at the fence: a wide field plane, belts of
    /// trees along the outside of the wall, and clusters of residential towers (the 江宁大学城 skyline) a few
    /// hundred metres out, with their own night windows (M_NightWindow, picked up by NightWindowsBuilder).
    /// Further hills and city are painted into the sky shader (CampusSky: _Skyline*). Purely visual: no
    /// colliders, no shadows. Numbers are constants here; the layout is deterministic.
    /// </summary>
    static class SurroundingsBuilder
    {
        const int Seed = 4217;
        const float FieldReach = 1100f;          // field plane extends this far beyond the campus ground
        const float BeltInner = 22f, BeltOuter = 150f, BeltStep = 9f;
        const float TowerInner = 170f, TowerOuter = 430f;
        const int Compounds = 11;
        const float FloorH = 3f, BayW = 3.4f;
        const float LitShare = 0.28f;
        // Glass area of one T_Facade_Window3 tile (see NightWindowsBuilder.GlassByTexture).
        static readonly Vector2 GlassMin = new Vector2(15f / 64f, 20f / 64f), GlassMax = new Vector2(50f / 64f, 53f / 64f);

        public static void Build(Transform env, Vector2 groundMin, Vector2 groundMax, List<Mesh> meshes,
            List<(Vector2 a, Vector2 b, float half)> keepClear = null)
        {
            // Streets / viaducts outside the wall (OuterCityBuilder): no trees or towers on them.
            bool Blocked(Vector2 p, float r)
            {
                if (keepClear == null) return false;
                foreach (var s in keepClear)
                    if (PolygonUtil.DistanceToSegment(p, s.a, s.b) < s.half + r) return true;
                return false;
            }
            var root = new GameObject("Surroundings").transform;
            root.SetParent(env, false);
            var rng = new System.Random(Seed);

            // --- Fields: a frame of four quads around the campus ground rectangle, just below it ---
            var fieldMat = GreyboxKit.LoadOrCreateMaterial("M_Far_Fields", new Color(0.62f, 0.68f, 0.50f));
            var grass = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Project/Art/Textures/Ground/T_Grass004_Color.jpg");
            if (grass != null && fieldMat.GetTexture("_BaseMap") != grass)
            {
                fieldMat.SetTexture("_BaseMap", grass);
                fieldMat.mainTextureScale = Vector2.one / 9f;
                fieldMat.SetFloat("_Smoothness", 0.05f);
                EditorUtility.SetDirty(fieldMat);
            }
            var fields = new MeshBuilder();
            Vector2 a = groundMin, b = groundMax, A = groundMin - Vector2.one * FieldReach, B = groundMax + Vector2.one * FieldReach;
            const float y = -0.04f;
            void Rect(Vector2 lo, Vector2 hi) => fields.AddQuad(new Vector3(lo.x, y, lo.y), new Vector3(hi.x, y, lo.y), new Vector3(hi.x, y, hi.y), new Vector3(lo.x, y, hi.y), Vector3.up);
            Rect(new Vector2(A.x, A.y), new Vector2(B.x, a.y)); // south
            Rect(new Vector2(A.x, b.y), new Vector2(B.x, B.y)); // north
            Rect(new Vector2(A.x, a.y), new Vector2(a.x, b.y)); // west
            Rect(new Vector2(b.x, a.y), new Vector2(B.x, b.y)); // east
            Add(root, "Fields", fields.ToMesh("Surroundings_Fields"), fieldMat, meshes);

            // --- Tree belts outside the wall: clumps of rounded crowns and a few conifers ---
            var treeMat = GreyboxKit.LoadOrCreateMaterial("M_Far_Trees", new Color(0.24f, 0.33f, 0.19f));
            var trees = new MeshBuilder();
            int treeCount = 0;
            float off = (float)rng.NextDouble() * 100f;
            foreach (var p in RingSamples(groundMin, groundMax, BeltInner, BeltOuter, BeltStep, rng))
            {
                float n = Mathf.PerlinNoise(p.x * 0.018f + off, p.y * 0.018f + off);
                if (n < 0.42f) continue;
                float r = Mathf.Lerp(2.8f, 5.5f, (float)rng.NextDouble());
                if (Blocked(p, r)) continue;
                if (rng.NextDouble() < 0.18)
                    trees.AddCone(new Vector3(p.x, 1.2f, p.y), r * 0.75f, r * 3.2f, (float)rng.NextDouble() * 360f, 7);
                else
                    trees.AddBlob(new Vector3(p.x, 1.6f + r * 0.85f, p.y), new Vector3(r, r * 0.9f, r * Mathf.Lerp(0.85f, 1.1f, (float)rng.NextDouble())), (float)rng.NextDouble() * 360f, 7, 4);
                treeCount++;
            }
            Add(root, "TreeBelts", trees.ToMesh("Surroundings_Trees"), treeMat, meshes);

            // --- Residential compounds: slab and point towers with a window texture, lit windows at night ---
            var window = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Project/Art/Textures/T_Facade_Window3.png");
            var tints = new[] { new Color(0.86f, 0.82f, 0.74f), new Color(0.80f, 0.80f, 0.80f), new Color(0.88f, 0.80f, 0.76f) };
            var towerMats = new Material[tints.Length];
            var towerMeshes = new MeshBuilder[tints.Length];
            for (int i = 0; i < tints.Length; i++)
            {
                towerMats[i] = GreyboxKit.LoadOrCreateMaterial("M_Far_Tower_" + (char)('A' + i), tints[i]);
                if (window != null && towerMats[i].GetTexture("_BaseMap") != window)
                {
                    towerMats[i].SetTexture("_BaseMap", window);
                    towerMats[i].mainTextureScale = Vector2.one;
                    EditorUtility.SetDirty(towerMats[i]);
                }
                towerMeshes[i] = new MeshBuilder();
            }
            var roofMat = GreyboxKit.LoadOrCreateMaterial("M_Far_TowerRoof", new Color(0.55f, 0.55f, 0.55f));
            var roofs = new MeshBuilder();
            var lit = new MeshBuilder();
            int towers = 0;
            Vector2 centre = (groundMin + groundMax) * 0.5f;
            for (int c = 0; c < Compounds; c++)
            {
                // Pick a spot on a ring around the campus rectangle (angle → point on the expanded rectangle).
                float ang = (c + (float)rng.NextDouble() * 0.6f) / Compounds * Mathf.PI * 2f;
                float dist = Mathf.Lerp(TowerInner, TowerOuter - 80f, (float)rng.NextDouble());
                var dir = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
                var site = RectEdge(groundMin, groundMax, centre, dir) + dir * dist;
                float yaw = Mathf.Round((float)rng.NextDouble() * 4f) * 15f; // compounds share a grid, slightly rotated
                var rot = Quaternion.Euler(0f, yaw, 0f);
                int cols = 2 + rng.Next(3), rows = 2 + rng.Next(2);
                bool slab = rng.NextDouble() < 0.65;
                int floorsBase = 16 + rng.Next(10);
                int tint = rng.Next(tints.Length);
                for (int i = 0; i < cols; i++)
                    for (int j = 0; j < rows; j++)
                    {
                        if (rng.NextDouble() < 0.12) continue;
                        var local = new Vector3((i - (cols - 1) * 0.5f) * (slab ? 46f : 34f), 0f, (j - (rows - 1) * 0.5f) * 52f);
                        var pos = new Vector3(site.x, 0f, site.y) + rot * local;
                        var flat = new Vector2(pos.x, pos.z);
                        if (flat.x > groundMin.x - TowerInner * 0.6f && flat.x < groundMax.x + TowerInner * 0.6f
                            && flat.y > groundMin.y - TowerInner * 0.6f && flat.y < groundMax.y + TowerInner * 0.6f) continue;
                        if (Blocked(flat, slab ? 22f : 14f)) continue;
                        int bays = slab ? 8 + rng.Next(3) : 5;
                        int depthBays = slab ? 4 : 5;
                        int floors = floorsBase + rng.Next(-2, 5);
                        Tower(towerMeshes[tint], roofs, lit, pos, rot, bays, depthBays, floors, rng);
                        towers++;
                    }
            }
            for (int i = 0; i < tints.Length; i++)
                Add(root, "Towers_" + (char)('A' + i), towerMeshes[i].ToMesh("Surroundings_Towers_" + i), towerMats[i], meshes);
            Add(root, "TowerRoofs", roofs.ToMesh("Surroundings_TowerRoofs"), roofMat, meshes);

            var nightMat = GreyboxKit.LoadOrCreateMaterial("M_NightWindow", new Color(1f, 0.8f, 0.52f));
            var litMesh = lit.ToMesh("Surroundings_NightWindows");
            if (litMesh.vertexCount > 0)
            {
                var go = new GameObject("NightWindows");
                go.transform.SetParent(root, false);
                go.AddComponent<MeshFilter>().sharedMesh = litMesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = nightMat;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                r.lightProbeUsage = LightProbeUsage.Off;
                r.reflectionProbeUsage = ReflectionProbeUsage.Off;
                r.enabled = false; // NightWindows turns it on at night
                go.isStatic = true;
                meshes.Add(litMesh);
            }
            Debug.Log($"[Campus Rx] Surroundings: {treeCount} trees, {towers} towers.");
        }

        static void Tower(MeshBuilder walls, MeshBuilder roofs, MeshBuilder lit, Vector3 pos, Quaternion rot, int bays, int depthBays, int floors, System.Random rng)
        {
            float w = bays * BayW, d = depthBays * BayW, h = floors * FloorH;
            Vector3 X = rot * Vector3.right, Z = rot * Vector3.forward;
            Vector3 c00 = pos - X * w * 0.5f - Z * d * 0.5f;
            // Four walls, counter-clockwise; u = bays along the wall, v = floors up.
            var corners = new[] { c00, c00 + X * w, c00 + X * w + Z * d, c00 + Z * d };
            var spans = new[] { bays, depthBays, bays, depthBays };
            for (int s = 0; s < 4; s++)
            {
                Vector3 p0 = corners[s], p1 = corners[(s + 1) % 4];
                Vector3 along = (p1 - p0).normalized;
                Vector3 outward = Vector3.Cross(Vector3.up, along); // CCW seen from above → right-hand side is outward
                if (Vector3.Dot(outward, (p0 + p1) * 0.5f - pos) < 0f) outward = -outward;
                float len = (p1 - p0).magnitude;
                walls.AddQuadUV(p0, p1, p1 + Vector3.up * h, p0 + Vector3.up * h, outward,
                    new Vector2(0f, 0f), new Vector2(spans[s], 0f), new Vector2(spans[s], floors), new Vector2(0f, floors));
                for (int f = 1; f < floors; f++)
                    for (int bIdx = 0; bIdx < spans[s]; bIdx++)
                    {
                        if (rng.NextDouble() > LitShare) continue;
                        float u0 = (bIdx + GlassMin.x) * len / spans[s], u1 = (bIdx + GlassMax.x) * len / spans[s];
                        float v0 = (f + GlassMin.y) * FloorH, v1 = (f + GlassMax.y) * FloorH;
                        Vector3 o = outward * 0.06f;
                        lit.AddQuad(p0 + along * u0 + Vector3.up * v0 + o, p0 + along * u1 + Vector3.up * v0 + o,
                                    p0 + along * u1 + Vector3.up * v1 + o, p0 + along * u0 + Vector3.up * v1 + o, outward);
                    }
            }
            // Flat roof + machine room.
            roofs.AddOrientedBox(pos + Vector3.up * (h + 0.4f), new Vector3(w + 0.4f, 0.8f, d + 0.4f), rot);
            roofs.AddOrientedBox(pos + Vector3.up * (h + 2.2f) + X * (w * 0.2f), new Vector3(w * 0.22f, 3.6f, d * 0.45f), rot);
        }

        /// <summary>Jittered grid points in the band between the rectangle expanded by inner and by outer metres.</summary>
        static IEnumerable<Vector2> RingSamples(Vector2 min, Vector2 max, float inner, float outer, float step, System.Random rng)
        {
            for (float x = min.x - outer; x <= max.x + outer; x += step)
                for (float z = min.y - outer; z <= max.y + outer; z += step)
                {
                    var p = new Vector2(x + ((float)rng.NextDouble() - 0.5f) * step, z + ((float)rng.NextDouble() - 0.5f) * step);
                    bool insideInner = p.x > min.x - inner && p.x < max.x + inner && p.y > min.y - inner && p.y < max.y + inner;
                    if (!insideInner) yield return p;
                }
        }

        /// <summary>Where a ray from the centre along dir leaves the rectangle.</summary>
        static Vector2 RectEdge(Vector2 min, Vector2 max, Vector2 centre, Vector2 dir)
        {
            float tx = Mathf.Abs(dir.x) > 1e-4f ? ((dir.x > 0f ? max.x : min.x) - centre.x) / dir.x : float.MaxValue;
            float tz = Mathf.Abs(dir.y) > 1e-4f ? ((dir.y > 0f ? max.y : min.y) - centre.y) / dir.y : float.MaxValue;
            return centre + dir * Mathf.Min(tx, tz);
        }

        static void Add(Transform root, string name, Mesh mesh, Material mat, List<Mesh> meshes)
        {
            if (mesh.vertexCount == 0) return;
            OsmCampusBuilder.AddMeshObject(root, name, mesh, mat, meshes, collider: false);
            var mr = root.Find(name).GetComponent<MeshRenderer>();
            mr.receiveShadows = name == "Fields";
        }
    }
}
