using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace CampusRx.Editor.Campus
{
    /// <summary>
    /// Lakes, rivers and bridges, set a little below the land as on the real campus:
    /// ground with holes where the water is, stone-block bank walls with a granite coping, a muddy bed,
    /// the animated CampusRx/Water surface, and white stone arch bridges (单孔石拱桥 with balustrades)
    /// wherever a road crosses the water (see Reference/樱花大道4.jpeg). Levels and sizes are in OsmCampusConfig.
    /// </summary>
    public static class WaterBuilder
    {
        public struct BridgeSpan
        {
            public Vector2 p0, p1;     // deck ends on the banks
            public float waterT0, waterT1; // part of p0→p1 that is over water (0..1)
            public float width;
            public bool vehicle;       // asphalt road: flatter arch
        }

        public struct Materials
        {
            public Material water, bed, bank, coping, bridge, rail;
        }

        const string StoneDir = GreyboxKit.Root + "/Art/Textures/Stone/";
        const string GroundDir = GreyboxKit.Root + "/Art/Textures/Ground/";

        public static Materials LoadMaterials()
        {
            var water = AssetDatabase.LoadAssetAtPath<Material>(GreyboxKit.Root + "/Art/Materials/M_Water.mat");
            if (water == null)
            {
                water = new Material(Shader.Find("CampusRx/Water")) { name = "M_Water" };
                GreyboxKit.EnsureFolder(GreyboxKit.Root + "/Art/Materials");
                AssetDatabase.CreateAsset(water, GreyboxKit.Root + "/Art/Materials/M_Water.mat");
            }
            return new Materials
            {
                water = water,
                bed = Textured("M_Water_Bed", GroundDir + "T_Ground037", 3f, new Color(0.42f, 0.40f, 0.32f)),
                bank = Textured("M_Water_BankStone", StoneDir + "T_Bricks066", 2f, new Color(0.78f, 0.77f, 0.73f)),
                coping = Textured("M_Water_Coping", StoneDir + "T_Granite005A", 1.5f, new Color(0.92f, 0.91f, 0.88f)),
                bridge = Textured("M_Bridge_Stone", StoneDir + "T_Granite005A", 1.5f, new Color(1.0f, 1.0f, 0.98f)),
                rail = GreyboxKit.LoadOrCreateMaterial("M_Bridge_Rail", new Color(0.90f, 0.89f, 0.86f)),
            };
        }

        /// <summary>Lit material with a tiled photo texture (UVs in metres). Tint comes from ScenePalette if listed.</summary>
        static Material Textured(string name, string texBase, float tileMetres, Color tint)
        {
            var mat = GreyboxKit.LoadOrCreateMaterial(name, tint);
            var albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(texBase + "_Color.jpg");
            var normal = AssetDatabase.LoadAssetAtPath<Texture2D>(texBase + "_Normal.jpg");
            if (normal != null && AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(normal)) is TextureImporter ti && ti.textureType != TextureImporterType.NormalMap)
            {
                ti.textureType = TextureImporterType.NormalMap;
                ti.SaveAndReimport();
            }
            float k = 1f / tileMetres;
            mat.SetTexture("_BaseMap", albedo);
            mat.SetTextureScale("_BaseMap", new Vector2(k, k));
            if (normal != null)
            {
                mat.SetTexture("_BumpMap", normal);
                mat.EnableKeyword("_NORMALMAP");
            }
            mat.SetFloat("_Smoothness", 0.12f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        // ------------------------------------------------------------ ground with holes

        /// <summary>
        /// Flat ground over the whole site except the water: a quadtree that refines to <paramref name="minCell"/>
        /// near the shorelines (the granite coping hides the small steps). UVs in metres.
        /// </summary>
        public static Mesh GroundWithHoles(Vector2 min, Vector2 max, List<List<Vector2>> water, float minCell)
        {
            var edges = new List<(Vector2 a, Vector2 b)>();
            foreach (var w in water)
                for (int i = 0; i < w.Count; i++)
                    edges.Add((w[i], w[(i + 1) % w.Count]));
            var mb = new MeshBuilder();
            float size = Mathf.Max(max.x - min.x, max.y - min.y);
            Cell(mb, new Rect(min.x, min.y, size, size), edges, water, minCell, max);
            return mb.ToMesh("Ground");
        }

        static void Cell(MeshBuilder mb, Rect r, List<(Vector2 a, Vector2 b)> edges, List<List<Vector2>> water, float minCell, Vector2 max)
        {
            if (r.xMin >= max.x || r.yMin >= max.y) return;
            var mine = edges.Where(e => SegmentHitsRect(e.a, e.b, r)).ToList();
            if (mine.Count == 0 || r.width <= minCell)
            {
                if (water.Any(w => PolygonUtil.Contains(w, r.center))) return;
                var rr = Rect.MinMaxRect(r.xMin, r.yMin, Mathf.Min(r.xMax, max.x), Mathf.Min(r.yMax, max.y));
                mb.AddQuad(new Vector3(rr.xMin, 0f, rr.yMin), new Vector3(rr.xMin, 0f, rr.yMax), new Vector3(rr.xMax, 0f, rr.yMax), new Vector3(rr.xMax, 0f, rr.yMin), Vector3.up);
                return;
            }
            float h = r.width * 0.5f;
            Cell(mb, new Rect(r.xMin, r.yMin, h, h), mine, water, minCell, max);
            Cell(mb, new Rect(r.xMin + h, r.yMin, h, h), mine, water, minCell, max);
            Cell(mb, new Rect(r.xMin, r.yMin + h, h, h), mine, water, minCell, max);
            Cell(mb, new Rect(r.xMin + h, r.yMin + h, h, h), mine, water, minCell, max);
        }

        /// <summary>Liang–Barsky clip test: does segment a→b touch rect r?</summary>
        static bool SegmentHitsRect(Vector2 a, Vector2 b, Rect r)
        {
            float t0 = 0f, t1 = 1f;
            Vector2 d = b - a;
            bool Clip(float p, float q)
            {
                if (Mathf.Abs(p) < 1e-7f) return q >= 0f;
                float t = q / p;
                if (p < 0f) { if (t > t1) return false; if (t > t0) t0 = t; }
                else { if (t < t0) return false; if (t < t1) t1 = t; }
                return true;
            }
            return Clip(-d.x, a.x - r.xMin) && Clip(d.x, r.xMax - a.x) && Clip(-d.y, a.y - r.yMin) && Clip(d.y, r.yMax - a.y);
        }

        // ------------------------------------------------------------ water bodies

        /// <summary>Surface, bed, stone banks with coping. <paramref name="openings"/> are bank gaps under bridges.</summary>
        public static void BuildWater(Transform root, List<(string name, List<Vector2> pts)> water, OsmCampusConfig config,
            Materials mats, List<Mesh> meshes)
        {
            float level = config.waterLevel, bed = config.waterLevel - config.waterDepth;
            var surface = new MeshBuilder();
            var bedMb = new MeshBuilder();
            var banks = new MeshBuilder();
            var coping = new MeshBuilder();
            foreach (var w in water)
            {
                surface.AddFlatPolygon(w.pts, level);
                bedMb.AddFlatPolygon(w.pts, bed);
                float u = 0f;
                for (int e = 0; e < w.pts.Count; e++)
                {
                    Vector2 a = w.pts[e], b = w.pts[(e + 1) % w.pts.Count];
                    float len = Vector2.Distance(a, b);
                    if (len < 0.01f) continue;
                    Vector2 dir = (b - a) / len, n = new Vector2(-dir.y, dir.x);
                    if (!PolygonUtil.Contains(w.pts, (a + b) * 0.5f + n * 0.3f)) n = -n; // n points into the water
                    Vector3 into = new Vector3(n.x, 0f, n.y);
                    float c = config.bankCopingWidth;
                    float top = config.bankCopingHeight;
                    // Wall face (towards the water), from the bed to the coping, set back by half the coping.
                    Vector2 wa = a + n * c * 0.5f, wb = b + n * c * 0.5f;
                    banks.AddQuadUV(V(wa, bed), V(wb, bed), V(wb, top), V(wa, top), into,
                        new Vector2(u, bed), new Vector2(u + len, bed), new Vector2(u + len, top), new Vector2(u, top));
                    // Granite coping strip over the shoreline (hides the ground quadtree steps).
                    Vector2 la = a - n * c * 0.5f, lb = b - n * c * 0.5f;
                    coping.AddQuad(V(la, top), V(lb, top), V(wb, top), V(wa, top), Vector3.up);
                    u += len;
                }
            }
            OsmCampusBuilder.AddMeshObject(root, "Water_Bed", bedMb.ToMesh("Water_Bed"), mats.bed, meshes, collider: false);
            OsmCampusBuilder.AddMeshObject(root, "Water_Banks", banks.ToMesh("Water_Banks"), mats.bank, meshes, collider: false);
            OsmCampusBuilder.AddMeshObject(root, "Water_Coping", coping.ToMesh("Water_Coping"), mats.coping, meshes, collider: false);
            OsmCampusBuilder.AddMeshObject(root, "Water_Surface", surface.ToMesh("Water_Surface"), mats.water, meshes, collider: false);
            var s = root.Find("Water_Surface");
            if (s != null) s.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        static Vector3 V(Vector2 p, float y) => new Vector3(p.x, y, p.y);

        /// <summary>
        /// White portal-frame pergola (廊架) running from the bank out over a lakeside platform (亲水平台),
        /// Reference/图书馆镜湖2.jpeg (left) and 图书馆和镜湖.png. Placed on the shore across the lake from
        /// <paramref name="facing"/> (the library), where there is open water in front.
        /// </summary>
        public static List<Vector2> BuildLakePergola(Transform parent, List<Vector2> lake, Vector2 facing, OsmCampusConfig config, Materials mats, List<Mesh> meshes)
        {
            if (lake == null || lake.Count < 3) return null;
            // Shore edge whose inward normal points best at the library across the water, with open water in front.
            int best = -1; float bestScore = float.MinValue;
            for (int i = 0; i < lake.Count; i++)
            {
                Vector2 e0 = lake[i], e1 = lake[(i + 1) % lake.Count];
                if (Vector2.Distance(e0, e1) < 1f) continue;
                Vector2 mid = (e0 + e1) * 0.5f, dir = (e1 - e0).normalized, nn = new Vector2(-dir.y, dir.x);
                if (!PolygonUtil.Contains(lake, mid + nn * 0.5f)) nn = -nn;
                bool open = true;
                for (float k = 3f; k <= 18f && open; k += 3f) open = PolygonUtil.Contains(lake, mid + nn * k);
                if (!open) continue;
                Vector2 toLib = facing - mid;
                float score = Vector2.Dot(nn, toLib.normalized) * 100f + toLib.magnitude * 0.2f;
                if (score > bestScore) { bestScore = score; best = i; }
            }
            if (best < 0) return null;
            Vector2 a = lake[best], b = lake[(best + 1) % lake.Count];
            Vector2 shore = (a + b) * 0.5f, along = (b - a).normalized, n = new Vector2(-along.y, along.x);
            if (!PolygonUtil.Contains(lake, shore + n * 0.5f)) n = -n; // n → water
            float outW = config.pergolaPlatformDepth, inL = config.pergolaLength - outW, halfW = config.pergolaWidth * 0.5f;
            Vector3 N = new Vector3(n.x, 0f, n.y), S = new Vector3(along.x, 0f, along.y), O = new Vector3(shore.x, 0f, shore.y);
            Vector3 P(float s, float lateral, float y) => O + N * s + S * lateral + Vector3.up * y;

            var deck = new MeshBuilder();
            var frame = new MeshBuilder();
            // Platform over the water: a slab with a stone apron down to the bed.
            float top = 0.06f, bed = config.waterLevel - config.waterDepth;
            deck.AddQuad(P(-0.5f, -halfW - 0.6f, top), P(-0.5f, halfW + 0.6f, top), P(outW, halfW + 0.6f, top), P(outW, -halfW - 0.6f, top), Vector3.up);
            foreach (var (p0, p1, outward) in new[]
            {
                (P(outW, -halfW - 0.6f, 0f), P(outW, halfW + 0.6f, 0f), N),
                (P(0f, halfW + 0.6f, 0f), P(outW, halfW + 0.6f, 0f), S),
                (P(outW, -halfW - 0.6f, 0f), P(0f, -halfW - 0.6f, 0f), -S),
            })
                frame.AddQuad(p0 + Vector3.up * bed, p1 + Vector3.up * bed, p1 + Vector3.up * top, p0 + Vector3.up * top, outward);
            // Portal frames every pergolaSpacing from inland to the platform edge, tied by two top beams.
            float h = config.pergolaHeight, sp = Mathf.Max(1.2f, config.pergolaSpacing);
            Quaternion rot = Quaternion.LookRotation(N, Vector3.up);
            int count = Mathf.Max(2, Mathf.RoundToInt(config.pergolaLength / sp) + 1);
            for (int i = 0; i < count; i++)
            {
                float s = -inL + config.pergolaLength * i / (count - 1);
                foreach (float lat in new[] { -halfW, halfW })
                    frame.AddOrientedBox(P(s, lat, h * 0.5f), new Vector3(0.32f, h, 0.32f), rot);
                frame.AddOrientedBox(P(s, 0f, h - 0.2f), new Vector3(config.pergolaWidth + 0.6f, 0.4f, 0.32f), rot);
            }
            foreach (float lat in new[] { -halfW * 0.5f, halfW * 0.5f })
                frame.AddOrientedBox(P(-inL * 0.5f + outW * 0.5f, lat, h + 0.15f), new Vector3(0.22f, 0.3f, config.pergolaLength + 1.2f), rot);

            var root = new GameObject("Lake_Pergola").transform;
            root.SetParent(parent, false);
            OsmCampusBuilder.AddMeshObject(root, "Platform", deck.ToMesh("Pergola_Platform"), mats.bridge, meshes, collider: true);
            OsmCampusBuilder.AddMeshObject(root, "Frames", frame.ToMesh("Pergola_Frames"), mats.rail, meshes, collider: false);
            var fr = root.Find("Frames");
            if (fr != null) fr.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.On;
            // The frame mesh has no collider (it includes the apron under the deck); posts get box colliders so the
            // player walks between them, not through them.
            var posts = new GameObject("Post_Colliders").transform;
            posts.SetParent(root, false);
            for (int i = 0; i < count; i++)
            {
                float s = -inL + config.pergolaLength * i / (count - 1);
                foreach (float lat in new[] { -halfW, halfW })
                {
                    var post = new GameObject("Post").transform;
                    post.SetParent(posts, false);
                    post.SetPositionAndRotation(P(s, lat, h * 0.5f), rot);
                    post.gameObject.AddComponent<BoxCollider>().size = new Vector3(0.32f, h, 0.32f);
                    post.gameObject.isStatic = true;
                }
            }
            // Footprint (with a margin) so trees and props keep clear of it.
            Vector2 F(float s, float lat) { var p = P(s, lat, 0f); return new Vector2(p.x, p.z); }
            float g = 2f;
            return new List<Vector2> { F(-inL - g, -halfW - g), F(-inL - g, halfW + g), F(outW + g, halfW + g), F(outW + g, -halfW - g) };
        }

        // ------------------------------------------------------------ bridges

        /// <summary>Deck height above the road ends at position s ∈ [-L/2, L/2] (smooth hump, flat ends).</summary>
        const float ArchSink = 0.35f; // fraction of the arch radius below the water

        static float Deck(float s, float halfLen, float rise) => rise * 0.5f * (1f + Mathf.Cos(Mathf.PI * Mathf.Clamp(s / halfLen, -1f, 1f)));

        public static void BuildBridge(Transform parent, int index, BridgeSpan span, OsmCampusConfig config, Materials mats,
            float roadHeight, List<Mesh> meshes)
        {
            Vector2 d2 = span.p1 - span.p0;
            float len = d2.magnitude;
            if (len < 1f) return;
            Vector2 dir2 = d2 / len, side2 = new Vector2(-dir2.y, dir2.x);
            Vector3 dir = new Vector3(dir2.x, 0f, dir2.y), side = new Vector3(side2.x, 0f, side2.y);
            Vector2 mid2 = (span.p0 + span.p1) * 0.5f;
            Vector3 mid = new Vector3(mid2.x, roadHeight, mid2.y);
            float halfLen = len * 0.5f;
            bool flat = span.vehicle || span.width >= config.flatBridgeMinWidth;
            // Footway arches vary a little per bridge (steeper or flatter humps) so they don't all look alike.
            float vary = Mathf.Lerp(0.8f, 1.25f, Mathf.Repeat(index * 0.618034f + 0.21f, 1f));
            float rise = flat ? 0.3f : config.bridgeRiseFootway * vary;
            rise = Mathf.Min(rise, len * 0.22f);
            float halfW = span.width * 0.5f + 0.15f; // deck a little wider than the path (parapet base)
            float level = config.waterLevel, bed = config.waterLevel - config.waterDepth - 0.2f;
            float waterSpan = (span.waterT1 - span.waterT0) * len;
            // Segmental arch whose springing is under the water line, so the opening spans most of the river.
            float headroom = roadHeight + rise - config.bridgeDeckThickness - level;
            float archR = Mathf.Max(0.6f, Mathf.Min(waterSpan * 0.5f, headroom / (1f - ArchSink)));
            float spring = level - archR * ArchSink;
            // Arch centre along the deck: middle of the water part.
            float archC = ((span.waterT0 + span.waterT1) * 0.5f - 0.5f) * len;

            Vector3 At(float s, float off, float y) => new Vector3(mid.x, 0f, mid.z) + dir * s + side * off + Vector3.up * y;

            var body = new MeshBuilder();
            var deck = new MeshBuilder();
            int n = Mathf.Max(8, Mathf.CeilToInt(len / 0.25f));
            for (int k = 0; k < n; k++)
            {
                float s0 = -halfLen + len * k / n, s1 = -halfLen + len * (k + 1) / n;
                float y0 = roadHeight + Deck(s0, halfLen, rise), y1 = roadHeight + Deck(s1, halfLen, rise);
                float b0 = flat ? y0 - 0.7f : Bottom(s0 - archC, archR, spring, bed), b1 = flat ? y1 - 0.7f : Bottom(s1 - archC, archR, spring, bed);
                // Walkable deck top (UV world xz).
                deck.AddQuad(At(s0, -halfW, y0), At(s0, halfW, y0), At(s1, halfW, y1), At(s1, -halfW, y1), Vector3.up);
                // Spandrel faces on both sides: from the arch (or the bed) up to the deck.
                foreach (float sg in new[] { -1f, 1f })
                {
                    float off = halfW * sg;
                    body.AddQuadUV(At(s0, off, b0), At(s1, off, b1), At(s1, off, y1), At(s0, off, y0), side * sg,
                        new Vector2(s0, b0), new Vector2(s1, b1), new Vector2(s1, y1), new Vector2(s0, y0));
                }
                // Arch underside (intrados) inside the opening.
                if (flat) // slab underside
                    body.AddQuadUV(At(s0, -halfW, b0), At(s1, -halfW, b1), At(s1, halfW, b1), At(s0, halfW, b0), Vector3.down,
                        new Vector2(s0, -halfW), new Vector2(s1, -halfW), new Vector2(s1, halfW), new Vector2(s0, halfW));
                else if (Mathf.Abs(s0 - archC) < archR && Mathf.Abs(s1 - archC) < archR)
                {
                    Vector3 centre0 = At(s0, 0f, spring), centre1 = At(s1, 0f, spring);
                    Vector3 inward = ((centre0 + centre1) * 0.5f - At((s0 + s1) * 0.5f, 0f, (b0 + b1) * 0.5f)).normalized;
                    body.AddQuadUV(At(s0, -halfW, b0), At(s0, halfW, b0), At(s1, halfW, b1), At(s1, -halfW, b1), inward,
                        new Vector2(s0, -halfW), new Vector2(s0, halfW), new Vector2(s1, halfW), new Vector2(s1, -halfW));
                }
                // Deck edge band (the thin strip under the balustrade) on both sides is part of the spandrel.
            }
            if (flat) // piers in the water every ~7 m
            {
                int piers = Mathf.Max(1, Mathf.RoundToInt(waterSpan / 7f));
                for (int i = 1; i <= piers; i++)
                {
                    float s = archC - waterSpan * 0.5f + waterSpan * i / (piers + 1);
                    float under = roadHeight + Deck(s, halfLen, rise) - 0.7f;
                    var c = At(s, 0f, (under + bed) * 0.5f);
                    body.AddOrientedBox(c, new Vector3(halfW * 1.6f, under - bed, 0.8f), Quaternion.LookRotation(dir, Vector3.up) * Quaternion.Euler(0f, 90f, 0f));
                }
            }
            // Balustrade: posts (望柱) with caps and panels (栏板) between them, following the deck slope.
            float spacing = Mathf.Max(0.8f, config.bridgePostSpacing);
            int posts = Mathf.Max(2, Mathf.RoundToInt(len / spacing) + 1);
            float h = config.bridgeRailHeight;
            var rails = new MeshBuilder();
            foreach (float sg in new[] { -1f, 1f })
            {
                float off = (halfW - 0.12f) * sg;
                Vector3 prev = Vector3.zero;
                for (int i = 0; i < posts; i++)
                {
                    float s = -halfLen + len * i / (posts - 1);
                    var foot = At(s, off, roadHeight + Deck(s, halfLen, rise));
                    rails.AddBox(foot + Vector3.up * h * 0.5f, new Vector3(0.22f, h, 0.22f));
                    rails.AddBox(foot + Vector3.up * (h + 0.09f), new Vector3(0.26f, 0.18f, 0.26f));
                    if (i > 0)
                    {
                        var delta = foot - prev;
                        var rot = Quaternion.LookRotation(delta.normalized, Vector3.up);
                        var c = (foot + prev) * 0.5f + Vector3.up * (h * 0.38f);
                        rails.AddOrientedBox(c, new Vector3(0.09f, h * 0.62f, Mathf.Max(0.05f, delta.magnitude - 0.2f)), rot);
                    }
                    prev = foot;
                }
            }
            var root = new GameObject($"Bridge_{index}").transform;
            root.SetParent(parent, false);
            OsmCampusBuilder.AddMeshObject(root, "Deck", deck.ToMesh($"Bridge_{index}_Deck"), mats.bridge, meshes, collider: true);
            OsmCampusBuilder.AddMeshObject(root, "Body", body.ToMesh($"Bridge_{index}_Body"), mats.bridge, meshes, collider: false);
            OsmCampusBuilder.AddMeshObject(root, "Balustrade", rails.ToMesh($"Bridge_{index}_Rails"), mats.rail, meshes, collider: false);
            var railR = root.Find("Balustrade");
            if (railR != null) railR.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.On;
            var bodyR = root.Find("Body");
            if (bodyR != null) bodyR.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.On;
            // Invisible side walls so nobody walks off the bridge (and NavMesh keeps to the deck).
            float wallH = roadHeight + rise + 1.4f;
            OsmCampusBuilder.Wall(root, "Guard_L", span.p0 + side2 * (halfW + 0.05f), span.p1 + side2 * (halfW + 0.05f), wallH, 0.2f, null);
            OsmCampusBuilder.Wall(root, "Guard_R", span.p0 - side2 * (halfW + 0.05f), span.p1 - side2 * (halfW + 0.05f), wallH, 0.2f, null);
        }

        /// <summary>Bottom of the bridge body at s (relative to the arch centre): the arch curve or the bed.</summary>
        static float Bottom(float s, float r, float springLine, float bed)
        {
            if (Mathf.Abs(s) >= r) return bed;
            return springLine + Mathf.Sqrt(r * r - s * s);
        }
    }
}
