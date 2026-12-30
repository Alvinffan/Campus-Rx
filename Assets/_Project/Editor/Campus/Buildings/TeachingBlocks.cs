using System.Collections.Generic;
using UnityEngine;

namespace CampusRx.Editor.Campus
{
    /// <summary>
    /// 教学楼 B–E (the OSM teaching blocks that are not the playable 求知楼 / A): dressed like the A block in
    /// Reference/教学楼2.jpeg — dark brown-grey brick walls with punched windows (the A block's window material), a blank
    /// brick panel at one end of the longest side with the block's big letter and vent-hole clusters, a balcony strip
    /// with concrete fins, slabs and black railings in the middle of that side, a brick parapet with concrete coping.
    /// Everything is merged per material under one child of the building.
    /// </summary>
    internal static class TeachingBlocks
    {
        // 5 x 7 pixel letters, top row first.
        static readonly Dictionary<char, string[]> Glyphs = new Dictionary<char, string[]>
        {
            ['A'] = new[] { "01110", "10001", "10001", "11111", "10001", "10001", "10001" },
            ['B'] = new[] { "11110", "10001", "10001", "11110", "10001", "10001", "11110" },
            ['C'] = new[] { "01111", "10000", "10000", "10000", "10000", "10000", "01111" },
            ['D'] = new[] { "11110", "10001", "10001", "10001", "10001", "10001", "11110" },
            ['E'] = new[] { "11111", "10000", "10000", "11110", "10000", "10000", "11111" },
            ['F'] = new[] { "11111", "10000", "10000", "11110", "10000", "10000", "10000" },
        };

        /// <summary>The letter after "教学楼" in an OSM name ("求实楼 / 教学楼B" → 'B'), or '\0'.</summary>
        public static char LetterOf(string osmName)
        {
            int i = osmName?.IndexOf("教学楼") ?? -1;
            if (i < 0 || i + 3 >= osmName.Length) return '\0';
            char c = char.ToUpperInvariant(osmName[i + 3]);
            return Glyphs.ContainsKey(c) ? c : '\0';
        }

