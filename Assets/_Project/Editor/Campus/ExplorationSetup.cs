using System.Collections.Generic;
using System.Linq;
using CampusRx.Core;
using CampusRx.Exploration;
using UnityEditor;
using UnityEngine;

namespace CampusRx.Editor.Campus
{
    /// <summary>
    /// Free exploration: CollectibleService on the systems object and the collectibles in the world —
    /// 百草笺残页 behind the gameplay buildings (main story), 药草标本 in roadside grass, 校园秘境 at landmarks.
    /// Placement is deterministic (fixed seed) and only on walkable ground away from buildings and water.
    /// </summary>
    internal static class ExplorationSetup
    {
        internal const string ConfigPath = GreyboxKit.Root + "/Data/Exploration/CollectibleConfig.asset";

        internal sealed class Anchors
        {
            public List<BuildingSpec> specs;
            public List<List<Vector2>> roads;
            public List<List<Vector2>> water;
            public List<List<Vector2>> footprints;
            public Vector2? pergola, sports, cherry;
            public Transform gate;
        }

        public static void Build(Transform env, CampusGameplayBuilder.Result systems, Anchors a, List<Mesh> meshes)
        {
            var save = systems.systems.GetComponent<SaveService>();
            var config = GreyboxKit.LoadOrCreate<CollectibleConfig>(ConfigPath);
            var service = systems.systems.GetComponent<CollectibleService>() ?? systems.systems.AddComponent<CollectibleService>();
            service.Configure(systems.session, save, config);
            EditorUtility.SetDirty(service);

            var root = new GameObject("Collectibles").transform;
            root.SetParent(env, false);
            Physics.SyncTransforms();

            var pages = config.Find("pages");
            var herbs = config.Find("herbs");
            var spots = config.Find("spots");
            var pageMat = GlowMaterial("M_Collect_Page", new Color(1f, 0.95f, 0.82f), pages != null ? pages.color : Color.yellow);
            var herbMat = GlowMaterial("M_Collect_Herb", new Color(0.35f, 0.7f, 0.3f), herbs != null ? herbs.color : Color.green);
            var ringPage = GlowMaterial("M_Collect_RingPage", pages != null ? pages.color : Color.yellow, pages != null ? pages.color * 1.6f : Color.yellow);
            var ringHerb = GlowMaterial("M_Collect_RingHerb", herbs != null ? herbs.color : Color.green, herbs != null ? herbs.color * 1.6f : Color.green);

            // Pages: behind the gameplay buildings (the corner away from the door), so finding them means walking around.
            var used = new List<Vector2>();
            if (pages != null)
            {
                var order = new[] { "library", "museum", "teaching", "lab", "canteen_1", "canteen_2", "dorm_b", "dorm_c", "dorm_a" };
                int k = 0;
                foreach (var id in order)
                {
                    if (k >= pages.entries.Length) break;
                    var s = a.specs.FirstOrDefault(sp => sp.id == id);
                    if (s == null) continue;
                    if (!TryBehind(s, a, k, out var p)) continue;
                    used.Add(p);
                    Pickup(root, service, "pages", pages.entries[k++].id, p, PageShape, pageMat, ringPage, meshes);
                }
                if (k < pages.entries.Length)
                    Debug.LogWarning($"[Campus Rx] ExplorationSetup: placed {k}/{pages.entries.Length} pages.");
            }

            // Herbs: roadside grass, spread out (≥ 30 m apart), seeded.
            if (herbs != null)
            {
                var rng = new System.Random(20261219);
                var candidates = new List<Vector2>();
                foreach (var road in a.roads)
                    for (int i = 1; i < road.Count; i++)
                    {
                        Vector2 p0 = road[i - 1], p1 = road[i], dir = (p1 - p0);
                        float len = dir.magnitude;
                        if (len < 4f) continue;
                        dir /= len;
                        var side = new Vector2(-dir.y, dir.x) * (rng.NextDouble() < 0.5 ? 1f : -1f);
                        candidates.Add(Vector2.Lerp(p0, p1, (float)rng.NextDouble()) + side * 5.5f);
                    }
                candidates = candidates.OrderBy(_ => rng.Next()).ToList();
                int k = 0;
                foreach (var c in candidates)
                {
                    if (k >= herbs.entries.Length) break;
                    if (!Free(c, a, 3f) || used.Any(u => (u - c).sqrMagnitude < 30f * 30f) || !OnGround(c, out _)) continue;
                    used.Add(c);
                    Pickup(root, service, "herbs", herbs.entries[k++].id, c, HerbShape, herbMat, ringHerb, meshes);
                }
                if (k < herbs.entries.Length)
                    Debug.LogWarning($"[Campus Rx] ExplorationSetup: placed {k}/{herbs.entries.Length} herbs.");
            }

            // 校园秘境: landmark viewpoints, found by walking there.
            if (spots != null)
            {
                foreach (var e in spots.entries)
                {
                    Vector3? at = SpotPosition(e.id, a);
                    if (!at.HasValue) { Debug.LogWarning($"[Campus Rx] ExplorationSetup: no position for spot '{e.id}'."); continue; }
                    var go = new GameObject("Spot_" + e.id);
                    go.transform.SetParent(root, false);
                    go.transform.position = at.Value;
                    var ds = go.AddComponent<DiscoverySpot>();
                    ds.Configure(systems.session, service, "spots", e.id);
                    EditorUtility.SetDirty(ds);
                }
            }

            var phoneView = Object.FindFirstObjectByType<CampusRx.Phone.PhoneView>(FindObjectsInactive.Include);
            if (phoneView != null)
            {
                phoneView.SetCollectibles(service);
                EditorUtility.SetDirty(phoneView);
            }
            Debug.Log($"[Campus Rx] Exploration: {root.GetComponentsInChildren<Collectible>().Length} pickups, {root.GetComponentsInChildren<DiscoverySpot>().Length} spots.");
        }

