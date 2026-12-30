using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace CampusRx.Editor.Campus
{
    /// <summary>
    /// The rest of the sports quarter (Reference/完整地图.jpg): the tennis row north of the track (6 courts, nets, a
    /// chain-link cage), the 5-a-side pitch of the Sports Complex east of it, a chain-link fence around the track
    /// (gaps at both bends and mid back straight; the stand closes its own side) and the 游泳馆 over the OSM pool.
    /// </summary>
    internal static partial class SportsGroundBuilder
    {
        const string ChainTexPath = GreyboxKit.Root + "/Art/Textures/T_ChainLink.png";
        const float FenceH = 2.4f, CageH = 3.4f, PostStep = 3f;

        /// <summary>Pitches that are neither the main pitch nor a basketball court: tennis rows and small football pitches.</summary>
        static void BuildOtherPitches(Transform root, List<List<Vector2>> pitches, List<Vector2> main, Mats mats, List<Mesh> meshes, List<List<Vector2>> footprints)
        {
            var fence = new FenceKit();
            int tennis = 0, small = 0;
            foreach (var p in pitches)
            {
                if (p == main) continue;
                PolygonUtil.OrientedBox(p, out var cen, out var axis, out var size);
                if (size.y > size.x) { axis = new Vector2(-axis.y, axis.x); size = new Vector2(size.y, size.x); }
                var f = new Frame { c = cen, a = axis, r = new Vector2(axis.y, -axis.x) };
                if (size.x / size.y >= 2.2f && size.x >= 25f && size.y >= 8f)
                {
                    tennis += TennisRow(root, f, size.x, size.y, mats, meshes, fence);
                    footprints.Add(Rect(f, size.x * 0.5f + 1.5f, size.y * 0.5f + 1.5f));
                }
                else if (size.x >= 20f && size.x <= 70f && size.y >= 12f)
                {
                    SmallPitch(root, f, size.x, size.y, mats, meshes, fence);
                    footprints.Add(Rect(f, size.x * 0.5f + 2f, size.y * 0.5f + 2f));
                    small++;
                }
            }
            fence.Emit(root, "PitchFences", meshes);
            Debug.Log($"[Campus Rx] Sports venues: {tennis} tennis courts, {small} small football pitches.");
        }

        /// <summary>A row of tennis courts across the strip (each court's long axis along the strip's short side).</summary>
        static int TennisRow(Transform root, Frame f, float len, float wid, Mats mats, List<Mesh> meshes, FenceKit fence)
        {
            var surround = new MeshBuilder();
            var courts = new MeshBuilder();
            var lines = new MeshBuilder();
            var posts = new MeshBuilder();
            var nets = new MeshBuilder();
            float hl = len * 0.5f, hw = wid * 0.5f;
            surround.AddFlatPolygon(new List<Vector2> { f.P(-hl, -hw), f.P(hl, -hw), f.P(hl, hw), f.P(-hl, hw) }, TurfY);
            int n = Mathf.Max(1, Mathf.RoundToInt(len / (wid * 0.55f)));
            float cell = len / n;
            float cl = wid * 0.80f;                              // court length (across the strip)
            float cw = Mathf.Min(cell * 0.80f, cl / 2.17f);       // doubles width (real 23.77 x 10.97)
            var q = Quaternion.LookRotation(new Vector3(f.a.x, 0f, f.a.y));
            for (int i = 0; i < n; i++)
            {
                float u = -hl + cell * (i + 0.5f);
                // Court frame: long axis along f.r.
                var g = new Frame { c = f.P(u, 0f), a = f.r, r = -f.a };
                float a = cl * 0.5f, b = cw * 0.5f, bs = b * 8.23f / 10.97f, sv = a * 6.40f / 11.885f;
                courts.AddFlatPolygon(new List<Vector2> { g.P(-a - 0.8f, -b - 0.6f), g.P(a + 0.8f, -b - 0.6f), g.P(a + 0.8f, b + 0.6f), g.P(-a - 0.8f, b + 0.6f) }, StripeY);
                Rect(lines, g, 0f, 0f, a, b, LineY);
                lines.AddSegment(g.P(-a, -bs), g.P(a, -bs), 0.06f, LineY);
                lines.AddSegment(g.P(-a, bs), g.P(a, bs), 0.06f, LineY);
                lines.AddSegment(g.P(-sv, -bs), g.P(-sv, bs), 0.06f, LineY);
                lines.AddSegment(g.P(sv, -bs), g.P(sv, bs), 0.06f, LineY);
                lines.AddSegment(g.P(-sv, 0f), g.P(sv, 0f), 0.06f, LineY);
                foreach (float s in new[] { -1f, 1f }) lines.AddSegment(g.P(s * a, 0f), g.P(s * (a - 0.3f), 0f), 0.06f, LineY);
                // Net across the middle: posts, chain-link-textured net, white tape.
                Vector2 n0 = g.P(0f, -b - 0.45f), n1 = g.P(0f, b + 0.45f);
                foreach (var np in new[] { n0, n1 }) posts.AddOrientedBox(new Vector3(np.x, 0.53f, np.y), new Vector3(0.08f, 1.07f, 0.08f), q);
                FenceKit.Panel(nets, n0, n1, 0.05f, 0.95f);
                posts.AddOrientedBox(V((n0 + n1) * 0.5f, 0.95f), new Vector3(0.05f, 0.06f, Vector2.Distance(n0, n1)), Quaternion.LookRotation(new Vector3(n1.x - n0.x, 0f, n1.y - n0.y)));
            }
            OsmCampusBuilder.AddMeshObject(root, "Tennis_Surround", surround.ToMesh("TennisSurround"), Mat("M_Sports_TennisSurround", new Color(0.62f, 0.32f, 0.28f)), meshes, collider: false);
            OsmCampusBuilder.AddMeshObject(root, "Tennis_Courts", courts.ToMesh("TennisCourts"), Mat("M_Sports_TennisCourt", new Color(0.26f, 0.50f, 0.36f)), meshes, collider: false);
            OsmCampusBuilder.AddMeshObject(root, "Tennis_Lines", lines.ToMesh("TennisLines"), mats.line, meshes, collider: false);
            OsmCampusBuilder.AddMeshObject(root, "Tennis_Posts", posts.ToMesh("TennisPosts"), mats.metal, meshes, collider: false);
            OsmCampusBuilder.AddMeshObject(root, "Tennis_Nets", nets.ToMesh("TennisNets"), ChainMaterial("M_Sports_Net", new Color(0.12f, 0.13f, 0.14f)), meshes, collider: false);
            // Cage around the row, gate in the middle of the long side that faces the track's side (-r).
            var c = new[] { f.P(-hl, -hw), f.P(hl, -hw), f.P(hl, hw), f.P(-hl, hw) };
            fence.Line(c[1], c[2], CageH); fence.Line(c[2], c[3], CageH); fence.Line(c[3], c[0], CageH);
            fence.Line(c[0], f.P(-2f, -hw), CageH); fence.Line(f.P(2f, -hw), c[1], CageH);
            return n;
        }

        /// <summary>5-a-side pitch: turf with stripes, markings, small goals, a low fence with a gate on each long side.</summary>
        static void SmallPitch(Transform root, Frame f, float len, float wid, Mats mats, List<Mesh> meshes, FenceKit fence)
        {
            float hl = len * 0.5f, hw = wid * 0.5f;
            var turf = new MeshBuilder();
            turf.AddFlatPolygon(new List<Vector2> { f.P(-hl, -hw), f.P(hl, -hw), f.P(hl, hw), f.P(-hl, hw) }, TurfY);
            var stripes = new MeshBuilder();
            for (int i = 0; i < 8; i += 2)
            {
                float u0 = -hl + len * i / 8f, u1 = u0 + len / 8f;
                stripes.AddFlatPolygon(new List<Vector2> { f.P(u0, -hw), f.P(u1, -hw), f.P(u1, hw), f.P(u0, hw) }, StripeY);
            }
            var lines = new MeshBuilder();
            float il = hl - 1f, iw = hw - 1f;
            Rect(lines, f, 0f, 0f, il, iw, LineY);
            lines.AddSegment(f.P(0f, -iw), f.P(0f, iw), LineWidth, LineY);
            Ring(lines, f, 0f, iw * 0.25f - 0.05f, iw * 0.25f + 0.05f, LineY);
            foreach (float su in new[] { -1f, 1f }) Rect(lines, f, su * (il - il * 0.12f), 0f, il * 0.12f, iw * 0.45f, LineY);
            var goals = new MeshBuilder();
            var q = f.Rot;
            const float gw = 3f, gh = 2f, gd = 1f;
            foreach (float su in new[] { -1f, 1f })
            {
                float u = su * il;
                foreach (float sv in new[] { -1f, 1f })
                {
                    goals.AddOrientedBox(f.W(u, sv * gw * 0.5f, gh * 0.5f), new Vector3(0.08f, gh, 0.08f), q);
                    goals.AddOrientedBox(f.W(u + su * gd * 0.5f, sv * gw * 0.5f, 0.03f), new Vector3(0.05f, 0.05f, gd), q);
                }
                goals.AddOrientedBox(f.W(u, 0f, gh), new Vector3(gw + 0.08f, 0.08f, 0.08f), q);
            }
            OsmCampusBuilder.AddMeshObject(root, "Pitch5_Turf", turf.ToMesh("Pitch5Turf"), mats.turf, meshes, collider: false);
            OsmCampusBuilder.AddMeshObject(root, "Pitch5_Stripes", stripes.ToMesh("Pitch5Stripes"), mats.turfStripe, meshes, collider: false);
            OsmCampusBuilder.AddMeshObject(root, "Pitch5_Lines", lines.ToMesh("Pitch5Lines"), mats.line, meshes, collider: false);
            OsmCampusBuilder.AddMeshObject(root, "Pitch5_Goals", goals.ToMesh("Pitch5Goals"), mats.line, meshes, collider: true);
            var c = new[] { f.P(-hl, -hw), f.P(hl, -hw), f.P(hl, hw), f.P(-hl, hw) };
            fence.Line(c[1], c[2], CageH); fence.Line(c[3], c[0], CageH);
            foreach (int k in new[] { 0, 2 })
            {
                Vector2 a = c[k], b = c[k + 1], m = (a + b) * 0.5f, d = (b - a).normalized;
                fence.Line(a, m - d * 1.5f, CageH); fence.Line(m + d * 1.5f, b, CageH);
            }
        }

        /// <summary>Chain-link fence round the track at radius R: both bends and the back straight, with gaps at the bend
        /// apexes and mid back straight; the grandstand side straight is left to the stand.</summary>
        static void TrackFence(Transform root, Frame f, float L, float R, float standSide, List<Mesh> meshes)
        {
            var fence = new FenceKit();
            var ring = Outline(f, L, R);
            const float gate = 2.2f; // half width of each gap
            var gaps = new[] { f.P(L + R, 0f), f.P(-L - R, 0f), f.P(0f, -standSide * R) };
            for (int i = 0; i < ring.Count; i++)
            {
                Vector2 a = ring[i], b = ring[(i + 1) % ring.Count], m = (a + b) * 0.5f;
                float u = Vector2.Dot(m - f.c, f.a), v = Vector2.Dot(m - f.c, f.r);
                if (Mathf.Abs(u) < L && v * standSide > 0f) continue; // the stand's straight
                if (gaps.Any(g => Vector2.Distance(g, m) < gate)) continue;
                fence.Line(a, b, FenceH);
            }
            fence.Emit(root, "TrackFence", meshes);
        }

        /// <summary>游泳馆: a hall over the OSM pool, glazed band, shallow barrel roof, entrance + sign on the campus side.</summary>
        static void Natatorium(Transform root, OsmCampusData data, float ps, Mats mats, List<List<Vector2>> footprints)
        {
            foreach (var pool in data.areas.Where(x => x.kind == "pool"))
            {
                var poly = Scaled(pool.pts, ps);
                PolygonUtil.OrientedBox(poly, out var cen, out var axis, out var size);
                if (size.y > size.x) { axis = new Vector2(-axis.y, axis.x); size = new Vector2(size.y, size.x); }
                if (size.x < 8f) continue;
                float D = size.x + 10f, W = size.y + 10f, H = 8.5f;
                var hall = new GameObject("Natatorium").transform;
                hall.SetParent(root, false);
                hall.position = new Vector3(cen.x, 0f, cen.y);
                // Local +Z along the long axis; the entrance side (local -X or +X) faces west, towards campus.
                var right = new Vector2(axis.y, -axis.x);
                if (right.x < 0f) axis = -axis; // local +X = right → east, so the -X entrance side faces west
                hall.rotation = Quaternion.LookRotation(new Vector3(axis.x, 0f, axis.y));
                var wall = Mat("M_Pool_Wall", new Color(0.88f, 0.89f, 0.90f));
                var trim = Mat("M_Pool_Trim", new Color(0.18f, 0.45f, 0.70f));
                var glass = GreyboxKit.LoadOrCreateMaterial("M_Shop_Glass", new Color(0.62f, 0.76f, 0.82f));
                var roof = Mat("M_Pool_Roof", new Color(0.78f, 0.80f, 0.82f));
                float hx = W * 0.5f, hz = D * 0.5f, t = 0.3f;
                for (int s = -1; s <= 1; s += 2)
                {
                    // Long sides: plinth, glazed band with mullions, fascia.
                    GreyboxKit.LocalBlock(hall, "Wall_Base", new Vector3(s * hx, 0.6f, 0f), new Vector3(t, 1.2f, D), wall);
                    GreyboxKit.LocalBlock(hall, "Glass", new Vector3(s * hx, 3.6f, 0f), new Vector3(0.08f, 4.8f, D - 0.6f), glass);
                    for (float z = -hz + 2f; z < hz - 1f; z += 3f)
                        GreyboxKit.LocalBlock(hall, "Mullion", new Vector3(s * (hx + 0.06f), 3.6f, z), new Vector3(0.12f, 4.8f, 0.14f), trim, collider: false);
                    GreyboxKit.LocalBlock(hall, "Fascia", new Vector3(s * hx, 6.75f, 0f), new Vector3(t + 0.1f, 1.5f, D + 0.2f), wall);
                    GreyboxKit.LocalBlock(hall, "Band", new Vector3(s * (hx + 0.12f), 6.2f, 0f), new Vector3(0.06f, 0.35f, D), trim, collider: false);
                    // Gable ends: solid walls up to the roof springing.
                    GreyboxKit.LocalBlock(hall, "End", new Vector3(0f, 3.75f, s * hz), new Vector3(W, 7.5f, t), wall);
                }
                // Shallow barrel roof across the short span (8 flat strips along an arc rising 2.4 m).
                const int Seg = 8;
                for (int i = 0; i < Seg; i++)
                {
                    float a0 = Mathf.Lerp(-1f, 1f, i / (float)Seg), a1 = Mathf.Lerp(-1f, 1f, (i + 1) / (float)Seg);
                    Vector2 p0 = new Vector2(a0 * (hx + 0.4f), 7.5f + 2.4f * (1f - a0 * a0)), p1 = new Vector2(a1 * (hx + 0.4f), 7.5f + 2.4f * (1f - a1 * a1));
                    var mid = (p0 + p1) * 0.5f;
                    var strip = GreyboxKit.LocalBlock(hall, "Roof", new Vector3(mid.x, mid.y, 0f), new Vector3(Vector2.Distance(p0, p1) + 0.05f, 0.2f, D + 0.6f), roof).transform;
                    strip.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(p1.y - p0.y, p1.x - p0.x) * Mathf.Rad2Deg);
                    // Gable infill above the end walls.
                    for (int s = -1; s <= 1; s += 2)
                        GreyboxKit.LocalBlock(hall, "Gable", new Vector3(mid.x, 7.5f + (mid.y - 7.5f) * 0.5f, s * hz), new Vector3(Vector2.Distance(p0, p1), Mathf.Max(0.05f, mid.y - 7.5f), t), wall, collider: false);
                }
                // Entrance on the -X side (west): canopy, doors, sign.
                GreyboxKit.LocalBlock(hall, "Canopy", new Vector3(-hx - 1.5f, 3.2f, 0f), new Vector3(3f, 0.25f, 8f), trim, collider: false);
                GreyboxKit.LocalBlock(hall, "Doors", new Vector3(-hx - 0.06f, 1.4f, 0f), new Vector3(0.06f, 2.8f, 4f), Mat("M_Pool_Door", new Color(0.20f, 0.24f, 0.28f)), collider: false);
                foreach (float z in new[] { -3.8f, 3.8f })
                    GreyboxKit.LocalBlock(hall, "Canopy_Post", new Vector3(-hx - 2.8f, 1.6f, z), new Vector3(0.2f, 3.2f, 0.2f), trim);
                CanteenExterior.Sign(hall, "Sign", "sports.pool.sign", new Vector3(-hx - 0.3f, 5.3f, 0f), 90f, 1.1f, new Color(0.18f, 0.45f, 0.70f), sans: true);
                GreyboxKit.LocalBlock(hall, "Apron", new Vector3(-hx - 3f, 0.02f, 0f), new Vector3(6f, 0.04f, 10f), GreyboxKit.LoadOrCreateMaterial("M_Clinic_Path", new Color(0.62f, 0.61f, 0.58f)), collider: false);
                var fr = new Frame { c = cen, a = axis, r = new Vector2(axis.y, -axis.x) };
                footprints.Add(Rect(fr, hz + 1f, hx + 4f));
                Debug.Log($"[Campus Rx] Natatorium {W:0} x {D:0} m at {cen}.");
            }
        }

        static Material Mat(string name, Color c) => GreyboxKit.LoadOrCreateMaterial(name, c);

        /// <summary>Chain-link fencing: posts every few metres, a top rail, mesh panels (alpha-cut, both faces) and thin box colliders.</summary>
        sealed class FenceKit
        {
            readonly MeshBuilder posts = new MeshBuilder(), mesh = new MeshBuilder();
            readonly List<(Vector2 a, Vector2 b, float h)> pieces = new List<(Vector2, Vector2, float)>();

            public void Line(Vector2 a, Vector2 b, float h)
            {
                float len = Vector2.Distance(a, b);
                if (len < 0.3f) return;
                var dir = (b - a) / len;
                var rot = Quaternion.LookRotation(new Vector3(dir.x, 0f, dir.y));
                int bays = Mathf.Max(1, Mathf.RoundToInt(len / PostStep));
                for (int i = 0; i <= bays; i++)
                {
                    var p = a + dir * (len * i / bays);
                    posts.AddOrientedBox(new Vector3(p.x, h * 0.5f, p.y), new Vector3(0.07f, h, 0.07f), rot);
                }
                posts.AddOrientedBox(V((a + b) * 0.5f, h - 0.03f), new Vector3(0.05f, 0.05f, len), rot);
                Panel(mesh, a, b, 0.05f, h - 0.05f);
                pieces.Add((a, b, h));
            }

            /// <summary>Both faces of a mesh panel from y0 to y1, 1 texture tile per metre both ways.</summary>
            public static void Panel(MeshBuilder mb, Vector2 a, Vector2 b, float y0, float y1)
            {
                float w = Vector2.Distance(a, b), hgt = y1 - y0;
                var d = (b - a).normalized;
                var n = new Vector3(-d.y, 0f, d.x);
                Vector3 A = new Vector3(a.x, y0, a.y), B = new Vector3(b.x, y0, b.y), up = Vector3.up * hgt;
                mb.AddQuadUV(A, B, B + up, A + up, n, new Vector2(0f, 0f), new Vector2(w, 0f), new Vector2(w, hgt), new Vector2(0f, hgt));
                mb.AddQuadUV(B, A, A + up, B + up, -n, new Vector2(w, 0f), new Vector2(0f, 0f), new Vector2(0f, hgt), new Vector2(w, hgt));
            }

            public void Emit(Transform root, string name, List<Mesh> meshes)
            {
                if (pieces.Count == 0) return;
                OsmCampusBuilder.AddMeshObject(root, name + "_Posts", posts.ToMesh(name + "_Posts"), Mat("M_Sports_FencePost", new Color(0.20f, 0.36f, 0.26f)), meshes, collider: false);
                OsmCampusBuilder.AddMeshObject(root, name + "_Mesh", mesh.ToMesh(name + "_Mesh"), ChainMaterial("M_Sports_ChainLink", new Color(0.22f, 0.40f, 0.28f)), meshes, collider: false);
                var cols = new GameObject(name + "_Colliders").transform;
                cols.SetParent(root, false);
                foreach (var (a, b, h) in pieces)
                {
                    var c = new GameObject("Fence");
                    c.transform.SetParent(cols, false);
                    c.transform.SetPositionAndRotation(V((a + b) * 0.5f, h * 0.5f), Quaternion.LookRotation(new Vector3(b.x - a.x, 0f, b.y - a.y)));
                    c.AddComponent<BoxCollider>().size = new Vector3(0.12f, h, Vector2.Distance(a, b));
                    c.isStatic = true;
                }
            }
        }

        static Material ChainMaterial(string name, Color color)
        {
            var mat = GreyboxKit.LoadOrCreateMaterial(name, color);
            mat.SetTexture("_BaseMap", ChainTexture());
            mat.SetFloat("_AlphaClip", 1f);
            mat.SetFloat("_Cutoff", 0.5f);
            mat.EnableKeyword("_ALPHATEST_ON");
            mat.SetFloat("_Cull", 0f);
            mat.renderQueue = (int)RenderQueue.AlphaTest;
            mat.SetOverrideTag("RenderType", "TransparentCutout");
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>One square metre of diamond chain-link (wires about 6 cm apart diagonally).</summary>
        static Texture2D ChainTexture()
        {
            if (!File.Exists(ChainTexPath))
            {
                const int S = 128;
                var t = new Texture2D(S, S, TextureFormat.RGBA32, false);
                for (int y = 0; y < S; y++)
                    for (int x = 0; x < S; x++)
                    {
                        float u = (x + 0.5f) / S * 12f, v = (y + 0.5f) / S * 12f;
                        float d1 = Mathf.Abs(Mathf.Repeat(u + v, 1f) - 0.5f), d2 = Mathf.Abs(Mathf.Repeat(u - v, 1f) - 0.5f);
                        bool wire = d1 > 0.42f || d2 > 0.42f;
                        t.SetPixel(x, y, new Color(1f, 1f, 1f, wire ? 1f : 0f));
                    }
                File.WriteAllBytes(ChainTexPath, t.EncodeToPNG());
                Object.DestroyImmediate(t);
                AssetDatabase.ImportAsset(ChainTexPath);
                var imp = (TextureImporter)AssetImporter.GetAtPath(ChainTexPath);
                imp.alphaIsTransparency = true;
                imp.wrapMode = TextureWrapMode.Repeat;
                imp.mipmapEnabled = true;
                imp.mipMapsPreserveCoverage = true;
                imp.alphaTestReferenceValue = 0.5f;
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(ChainTexPath);
        }
    }
}
