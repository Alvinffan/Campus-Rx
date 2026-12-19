using System.IO;
using UnityEditor;
using UnityEngine;

namespace CampusRx.Editor.Campus
{
    /// <summary>
    /// Textures and materials for the realistic card trees: a trunk with branches plus a crown made of many
    /// alpha-cut "leaf cluster" cards. Cluster textures are composited here from the CC0 ambientCG LeafSet024
    /// atlas (broadleaf) or painted procedurally (cherry blossom, willow strands, cedar needles), so they can be
    /// regenerated any time from Campus Rx → Art → Regenerate Tree Textures. Tints come from ScenePalette.
    /// </summary>
    public static class TreeKit
    {
        public const string Dir = GreyboxKit.Root + "/Art/Textures/Trees";
        const string SourceColor = Dir + "/Source/LeafSet024_Color.png";
        const string SourceOpacity = Dir + "/Source/LeafSet024_Opacity.png";
        const int Size = 512;

        public enum Leaf { Broad, Blossom, Willow, Needles }

        public struct Materials
        {
            public Material bark, broad, osmanthus, blossom, willow, cedar;
        }

        public static Materials LoadMaterials()
        {
            return new Materials
            {
                bark = Bark(),
                broad = LeafMaterial("M_Tree_Leaf_Broad", Leaf.Broad),
                osmanthus = LeafMaterial("M_Tree_Leaf_Osmanthus", Leaf.Broad),
                blossom = LeafMaterial("M_Tree_Leaf_Blossom", Leaf.Blossom),
                willow = LeafMaterial("M_Tree_Leaf_Willow", Leaf.Willow),
                cedar = LeafMaterial("M_Tree_Leaf_Cedar", Leaf.Needles),
            };
        }

        [MenuItem("Campus Rx/Art/Regenerate Tree Textures")]
        public static void Regenerate()
        {
            foreach (Leaf l in System.Enum.GetValues(typeof(Leaf)))
                AssetDatabase.DeleteAsset(TexturePath(l));
            LoadMaterials();
            AssetDatabase.SaveAssets();
            Debug.Log("[Campus Rx] Tree textures regenerated. Rebuild the campus to see them.");
        }

        // ------------------------------------------------------------ materials