        static Vector3? SpotPosition(string id, Anchors a)
        {
            Vector3 G(Vector2 p) => new Vector3(p.x, OnGround(p, out float y) ? y : 0f, p.y);
            BuildingSpec S(string sid) => a.specs.FirstOrDefault(s => s.id == sid);
            Vector2 Front(BuildingSpec s, float outset)
            {
                var f = Quaternion.Euler(0f, s.yaw, 0f) * Vector3.forward;
                return s.position + new Vector2(f.x, f.z) * (s.size.y * 0.5f + outset);
            }
            switch (id)
            {
                case "lake_pergola": return a.pergola.HasValue ? G(a.pergola.Value) : (Vector3?)null;
                case "library_terrace":
                {
                    var s = S("library");
                    if (s == null) return null;
                    var p = Front(s, -2f);
                    return new Vector3(p.x, LibraryBuilding.TerraceHeight, p.y);
                }
                case "sports_stand": return a.sports.HasValue ? G(a.sports.Value) : (Vector3?)null;
                case "cherry_grove": return a.cherry.HasValue ? G(a.cherry.Value) : (Vector3?)null;
                case "south_gate": return a.gate != null ? a.gate.position : (Vector3?)null;
                case "museum_garden": { var s = S("museum"); return s != null ? G(Front(s, 6f)) : (Vector3?)null; }
            }
            return null;
        }

        /// <summary>A point just outside the back of a building, near the corner (alternating left / right).</summary>
        static bool TryBehind(BuildingSpec s, Anchors a, int k, out Vector2 p)
        {
            var rot = Quaternion.Euler(0f, s.yaw, 0f);
            foreach (float outset in new[] { 2.2f, 3.5f, 5f })
                foreach (float side in new[] { k % 2 == 0 ? 0.35f : -0.35f, k % 2 == 0 ? -0.35f : 0.35f, 0f })
                    foreach (bool back in new[] { true, false })
                    {
                        Vector3 local = back
                            ? new Vector3(side * s.size.x, 0f, -(s.size.y * 0.5f + outset))
                            : new Vector3(Mathf.Sign(side == 0f ? 1f : side) * (s.size.x * 0.5f + outset), 0f, -0.25f * s.size.y);
                        var w = rot * local;
                        p = s.position + new Vector2(w.x, w.z);
                        if (Free(p, a, 1.2f) && OnGround(p, out _)) return true;
                    }
            p = default;
            return false;
        }

        static bool Free(Vector2 p, Anchors a, float margin)
        {
            foreach (var s in a.specs) if (OsmCampusBuilder.InsideSpec(p, s, margin)) return false;
            foreach (var w in a.water) if (PolygonUtil.Contains(w, p) || PolygonUtil.DistanceToOutline(w, p) < margin + 1f) return false;
            foreach (var f in a.footprints) if (PolygonUtil.Contains(f, p) || PolygonUtil.DistanceToOutline(f, p) < margin) return false;
            return true;
        }

        /// <summary>Ground under a point (raycast against the campus colliders); false over water / outside.</summary>
        static bool OnGround(Vector2 p, out float y)
        {
            y = 0f;
            if (!Physics.Raycast(new Vector3(p.x, 60f, p.y), Vector3.down, out var hit, 80f, ~0, QueryTriggerInteraction.Ignore)) return false;
            y = hit.point.y;
            return hit.point.y > -0.3f && hit.point.y < 1.5f;
        }

        // ------------------------------------------------------------------ visuals

        delegate void Shape(MeshBuilder3 b);