        public static void Dress(Transform parent, string label, List<Vector2> fp, int levels, float storey, char letter, List<Mesh> meshes)
        {
            if (fp.Count < 3) return;
            float h = levels * storey;
            float sign = PolygonUtil.SignedArea(fp) >= 0f ? 1f : -1f;
            var brick = TeachingTextures.Textured("M_Teach_Brick", "T_Teach_Brick", TeachingTextures.Brick, new Vector2(1f / TeachingTextures.BayWidth, 1f / TeachingTextures.Storey));
            var concrete = GreyboxKit.LoadOrCreateMaterial("M_Teach_Concrete", new Color(0.72f, 0.71f, 0.68f));
            var metal = GreyboxKit.LoadOrCreateMaterial("M_Teach_Railing", new Color(0.16f, 0.17f, 0.18f));
            var dark = GreyboxKit.LoadOrCreateMaterial("M_Teach_GlassDark", new Color(0.17f, 0.21f, 0.24f));
            var cream = GreyboxKit.LoadOrCreateMaterial("M_Teach_Letter", new Color(0.95f, 0.92f, 0.84f));
            MeshBuilder bBrick = new MeshBuilder(), bConcrete = new MeshBuilder(), bMetal = new MeshBuilder(), bDark = new MeshBuilder(), bCream = new MeshBuilder();

            // Parapet band (brick) and coping all round.
            const float par = 0.9f;
            int longest = 0;
            float longestLen = 0f;
            for (int i = 0; i < fp.Count; i++)
            {
                Vector2 a = fp[i], b = fp[(i + 1) % fp.Count];
                float len = Vector2.Distance(a, b);
                if (len > longestLen) { longestLen = len; longest = i; }
                if (len < 0.5f) continue;
                Vector2 d = (b - a) / len, n = new Vector2(d.y, -d.x) * sign;
                var o = new Vector3(n.x, 0f, n.y) * 0.03f;
                Vector3 A = new Vector3(a.x, h, a.y) + o, B = new Vector3(b.x, h, b.y) + o;
                bBrick.AddQuadUV(A, B, B + Vector3.up * par, A + Vector3.up * par, new Vector3(n.x, 0f, n.y),
                    new Vector2(0f, h), new Vector2(len, h), new Vector2(len, h + par), new Vector2(0f, h + par));
                var m = (a + b) * 0.5f;
                bConcrete.AddOrientedBox(new Vector3(m.x, h + par + 0.05f, m.y), new Vector3(0.35f, 0.1f, len + 0.35f), Quaternion.LookRotation(new Vector3(d.x, 0f, d.y)));
            }
            if (longestLen < 12f) { Emit(); return; }

            // The long side: frame along it (u from a to b, outward n).
            Vector2 p0 = fp[longest], p1 = fp[(longest + 1) % fp.Count];
            Vector2 du = (p1 - p0) / longestLen, nn = new Vector2(du.y, -du.x) * sign;
            Vector3 W(float u, float y, float outward) { var q = p0 + du * u + nn * outward; return new Vector3(q.x, y, q.y); }
            var along = Quaternion.LookRotation(new Vector3(du.x, 0f, du.y));

            // Blank brick panel near the end (upper floors), letter, vent holes.
            float panelW = Mathf.Min(9f, longestLen * 0.25f), pu0 = 0.8f, pu1 = pu0 + panelW;
            Vector3 n3 = new Vector3(nn.x, 0f, nn.y);
            {
                Vector3 A = W(pu0, storey, 0.05f), B = W(pu1, storey, 0.05f);
                bBrick.AddQuadUV(A, B, B + Vector3.up * (h - storey), A + Vector3.up * (h - storey), n3,
                    new Vector2(0f, storey), new Vector2(panelW, storey), new Vector2(panelW, h), new Vector2(0f, h));
            }
            if (letter != '\0' && Glyphs.TryGetValue(letter, out var rows))
            {
                float px = Mathf.Clamp(panelW / 14f, 0.22f, 0.42f);           // pixel size
                float lu = (pu0 + pu1) * 0.5f - px * 2.5f, ly = Mathf.Min(h - 2.4f, storey * 2.6f) + px * 3.5f;
                for (int r = 0; r < rows.Length; r++)
                    for (int c = 0; c < rows[r].Length; c++)
                        if (rows[r][c] == '1')
                            bCream.AddOrientedBox(W(lu + (c + 0.5f) * px, ly - r * px, 0.1f), new Vector3(px * 1.02f, px * 1.02f, 0.08f), along);
            }
            for (int f = 1; f < levels; f++)
                for (int i = 0; i < 2; i++)
                    for (int j = 0; j < 3; j++)
                        bDark.AddOrientedBox(W(pu1 - 1.4f + i * 0.4f, f * storey + 1.4f + j * 0.4f, 0.08f), new Vector3(0.22f, 0.22f, 0.04f), along);

            // Balcony strip in the middle of the long side: fins, slabs, back panel, railings.
            float bw = Mathf.Min(7.2f, longestLen * 0.22f), bu = longestLen * 0.55f, depth = 1.4f;
            bConcrete.AddOrientedBox(W(bu, (storey + h) * 0.5f, 0.06f), new Vector3(bw, h - storey, 0.04f), along);
            foreach (float s in new[] { -1f, 1f })
                bConcrete.AddOrientedBox(W(bu + s * (bw * 0.5f + 0.15f), (storey + h) * 0.5f, depth * 0.5f), new Vector3(0.3f, h - storey, depth), along);
            for (int f = 1; f <= levels; f++)
            {
                float y = f * storey;
                bConcrete.AddOrientedBox(W(bu, y - 0.08f, depth * 0.5f), new Vector3(bw, 0.16f, depth), along);
                if (f == levels) break;
                bDark.AddOrientedBox(W(bu - bw * 0.22f, y + 1.2f, 0.1f), new Vector3(bw * 0.2f, 2.4f, 0.04f), along);
                bDark.AddOrientedBox(W(bu + bw * 0.2f, y + 1.7f, 0.1f), new Vector3(bw * 0.32f, 1.5f, 0.04f), along);
                bMetal.AddOrientedBox(W(bu, y + 1.05f, depth - 0.05f), new Vector3(bw, 0.06f, 0.06f), along);
                bMetal.AddOrientedBox(W(bu, y + 0.12f, depth - 0.05f), new Vector3(bw, 0.05f, 0.05f), along);
                int bars = Mathf.RoundToInt(bw / 0.24f);
                for (int i = 0; i <= bars; i++)
                    bMetal.AddOrientedBox(W(bu - bw * 0.5f + bw * i / bars, y + 0.58f, depth - 0.05f), new Vector3(0.025f, 0.95f, 0.025f), along);
            }
            Emit();

            void Emit()
            {
                var root = new GameObject(label + "_Teach").transform;
                root.SetParent(parent, false);
                foreach (var (mb, mat, name) in new[] { (bBrick, brick, "Brick"), (bConcrete, concrete, "Concrete"), (bMetal, metal, "Railing"), (bDark, dark, "Dark"), (bCream, cream, "Letter") })
                {
                    var mesh = mb.ToMesh(label + "_T" + name);
                    if (mesh.vertexCount == 0) { Object.DestroyImmediate(mesh); continue; }
                    OsmCampusBuilder.AddMeshObject(root, name, mesh, mat, meshes, collider: false);
                }
            }
        }
    }
}