        static Material Bark()
        {
            var mat = GreyboxKit.LoadOrCreateMaterial("M_Tree_Bark", new Color(0.8f, 0.8f, 0.78f));
            var albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + "/T_Bark007_Color.jpg");
            var normal = AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + "/T_Bark007_Normal.jpg");
            if (normal != null && AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(normal)) is TextureImporter ti && ti.textureType != TextureImporterType.NormalMap)
            {
                ti.textureType = TextureImporterType.NormalMap;
                ti.SaveAndReimport();
            }
            mat.SetTexture("_BaseMap", albedo);
            mat.SetTextureScale("_BaseMap", new Vector2(1f, 1f)); // trunk UVs are in metres (1 m per repeat)
            if (normal != null)
            {
                mat.SetTexture("_BumpMap", normal);
                mat.EnableKeyword("_NORMALMAP");
            }
            mat.SetFloat("_Smoothness", 0.05f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Material LeafMaterial(string name, Leaf leaf)
        {
            var mat = GreyboxKit.LoadOrCreateMaterial(name, Color.white);
            mat.SetTexture("_BaseMap", LoadOrCreateTexture(leaf));
            mat.SetTextureScale("_BaseMap", Vector2.one);
            // Alpha-clipped, double-sided foliage (the card normals point out of the crown, so both sides light the same).
            mat.SetFloat("_AlphaClip", 1f);
            mat.SetFloat("_Cutoff", 0.5f);
            mat.EnableKeyword("_ALPHATEST_ON");
            mat.SetFloat("_Cull", 0f);
            mat.SetFloat("_Smoothness", 0.15f);
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
            mat.SetOverrideTag("RenderType", "TransparentCutout");
            mat.doubleSidedGI = true;
            FoliageShader.Apply(mat, 0f, 0.035f, 0.018f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        // ------------------------------------------------------------ textures

        static string TexturePath(Leaf leaf) => $"{Dir}/T_Leaves_{leaf}.png";

        static Texture2D LoadOrCreateTexture(Leaf leaf)
        {
            string path = TexturePath(leaf);
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (tex != null) return tex;

            var rng = new System.Random(1234 + (int)leaf);
            var c = new Canvas(Size);
            switch (leaf)
            {
                case Leaf.Broad: PaintBroadleaf(c, rng); break;
                case Leaf.Blossom: PaintBlossom(c, rng); break;
                case Leaf.Willow: PaintWillow(c, rng); break;
                case Leaf.Needles: PaintNeedles(c, rng); break;
            }
            var t = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
            t.SetPixels(c.px);
            t.Apply();
            File.WriteAllBytes(path, t.EncodeToPNG());
            Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(path);
            if (AssetImporter.GetAtPath(path) is TextureImporter imp)
            {
                imp.alphaIsTransparency = true;
                imp.mipMapsPreserveCoverage = true; // keep crowns from thinning out in the distance
                imp.alphaTestReferenceValue = 0.5f;
                imp.wrapMode = TextureWrapMode.Clamp;
                imp.maxTextureSize = 512;
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>RGBA canvas; background keeps a leaf colour at alpha 0 so mip edges do not go dark.</summary>
        sealed class Canvas
        {
            public readonly int n;
            public readonly Color[] px;

            public Canvas(int size)
            {
                n = size;
                px = new Color[size * size];
            }

            public void Fill(Color c)
            {
                c.a = 0f;
                for (int i = 0; i < px.Length; i++) px[i] = c;
            }

            public void Over(int x, int y, Color c, float a)
            {
                if (x < 0 || y < 0 || x >= n || y >= n || a <= 0.001f) return;
                int i = y * n + x;
                var d = px[i];
                float outA = a + d.a * (1f - a);
                float w = d.a * (1f - a);
                // Straight-alpha "over"; on an empty pixel this takes the new colour.
                px[i] = new Color((c.r * a + d.r * w) / outA, (c.g * a + d.g * w) / outA, (c.b * a + d.b * w) / outA, outA);
            }

            /// <summary>Soft-edged rotated ellipse (pixels, angle in radians).</summary>
            public void Ellipse(Vector2 centre, float rx, float ry, float angle, Color c, float shadeVariation = 0f)
            {
                float r = Mathf.Max(rx, ry) + 1f;
                float cs = Mathf.Cos(angle), sn = Mathf.Sin(angle);
                for (int y = Mathf.FloorToInt(centre.y - r); y <= Mathf.CeilToInt(centre.y + r); y++)
                    for (int x = Mathf.FloorToInt(centre.x - r); x <= Mathf.CeilToInt(centre.x + r); x++)
                    {
                        float dx = x - centre.x, dy = y - centre.y;
                        float u = (dx * cs + dy * sn) / rx, v = (-dx * sn + dy * cs) / ry;
                        float d = Mathf.Sqrt(u * u + v * v);
                        float a = Mathf.Clamp01((1f - d) * Mathf.Min(rx, ry) + 0.5f);
                        if (a <= 0f) continue;
                        var col = c;
                        if (shadeVariation > 0f) // lighter along the midrib, darker at the edge
                        {
                            float k = 1f - shadeVariation * d;
                            col = new Color(c.r * k, c.g * k, c.b * k);
                        }
                        Over(x, y, col, a * c.a);
                    }
            }

            public void Line(Vector2 a, Vector2 b, float width, Color c)
            {
                float len = Vector2.Distance(a, b);
                int steps = Mathf.Max(1, Mathf.CeilToInt(len));
                for (int i = 0; i <= steps; i++)
                    Ellipse(Vector2.Lerp(a, b, (float)i / steps), width * 0.5f + 0.3f, width * 0.5f + 0.3f, 0f, c);
            }
        }

        static float R(System.Random rng, float a, float b) => a + (b - a) * (float)rng.NextDouble();

        static Vector2 InDisc(System.Random rng, float radius, float centre)
        {
            while (true)
            {
                var p = new Vector2(R(rng, -1f, 1f), R(rng, -1f, 1f));
                if (p.sqrMagnitude <= 1f) return new Vector2(centre, centre) + p * radius;
            }
        }

        /// <summary>Leaves from the LeafSet024 photo atlas (3×3 leaves), stamped with random size, angle and shade.</summary>
        static void PaintBroadleaf(Canvas c, System.Random rng)
        {
            c.Fill(new Color(0.30f, 0.42f, 0.20f));
            var colorTex = LoadRaw(SourceColor);
            var alphaTex = LoadRaw(SourceOpacity);
            if (colorTex == null || alphaTex == null)
            {
                // Fallback: painted leaves if the source atlas is missing.
                for (int i = 0; i < 260; i++)
                {
                    var p = InDisc(rng, c.n * 0.44f, c.n * 0.5f);
                    float v = R(rng, 0.7f, 1.1f);
                    c.Ellipse(p, R(rng, 10f, 16f), R(rng, 6f, 9f), R(rng, 0f, Mathf.PI * 2f), new Color(0.32f * v, 0.48f * v, 0.20f * v), 0.35f);
                }
                return;
            }
            var col = colorTex.GetPixels();
            var alp = alphaTex.GetPixels();
            int sw = colorTex.width, sh = colorTex.height;
            int cell = sw / 3;
            // Twigs first so leaves cover them.
            var twig = new Color(0.33f, 0.27f, 0.20f);
            for (int i = 0; i < 9; i++)
            {
                var a = new Vector2(c.n * 0.5f + R(rng, -20f, 20f), c.n * 0.08f);
                var b = InDisc(rng, c.n * 0.38f, c.n * 0.5f);
                c.Line(a, b, R(rng, 2f, 3.5f), twig);
            }
            for (int i = 0; i < 150; i++)
            {
                var p = InDisc(rng, c.n * 0.42f, c.n * 0.5f);
                int ci = rng.Next(9);
                int cx = (ci % 3) * cell, cy = (ci / 3) * cell;
                float size = R(rng, 46f, 78f);           // leaf length in canvas pixels
                float ang = R(rng, 0f, Mathf.PI * 2f);
                float shade = R(rng, 0.72f, 1.08f) * Mathf.Lerp(1f, 0.82f, 1f - Vector2.Distance(p, Vector2.one * c.n * 0.5f) / (c.n * 0.42f));
                StampCell(c, col, alp, sw, sh, cx, cy, cell, p, size, ang, shade);
            }
            Object.DestroyImmediate(colorTex);
            Object.DestroyImmediate(alphaTex);
        }

        static void StampCell(Canvas c, Color[] col, Color[] alp, int sw, int sh, int cx, int cy, int cell,
            Vector2 at, float size, float angle, float shade)
        {
            float k = cell / size; // source pixels per canvas pixel
            float cs = Mathf.Cos(angle), sn = Mathf.Sin(angle);
            int r = Mathf.CeilToInt(size * 0.72f);
            for (int y = -r; y <= r; y++)
                for (int x = -r; x <= r; x++)
                {
                    float u = (x * cs + y * sn) * k + cell * 0.5f;
                    float v = (-x * sn + y * cs) * k + cell * 0.5f;
                    if (u < 0f || v < 0f || u >= cell - 1 || v >= cell - 1) continue;
                    int si = (cy + (int)v) * sw + cx + (int)u;
                    float a = alp[si].r;
                    if (a < 0.02f) continue;
                    var s = col[si];
                    c.Over((int)at.x + x, (int)at.y + y, new Color(s.r * shade, s.g * shade, s.b * shade), a);
                }
        }

        static Texture2D LoadRaw(string assetPath)
        {
            string full = Path.Combine(Directory.GetParent(Application.dataPath).FullName, assetPath);
            if (!File.Exists(full)) return null;
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            t.LoadImage(File.ReadAllBytes(full));
            return t;
        }

        /// <summary>Clusters of five-petal pink blossoms with a few young leaves (樱花).</summary>
        static void PaintBlossom(Canvas c, System.Random rng)
        {
            c.Fill(new Color(0.96f, 0.80f, 0.86f));
            var twig = new Color(0.30f, 0.22f, 0.20f);
            for (int i = 0; i < 8; i++)
                c.Line(new Vector2(c.n * 0.5f + R(rng, -30f, 30f), c.n * 0.1f), InDisc(rng, c.n * 0.38f, c.n * 0.5f), R(rng, 2f, 3.5f), twig);
            for (int i = 0; i < 40; i++)
            {
                var p = InDisc(rng, c.n * 0.42f, c.n * 0.5f);
                float v = R(rng, 0.8f, 1.05f);
                c.Ellipse(p, R(rng, 9f, 14f), R(rng, 4f, 6f), R(rng, 0f, 6.28f), new Color(0.45f * v, 0.58f * v, 0.30f * v), 0.3f);
            }
            for (int i = 0; i < 230; i++)
            {
                var p = InDisc(rng, c.n * 0.44f, c.n * 0.5f);
                float pr = R(rng, 7f, 11f);
                float rot = R(rng, 0f, 6.28f);
                float w = R(rng, 0f, 1f); // white-ish to deeper pink
                var petal = Color.Lerp(new Color(1.00f, 0.93f, 0.95f), new Color(0.95f, 0.66f, 0.76f), w);
                for (int k = 0; k < 5; k++)
                {
                    float a = rot + k * Mathf.PI * 2f / 5f;
                    var off = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * pr * 0.55f;
                    c.Ellipse(p + off, pr * 0.55f, pr * 0.42f, a, petal, 0.15f);
                }
                c.Ellipse(p, pr * 0.22f, pr * 0.22f, 0f, new Color(0.80f, 0.35f, 0.45f));
            }
        }

        /// <summary>Hanging willow twigs with narrow leaves (垂柳); stems run from the top edge downwards.</summary>
        static void PaintWillow(Canvas c, System.Random rng)
        {
            c.Fill(new Color(0.50f, 0.62f, 0.32f));
            for (int s = 0; s < 18; s++)
            {
                float x = R(rng, 30f, c.n - 30f);
                float len = R(rng, 0.6f, 0.97f) * c.n;
                float sway = R(rng, -25f, 25f);
                var prev = new Vector2(x, c.n - 2f);
                int steps = 28;
                for (int i = 1; i <= steps; i++)
                {
                    float t = (float)i / steps;
                    var p = new Vector2(x + sway * t * t, c.n - 2f - len * t);
                    c.Line(prev, p, 1.6f, new Color(0.42f, 0.45f, 0.25f));
                    float v = R(rng, 0.8f, 1.1f);
                    var leafCol = new Color(0.52f * v, 0.66f * v, 0.30f * v);
                    for (int side = -1; side <= 1; side += 2)
                    {
                        float ang = -Mathf.PI * 0.5f + side * R(rng, 0.25f, 0.6f);
                        var dir = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
                        c.Ellipse(p + dir * 7f, 8f, 2.2f, ang, leafCol, 0.25f);
                    }
                    prev = p;
                }
            }
        }

        /// <summary>Drooping sprays of short dark blue-green needles (雪松).</summary>
        static void PaintNeedles(Canvas c, System.Random rng)
        {
            c.Fill(new Color(0.22f, 0.33f, 0.27f));
            for (int b = 0; b < 34; b++)
            {
                var start = new Vector2(R(rng, 40f, 140f), R(rng, 70f, c.n - 70f));
                var end = start + new Vector2(R(rng, 240f, 340f), R(rng, -60f, -10f));
                c.Line(start, end, 2.2f, new Color(0.28f, 0.24f, 0.20f));
                int tufts = 60;
                for (int i = 0; i < tufts; i++)
                {
                    var p = Vector2.Lerp(start, end, (float)i / tufts) + new Vector2(0f, R(rng, -3f, 3f));
                    // Keep sprays inside a soft ellipse so the card's straight edges never show.
                    var q = (p - Vector2.one * c.n * 0.5f) / (c.n * 0.44f);
                    if (q.sqrMagnitude > 1f || rng.NextDouble() < q.sqrMagnitude * 0.6f) continue;
                    float v = R(rng, 0.75f, 1.15f);
                    var needle = new Color(0.22f * v, 0.36f * v, 0.30f * v);
                    for (int k = 0; k < 6; k++)
                    {
                        float ang = R(rng, 0f, 6.28f);
                        var dir = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang) * 0.8f - 0.25f);
                        c.Line(p, p + dir * R(rng, 9f, 15f), 1.4f, needle);
                    }
                }
            }
        }
    }
}