        static void PageShape(MeshBuilder3 b)
        {
            // A folded old paper page, tilted, plus a tiny ribbon.
            b.Box(new Vector3(0f, 0.02f, 0f), new Vector3(0.32f, 0.012f, 0.42f), Quaternion.Euler(8f, 0f, -6f), 0);
            b.Box(new Vector3(0.02f, 0.035f, -0.05f), new Vector3(0.24f, 0.01f, 0.3f), Quaternion.Euler(-4f, 20f, 5f), 0);
        }

        static void HerbShape(MeshBuilder3 b)
        {
            // A small potted-looking clump: stem + leaves.
            b.Box(new Vector3(0f, 0.18f, 0f), new Vector3(0.03f, 0.36f, 0.03f), Quaternion.identity, 0);
            for (int i = 0; i < 6; i++)
            {
                float ang = i * 60f, h = 0.12f + (i % 3) * 0.08f;
                var r = Quaternion.Euler(0f, ang, 0f);
                b.Box(r * new Vector3(0f, h, 0.09f), new Vector3(0.09f, 0.012f, 0.18f), r * Quaternion.Euler(-25f, 0f, 0f), 0);
            }
        }

        static void Pickup(Transform root, CollectibleService service, string set, string id, Vector2 p, Shape shape, Material mat, Material ring, List<Mesh> meshes)
        {
            OnGround(p, out float y);
            var go = new GameObject($"{set}_{id}");
            go.transform.SetParent(root, false);
            go.transform.position = new Vector3(p.x, y, p.y);
            var visual = new GameObject("Glow").transform;
            visual.SetParent(go.transform, false);
            visual.localPosition = new Vector3(0f, 0.55f, 0f);
            var b = new MeshBuilder3();
            shape(b);
            var mesh = b.ToMesh($"Collect_{set}");
            meshes?.Add(mesh);
            visual.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            visual.gameObject.AddComponent<MeshRenderer>().sharedMaterial = mat;
            // Soft glowing disc on the ground (part of the visual, hidden once found).
            var disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Object.DestroyImmediate(disc.GetComponent<Collider>());
            disc.name = "Ring";
            disc.transform.SetParent(visual, false);
            disc.transform.localPosition = new Vector3(0f, -0.5f, 0f);
            disc.transform.localScale = new Vector3(0.7f, 0.005f, 0.7f);
            disc.GetComponent<Renderer>().sharedMaterial = ring;
            disc.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var c = go.AddComponent<Collectible>();
            c.Configure(service, set, id, visual);
            EditorUtility.SetDirty(c);
        }

        static Material GlowMaterial(string name, Color baseColor, Color emission)
        {
            var m = GreyboxKit.LoadOrCreateMaterial(name, baseColor);
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", emission * 0.8f);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>Tiny oriented-box mesh builder for the collectible models.</summary>
        sealed class MeshBuilder3
        {
            readonly List<Vector3> v = new List<Vector3>();
            readonly List<Vector3> n = new List<Vector3>();
            readonly List<int> t = new List<int>();

            public void Box(Vector3 c, Vector3 s, Quaternion r, int sub)
            {
                Vector3 h = s * 0.5f;
                Vector3 P(float x, float y, float z) => c + r * new Vector3(x * h.x, y * h.y, z * h.z);
                void Face(Vector3 a, Vector3 b, Vector3 cc, Vector3 d, Vector3 nrm)
                {
                    int i = v.Count;
                    v.Add(a); v.Add(b); v.Add(cc); v.Add(d);
                    for (int k = 0; k < 4; k++) n.Add(nrm);
                    if (Vector3.Dot(Vector3.Cross(b - a, cc - a), nrm) >= 0f) t.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
                    else t.AddRange(new[] { i, i + 2, i + 1, i, i + 3, i + 2 });
                }
                Face(P(-1, 1, -1), P(1, 1, -1), P(1, 1, 1), P(-1, 1, 1), r * Vector3.up);
                Face(P(-1, -1, -1), P(-1, -1, 1), P(1, -1, 1), P(1, -1, -1), r * Vector3.down);
                Face(P(-1, -1, -1), P(1, -1, -1), P(1, 1, -1), P(-1, 1, -1), r * Vector3.back);
                Face(P(-1, -1, 1), P(-1, 1, 1), P(1, 1, 1), P(1, -1, 1), r * Vector3.forward);
                Face(P(1, -1, -1), P(1, -1, 1), P(1, 1, 1), P(1, 1, -1), r * Vector3.right);
                Face(P(-1, -1, -1), P(-1, 1, -1), P(-1, 1, 1), P(-1, -1, 1), r * Vector3.left);
            }

            public Mesh ToMesh(string name)
            {
                var m = new Mesh { name = name };
                m.SetVertices(v); m.SetNormals(n); m.SetTriangles(t, 0);
                m.RecalculateBounds();
                return m;
            }
        }
    }
}
