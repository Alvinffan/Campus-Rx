using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CampusRx.Characters
{
    /// <summary>
    /// Builds a chibi character (style sheet plan B 软萌 Q 版: 2.5 heads, big round head, bean eyes, no outline,
    /// macaron colours) from a <see cref="CharacterAppearance"/>. Shapes are laid out in the sheet's SVG
    /// coordinates (160×200 box, ground at y = 190) and converted to metres, so the 3D look follows the drawings.
    /// One mesh per moving part (body, head, legs, arms) with vertex colours and one shared CampusRx/Toon material.
    /// Root at the feet, facing +Z. <see cref="CharacterAnimator"/> moves the pivots.
    /// </summary>
    public sealed class CharacterRig : MonoBehaviour
    {
        [SerializeField] OutfitCatalog catalog;
        [Tooltip("CampusRx/Toon material shared by every character (colours come from the mesh).")]
        [SerializeField] Material baseMaterial;
        [SerializeField] CharacterAppearance appearance = new CharacterAppearance();
        [Tooltip("Placeholder renderers (capsule) hidden once the rig is built.")]
        [SerializeField] Renderer[] placeholders;
        [SerializeField] bool castShadows = true;
        [Tooltip("Build in Awake (player). NPCs call Build() themselves after setting the appearance.")]
        [SerializeField] bool buildOnAwake = true;
        [Tooltip("Metres per style-sheet SVG unit (0.0078 ≈ 1.3 m tall).")]
        [SerializeField] float unit = 0.0078f;

        enum G { Body, Head, LegL, LegR, ArmL, ArmR }

        readonly List<Renderer> renderers = new List<Renderer>();
        readonly List<Mesh> meshes = new List<Mesh>();
        readonly ToonMeshBuilder[] builders = new ToonMeshBuilder[6];
        readonly Vector3[] pivots = new Vector3[6];
        Transform root;
        float s;

        public Transform LegL { get; private set; }
        public Transform LegR { get; private set; }
        public Transform ArmL { get; private set; }
        public Transform ArmR { get; private set; }
        public Transform Body { get; private set; }
        public Transform Head { get; private set; }
        /// <summary>The arm carrying a hand item (kept raised by the animator), or null.</summary>
        public Transform HoldArm { get; private set; }
        public IReadOnlyList<Renderer> Renderers => renderers;
        public CharacterAppearance Appearance => appearance;
        public OutfitCatalog Catalog => catalog;

        /// <summary>Raised after every (re)build, e.g. so camera-hiding can pick up the new renderers.</summary>
        public event System.Action Rebuilt;

        void Awake()
        {
            if (buildOnAwake && catalog != null) Build();
        }

        void OnDestroy() => FreeMeshes();

        public void Setup(OutfitCatalog outfitCatalog, Material material, CharacterAppearance look, bool shadows)
        {
            catalog = outfitCatalog;
            baseMaterial = material;
            appearance = look ?? new CharacterAppearance();
            castShadows = shadows;
        }

        /// <summary>Change clothes (wardrobe) and rebuild.</summary>
        public void Apply(CharacterAppearance look)
        {
            appearance = look.Clone();
            Build();
        }

        void FreeMeshes()
        {
            foreach (var m in meshes)
                if (m != null) DestroySafe(m);
            meshes.Clear();
        }

        static void DestroySafe(Object o)
        {
            if (Application.isPlaying) Destroy(o); else DestroyImmediate(o);
        }

        // ---------- coordinates ----------

        /// <summary>Style-sheet SVG point → rig space (x mirrored: the drawings face the viewer).</summary>
        Vector3 P(float x, float y, float z = 0f) => new Vector3((80f - x) * s, (190f - y) * s, z);
        Vector3 R(float rx, float ry, float rz) => new Vector3(rx * s, ry * s, rz * s);

        ToonMeshBuilder B(G g) => builders[(int)g];
        Vector3 L(G g, Vector3 rigPos) => rigPos - pivots[(int)g];

        Vector3 headC, headR, hairC, hairR;

        /// <summary>Point on the front of an ellipsoid at SVG (x, y), plus its outward normal.</summary>
        Vector3 OnEllipsoid(Vector3 c, Vector3 r, float x, float y, out Vector3 n, float lift = 0f)
        {
            var p = P(x, y);
            float dx = p.x - c.x, dy = p.y - c.y;
            float k = 1f - (dx * dx) / (r.x * r.x) - (dy * dy) / (r.y * r.y);
            float dz = r.z * Mathf.Sqrt(Mathf.Max(0.02f, k));
            n = new Vector3(dx / (r.x * r.x), dy / (r.y * r.y), dz / (r.z * r.z)).normalized;
            return new Vector3(p.x, p.y, c.z + dz) + n * lift;
        }

        Vector3 OnHead(float x, float y, out Vector3 n, float lift = 0.004f) => OnEllipsoid(headC, headR, x, y, out n, lift);

        // ---------- build ----------

        public void Build()
        {
            if (catalog == null || baseMaterial == null)
            {
                Debug.LogWarning($"[Campus Rx] {nameof(CharacterRig)} on '{name}' needs a catalog and base material.", this);
                return;
            }
            if (root != null) DestroySafe(root.gameObject);
            FreeMeshes();
            renderers.Clear();
            if (placeholders != null)
                foreach (var p in placeholders)
                    if (p != null) p.enabled = false;

            s = unit;
            var a = appearance ?? new CharacterAppearance();
            var hair = catalog.Find(a.hair);
            var top = catalog.Find(a.top);
            var bottom = catalog.Find(a.bottom);
            var shoes = catalog.Find(a.shoes);
            var hat = catalog.Find(a.hat);
            var glasses = catalog.Find(a.glasses);
            var hand = catalog.Find(a.hand);
            var back = catalog.Find(a.back);

            Color skin = a.skin;
            Color topC = top != null ? top.color : Color.white;
            if (a.topTint.a > 0.01f && top != null && top.npc) topC = a.topTint;
            Color bottomC = bottom != null ? bottom.color : OutfitItem.Hex("#5B7DB1");
            float build = Mathf.Clamp(a.build, 0.85f, 1.4f);
            var topStyle = top != null ? top.style : OutfitStyle.TopTee;
            var bottomStyle = bottom != null ? bottom.style : OutfitStyle.BottomTrousers;

            for (int i = 0; i < builders.Length; i++) builders[i] = new ToonMeshBuilder();
            pivots[(int)G.Body] = Vector3.zero;
            pivots[(int)G.Head] = P(80, 124);
            pivots[(int)G.LegR] = P(72, 160);
            pivots[(int)G.LegL] = P(88, 160);
            pivots[(int)G.ArmR] = P(80 - 30 * build, 134);
            pivots[(int)G.ArmL] = P(80 + 30 * build, 134);

            headC = P(80, 78); headR = R(52, 48, 45);
            hairC = headC + R(0, 9, -4); hairR = Vector3.Scale(headR, new Vector3(1.05f, 1.05f, 1.07f));

            BuildLegs(skin, bottomC, bottomStyle, shoes);
            BuildTorso(topC, top, topStyle, bottomC, bottomStyle, build);
            skinColor = skin;
            BuildArms(topC, topStyle, build);
            BuildHead(a, skin, hair, hat, glasses);
            if (back != null) BuildBack(back, build);
            if (glasses != null && glasses.style == OutfitStyle.GlassesGogglesNeck) BuildNeckGoggles(glasses, build);
            if (hand != null) BuildHandItem(hand);

            root = new GameObject("Rig").transform;
            root.SetParent(transform, false);
            Body = MakeGroup(G.Body, root, "Body");
            Head = MakeGroup(G.Head, Body, "Head");
            LegL = MakeGroup(G.LegL, root, "Leg_L");
            LegR = MakeGroup(G.LegR, root, "Leg_R");
            ArmL = MakeGroup(G.ArmL, Body, "Arm_L");
            ArmR = MakeGroup(G.ArmR, Body, "Arm_R");
            HoldArm = hand == null ? null : HoldsRight(hand.style) ? ArmR : ArmL;
            Rebuilt?.Invoke();
        }

        /// <summary>Body pivot is the rig origin, so every group's local position is just its rig-space pivot.</summary>
        Transform MakeGroup(G g, Transform parent, string n)
        {
            var t = new GameObject(n).transform;
            t.SetParent(parent, false);
            t.localPosition = pivots[(int)g];
            var b = B(g);
            if (b.IsEmpty) return t;
            var mesh = b.ToMesh($"{name}_{n}");
            meshes.Add(mesh);
            t.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = t.gameObject.AddComponent<MeshRenderer>();
            r.sharedMaterial = baseMaterial;
            r.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            renderers.Add(r);
            return t;
        }

        // ---------- legs ----------

        void BuildLegs(Color skin, Color bottomC, OutfitStyle bottomStyle, OutfitItem shoes)
        {
            bool bare = bottomStyle != OutfitStyle.BottomTrousers && bottomStyle != OutfitStyle.BottomOveralls;
            Color legC = bare ? skin : bottomC;
            var shoeStyle = shoes != null ? shoes.style : OutfitStyle.ShoesSneakers;
            Color shoeC = shoes != null ? shoes.color : Color.white;
            foreach (var (g, x) in new[] { (G.LegR, 72f), (G.LegL, 88f) })
            {
                var b = B(g);
                b.RoundedBox(L(g, P(x, 174)), R(12, 28, 13), 6 * s, legC);
                switch (shoeStyle)
                {
                    case OutfitStyle.ShoesSlippers:
                        b.Ellipsoid(L(g, P(x, 186, 2 * s)), R(6, 4, 8), skin);
                        b.RoundedBox(L(g, P(x, 188.5f, 3 * s)), R(13, 3, 22), 1.4f * s, shoeC);
                        break;
                    case OutfitStyle.ShoesFlats:
                        b.Ellipsoid(L(g, P(x, 186.5f, 3 * s)), R(8, 4.5f, 11), shoeC);
                        break;
                    default:
                        b.Ellipsoid(L(g, P(x, 186f, 3.5f * s)), R(9, 5.5f, 12.5f), shoeC);
                        b.Ellipsoid(L(g, P(x, 189f, 3.5f * s)), R(9.3f, 1.6f, 12.8f), Color.Lerp(shoeC, new Color(0.85f, 0.82f, 0.8f), 0.6f));
                        break;
                }
            }
        }

        // ---------- torso ----------

        const float TorsoDepth = 0.8f;
        Vector3 torsoDomeC, torsoDomeR;

        /// <summary>Point on the front of the torso at SVG (x, y).</summary>
        Vector3 OnTorso(float x, float y, out Vector3 n, float lift = 0.004f)
        {
            if (y <= 140f) return OnEllipsoid(torsoDomeC, torsoDomeR, x, y, out n, lift);
            float t = Mathf.InverseLerp(140f, 172f, y);
            float rx = Mathf.Lerp(torsoDomeR.x, torsoDomeR.x * 1.12f, t), rz = rx * TorsoDepth;
            var p = P(x, y);
            float k = Mathf.Clamp(p.x / rx, -0.95f, 0.95f);
            float z = rz * Mathf.Sqrt(1f - k * k);
            n = new Vector3(p.x / (rx * rx), 0f, z / (rz * rz)).normalized;
            return new Vector3(p.x, p.y, z) + n * lift;
        }

        void BuildTorso(Color topC, OutfitItem top, OutfitStyle style, Color bottomC, OutfitStyle bottomStyle, float build)
        {
            var b = B(G.Body);
            torsoDomeC = P(80, 140);
            torsoDomeR = new Vector3(24f * s * build, 22f * s, 24f * s * build * TorsoDepth);
            float rBottom = torsoDomeR.x * 1.12f;
            var sq = new Vector2(1f, TorsoDepth);
            Color accent = top != null ? top.accent : Color.white;
            float bottomY = style switch
            {
                OutfitStyle.TopLabCoat => 178f,
                OutfitStyle.TopGraduationGown => 182f,
                _ => 172f,
            };

            b.Frustum(P(80, bottomY), rBottom * (bottomY > 172f ? 1.04f : 1f), torsoDomeR.x, (bottomY - 140f) * s, topC, 1f, null, 18, sq);
            b.Dome(torsoDomeC, torsoDomeR, topC, 0.5f);

            switch (style)
            {
                case OutfitStyle.TopHoodie:
                    b.Ellipsoid(P(80, 122, -torsoDomeR.z * 0.75f), R(20 * build, 9, 9), Color.Lerp(topC, Color.black, 0.06f));
                    foreach (var x in new[] { 74f, 86f })
                    {
                        var p0 = OnTorso(x, 126, out _, 0.006f);
                        var p1 = OnTorso(x + (x < 80 ? -1 : 1), 140, out _, 0.006f);
                        b.Stick(p0, p1, 1.1f * s, Color.white);
                    }
                    break;
                case OutfitStyle.TopShirtCollar:
                    foreach (var side in new[] { -1f, 1f })
                    {
                        var p = OnTorso(80 + side * 5, 124, out var n, 0.004f);
                        b.Ellipsoid(p, R(7, 5, 1.2f), accent, 1f, Quaternion.LookRotation(n, Vector3.up) * Quaternion.Euler(0, 0, side * 35f));
                    }
                    break;
                case OutfitStyle.TopCardigan:
                {
                    var p = OnTorso(80, 140, out var n, 0.003f);
                    b.Ellipsoid(p, R(6, 22, 1.2f), accent, 1f, Quaternion.LookRotation(n, Vector3.up));
                    break;
                }
                case OutfitStyle.TopLabCoat:
                {
                    b.Stick(OnTorso(80, 134, out _, 0.002f), OnTorso(80, 177, out _, 0.002f), 0.8f * s, OutfitItem.Hex("#DCE6EE"));
                    var p = OnTorso(80, 125, out var n, 0.004f);
                    b.Ellipsoid(p, R(8, 7, 1.4f), accent, 1f, Quaternion.LookRotation(n, Vector3.up));
                    break;
                }
                case OutfitStyle.TopJacket:
                    b.Frustum(P(80, 150.5f), torsoDomeR.x * 1.05f + 0.006f, torsoDomeR.x * 1.04f + 0.006f, 5 * s, accent, 1f, null, 18, sq);
                    break;
                case OutfitStyle.TopApron:
                {
                    var p = OnTorso(80, 152, out var n, 0.012f);
                    b.RoundedBox(p, R(36, 42, 3), 9 * s, accent, 1f, Quaternion.LookRotation(n, Vector3.up));
                    b.Stick(OnTorso(70, 146, out _, 0.03f), OnTorso(90, 146, out _, 0.03f), 1.3f * s, Color.white);
                    break;
                }
                case OutfitStyle.TopSweater:
                    b.Frustum(P(80, 172), rBottom + 0.004f, rBottom + 0.003f, 5 * s, Color.Lerp(topC, Color.black, 0.07f), 1f, null, 18, sq);
                    break;
                case OutfitStyle.TopStreetJacket:
                {
                    var p = OnTorso(80, 136, out var n, 0.003f);
                    b.Ellipsoid(p, R(9, 18, 1.2f), Color.white, 1f, Quaternion.LookRotation(n, Vector3.up));
                    b.Frustum(P(80, 172), rBottom + 0.005f, rBottom + 0.004f, 7 * s, accent, 1f, null, 18, sq);
                    break;
                }
                case OutfitStyle.TopStriped:
                    foreach (var y in new[] { 134f, 148f, 162f })
                    {
                        float t = Mathf.InverseLerp(140f, 172f, y);
                        float rx = y <= 140f ? torsoDomeR.x * Mathf.Sqrt(Mathf.Max(0.1f, 1f - Mathf.Pow((140f - y) / 22f, 2f))) : Mathf.Lerp(torsoDomeR.x, rBottom, t);
                        b.Frustum(P(80, y + 2f), rx + 0.004f, rx + 0.004f, 4 * s, accent, 1f, null, 18, sq);
                    }
                    break;
                case OutfitStyle.TopSuit:
                {
                    var p = OnTorso(80, 132, out var n, 0.003f);
                    b.Ellipsoid(p, R(9, 14, 1.2f), Color.white, 1f, Quaternion.LookRotation(n, Vector3.up));
                    var bow = OnTorso(80, 128, out var bn, 0.012f);
                    var rot = Quaternion.LookRotation(bn, Vector3.up);
                    b.Sphere(bow, 2.5f * s, accent);
                    foreach (var side in new[] { -1f, 1f })
                        b.Frustum(bow, 0.5f * s, 6 * s, 9 * s, accent, 1f, rot * Quaternion.Euler(0, 0, side * 90f), 8, new Vector2(1f, 0.5f));
                    break;
                }
                case OutfitStyle.TopGown:
                {
                    b.Frustum(P(80, 190), 42 * s, rBottom, 42 * s, topC, 1f, null, 20, sq);
                    b.Frustum(P(80, 150), torsoDomeR.x * 1.06f + 0.004f, torsoDomeR.x * 1.05f + 0.004f, 4 * s, accent, 1f, null, 18, sq);
                    foreach (var (x, y) in new[] { (66f, 172f), (94f, 178f), (80f, 166f) })
                    {
                        float k = Mathf.InverseLerp(150f, 190f, y);
                        float r = Mathf.Lerp(rBottom, 42 * s, k);
                        var pt = P(x, y);
                        float z = r * TorsoDepth * Mathf.Sqrt(Mathf.Max(0.05f, 1f - Mathf.Pow(pt.x / r, 2f)));
                        b.Sphere(new Vector3(pt.x, pt.y, z + 0.004f), 2.5f * s, accent, 0f, 6);
                    }
                    break;
                }
                case OutfitStyle.TopGraduationGown:
                    b.Torus(OnTorso(80, 124, out _, -0.01f) + new Vector3(0, 0.02f, -0.03f), 18 * s, 3.5f * s, accent, 1f,
                        Quaternion.Euler(70f, 0f, 0f), 190f, 350f, 14, 6);
                    break;
                case OutfitStyle.TopJersey:
                {
                    var p = OnTorso(80, 150, out var n, 0.004f);
                    b.RoundedBox(p, R(10, 16, 1.5f), 2 * s, accent, 1f, Quaternion.LookRotation(n, Vector3.up) * Quaternion.Euler(0, 0, -6));
                    break;
                }
                case OutfitStyle.TopOnesie:
                {
                    // Cream belly patch, little back spikes and a tail.
                    var belly = OnTorso(80, 152, out var bn, -6 * s);
                    b.Ellipsoid(belly, R(26, 26, 8), accent, 1f, Quaternion.LookRotation(bn, Vector3.up)); // sunk in: a soft bulge, not a plate
                    var spikeC = Color.Lerp(topC, OutfitItem.Hex("#FF9F43"), 0.55f);
                    foreach (var y in new[] { 128f, 142f, 156f })
                    {
                        var front = OnTorso(80, y, out _, 0f);
                        var back = new Vector3(front.x, front.y, -front.z);
                        b.Frustum(back - new Vector3(0f, 0f, 0.002f), 6 * s, 0.6f * s, 11 * s, spikeC, 1f, Quaternion.FromToRotation(Vector3.up, Vector3.back), 8);
                    }
                    var tailBase = P(80, 168, -rBottom * TorsoDepth + 3 * s);
                    b.Frustum(tailBase, 11 * s, 2.5f * s, 30 * s, topC, 1f, Quaternion.FromToRotation(Vector3.up, new Vector3(0f, -0.45f, -1f).normalized), 12);
                    b.Frustum(tailBase + new Vector3(0f, -0.45f, -1f).normalized * 18 * s, 2.5f * s, 0.4f * s, 6 * s, spikeC, 1f, Quaternion.FromToRotation(Vector3.up, new Vector3(0f, 0.6f, -0.4f).normalized), 8);
                    break;
                }
                case OutfitStyle.TopDress:
                {
                    b.Frustum(P(80, 178), 34 * s, rBottom, 30 * s, topC, 1f, null, 18, sq);
                    b.Frustum(P(80, 150), torsoDomeR.x * 1.06f + 0.004f, torsoDomeR.x * 1.05f + 0.004f, 4 * s, accent, 1f, null, 18, sq);
                    var p = OnTorso(80, 121, out var n, 0.004f);
                    b.Ellipsoid(p, R(14, 6, 2), accent, 1f, Quaternion.LookRotation(n, Vector3.up));
                    break;
                }
            }

            switch (bottomStyle)
            {
                case OutfitStyle.BottomShorts:
                    b.RoundedBox(P(80, 166), new Vector3(rBottom * 2f + 0.01f, 16 * s, rBottom * 2f * TorsoDepth + 0.01f), 7 * s, bottomC);
                    break;
                case OutfitStyle.BottomSkirt:
                    if (style != OutfitStyle.TopDress && style != OutfitStyle.TopGown)
                        b.Frustum(P(80, 178), 32 * s, rBottom + 0.004f, 18 * s, bottomC, 1f, null, 18, sq);
                    break;
                case OutfitStyle.BottomLongSkirt:
                    b.Frustum(P(80, 184), 30 * s, rBottom + 0.004f, 30 * s, bottomC, 1f, null, 18, sq);
                    break;
                case OutfitStyle.BottomOveralls:
                {
                    // 背带裤: waist, bib, two straps over the shoulders, gold buttons.
                    float rMid = Mathf.Lerp(torsoDomeR.x, rBottom, 0.5f);
                    b.Frustum(P(80, 172), rBottom + 0.005f, rMid + 0.005f, 16 * s, bottomC, 1f, null, 18, sq);
                    var bib = OnTorso(80, 149, out var bn, 0.006f);
                    b.RoundedBox(bib, R(30, 26, 2.5f), 3 * s, bottomC, 1f, Quaternion.LookRotation(bn, Vector3.up));
                    var strapC = Color.Lerp(bottomC, Color.black, 0.12f);
                    var buttonC = OutfitItem.Hex("#E8C15A");
                    foreach (var x in new[] { 70f, 90f })
                    {
                        var path = new List<Vector3>();
                        foreach (var y in new[] { 137f, 129f, 123f }) path.Add(OnTorso(x, y, out _, 0.007f));
                        var top0 = OnTorso(x, 121f, out _, 0f);
                        path.Add(new Vector3(top0.x, top0.y + 2.5f * s, 0f));
                        foreach (var y in new[] { 123f, 131f, 146f }) { var f = OnTorso(x, y, out _, 0.007f); path.Add(new Vector3(f.x, f.y, -f.z)); }
                        for (int i = 1; i < path.Count; i++) b.Stick(path[i - 1], path[i], 1.8f * s, strapC);
                        b.Sphere(OnTorso(x, 137f, out _, 0.01f), 2.4f * s, buttonC);
                    }
                    break;
                }
            }
        }

        Color skinColor;

        void BuildArms(Color topC, OutfitStyle style, float build)
        {
            foreach (var (g, x) in new[] { (G.ArmR, 80 - 30 * build), (G.ArmL, 80 + 30 * build) })
            {
                var b = B(g);
                if (style == OutfitStyle.TopJersey)
                {
                    b.Ellipsoid(L(g, P(x, 142)), R(9, 12, 9), topC);
                    b.Sphere(L(g, P(x, 156)), 7 * s, skinColor);
                    continue;
                }
                b.Ellipsoid(L(g, P(x, 147)), R(9, 15, 9), topC);
                if (style == OutfitStyle.TopStreetJacket)
                    b.Ellipsoid(L(g, P(x, 146)), R(9.4f, 2.2f, 9.4f), OutfitItem.Hex("#FF8A7A"));
                if (style == OutfitStyle.TopJacket)
                    b.Ellipsoid(L(g, P(x, 158)), R(8.4f, 3, 8.4f), OutfitItem.Hex("#FFE27A"));
            }
        }

        // ---------- head ----------

        void BuildHead(CharacterAppearance a, Color skin, OutfitItem hair, OutfitItem hat, OutfitItem glasses)
        {
            var b = B(G.Head);
            b.Ellipsoid(L(G.Head, headC), headR, skin, 1f, null, 32);
            foreach (var side in new[] { -1f, 1f })
                b.Ellipsoid(L(G.Head, headC + new Vector3(side * headR.x * 0.97f, -4 * s, -2 * s)), R(5, 7, 4), skin);

            BuildFace(a.face, skin);
            if (hair != null) BuildHair(hair, hat);
            if (hat != null) BuildHat(hat);
            if (glasses != null && glasses.style != OutfitStyle.GlassesGogglesNeck) BuildGlasses(glasses);
        }

        void Dot(float x, float y, float rx, float ry, Color c, float lift = 0.004f)
        {
            var p = OnHead(x, y, out var n, lift);
            B(G.Head).Ellipsoid(L(G.Head, p), R(rx, ry, 1.2f), c, 0f, Quaternion.LookRotation(n, Vector3.up), 12);
        }

        /// <summary>Stroke from (x1,y) to (x2,y) bulging up (sag &gt; 0) or down (sag &lt; 0), in SVG units.</summary>
        void Arc(float x1, float x2, float y, float sag, float thick, Color c, float lift = 0.004f)
        {
            float w = Mathf.Abs(x2 - x1) * 0.5f, h = Mathf.Max(0.3f, Mathf.Abs(sag));
            float r = (w * w + h * h) / (2f * h);
            float half = Mathf.Asin(Mathf.Clamp(w / r, -1f, 1f)) * Mathf.Rad2Deg;
            bool up = sag > 0f;
            float apexY = up ? y - h : y + h;
            var p = OnHead((x1 + x2) * 0.5f, apexY, out var n, lift);
            var rot = Quaternion.LookRotation(n, Vector3.up);
            var centre = p + rot * new Vector3(0f, (up ? -1f : 1f) * r * s, 0f);
            float mid = up ? 90f : 270f;
            B(G.Head).Torus(L(G.Head, centre), r * s, thick * 0.5f * s, c, 0f, rot, mid - half, mid + half, 10, 5);
        }

        void BuildFace(FaceStyle face, Color skin)
        {
            var ink = OutfitItem.Hex("#3A3030");
            var blush = Color.Lerp(skin, OutfitItem.Hex("#FFB3B3"), 0.85f);
            Dot(52, 98, 8, 5, blush, 0.002f);
            Dot(108, 98, 8, 5, blush, 0.002f);

            void BeanEyes(bool highlight, float scale = 1f)
            {
                foreach (var x in new[] { 64f, 96f })
                {
                    Dot(x, 86, 4.5f * scale, 5.5f * scale, ink);
                    if (highlight) Dot(x - 1.5f, 84, 1.6f, 1.6f, Color.white, 0.007f);
                }
            }

            switch (face)
            {
                case FaceStyle.Happy:
                    Arc(58, 70, 88, 4, 3, ink); Arc(90, 102, 88, 4, 3, ink);
                    Dot(80, 102, 7, 4.5f, OutfitItem.Hex("#E36A6A"));
                    break;
                case FaceStyle.Calm:
                case FaceStyle.Strict:
                    Arc(58, 70, 88, 3.5f, 3, ink); Arc(90, 102, 88, 3.5f, 3, ink);
                    Arc(75, 85, 104, -2, 2.5f, ink);
                    break;
                case FaceStyle.Sleepy:
                    Arc(58, 70, 90, -2.5f, 3, ink); Arc(90, 102, 90, -2.5f, 3, ink);
                    Dot(80, 105, 3.5f, 4.5f, OutfitItem.Hex("#C9706E"));
                    break;
                case FaceStyle.Studious:
                    BeanEyes(false, 0.9f);
                    Arc(56, 72, 101, -1.5f, 2.5f, OutfitItem.Hex("#B9A6E0"));
                    Arc(88, 104, 101, -1.5f, 2.5f, OutfitItem.Hex("#B9A6E0"));
                    Arc(76, 84, 107, 0.3f, 2.5f, ink);
                    break;
                case FaceStyle.Stern:
                    BeanEyes(false);
                    Arc(56, 70, 78, 0.8f, 3, OutfitItem.Hex("#6E5548"));
                    Arc(90, 104, 78, 0.8f, 3, OutfitItem.Hex("#6E5548"));
                    Arc(75, 85, 106, 2, 2.5f, ink);
                    break;
                case FaceStyle.Neutral:
                    BeanEyes(true);
                    Arc(75, 85, 103, 0.3f, 2.5f, ink);
                    break;
                case FaceStyle.Cheerful:
                    BeanEyes(true);
                    Arc(72, 88, 100, -4, 2.8f, ink);
                    break;
                default:
                    BeanEyes(true);
                    Arc(75, 85, 100, -2.5f, 2.5f, ink);
                    break;
            }
        }

        void BuildHair(OutfitItem hair, OutfitItem hat)
        {
            var b = B(G.Head);
            Color c = hair.color;
            if (hat != null && hat.style == OutfitStyle.HatDragonHood) return; // the hood hides all hair (long hair would poke out)
            bool covered = hat != null && (hat.style == OutfitStyle.HatHelmet || hat.style == OutfitStyle.HatCap || hat.style == OutfitStyle.HatCapBack);
            if (hair.style == OutfitStyle.HairMiddlePart && !covered)
                b.Ellipsoid(L(G.Head, hairC + R(0, 3, -9)), hairR, c, 1f, null, 32); // set back: the parting shows the forehead
            else if (!covered) b.Ellipsoid(L(G.Head, hairC), hairR, c, 1f, null, 32);
            else b.Ellipsoid(L(G.Head, hairC + R(0, -8, 0)), Vector3.Scale(hairR, new Vector3(1f, 0.95f, 1f)), c, 1f, null, 32);

            switch (hair.style)
            {
                case OutfitStyle.HairShort:
                    if (covered) break;
                    // Side-swept fringe tuft.
                    b.Ellipsoid(L(G.Head, OnEllipsoid(hairC, hairR, 68, 54, out _, -0.012f)), R(24, 10, 12), c, 1f, Quaternion.Euler(-10, 0, 14), 16);
                    break;
                case OutfitStyle.HairMiddlePart:
                    if (covered) break;
                    // 中分: two fringe curtains swept out from a centre parting, longer at the sides.
                    // Two curtains falling from the crown to the temples leave a Λ of forehead in the middle.
                    foreach (var (x, tilt) in new[] { (63f, 32f), (97f, -32f) })
                        b.Ellipsoid(L(G.Head, OnEllipsoid(hairC, hairR, x, 56, out _, -0.03f)), R(25, 9, 9), c, 1f, Quaternion.Euler(-20, 0, tilt), 16);
                    foreach (var side in new[] { -1f, 1f })
                        b.Ellipsoid(L(G.Head, headC + R(side * 45, -6, -4)), R(10, 20, 22), c);
                    break;
                case OutfitStyle.HairLong:
                    b.Ellipsoid(L(G.Head, headC + R(0, -26, -16)), R(54, 54, 34), c, 1f, null, 18);
                    break;
                case OutfitStyle.HairStraightLong:
                    b.RoundedBox(L(G.Head, headC + R(0, -30, -22)), R(110, 114, 60), 28 * s, c);
                    break;
                case OutfitStyle.HairBob:
                    foreach (var side in new[] { -1f, 1f })
                        b.Ellipsoid(L(G.Head, headC + R(side * 44, -2, -6)), R(11, 22, 26), c);
                    b.Ellipsoid(L(G.Head, headC + R(0, -6, -14)), R(52, 34, 36), c);
                    break;
                case OutfitStyle.HairPonytail:
                    b.Ellipsoid(L(G.Head, headC + R(-48, -14, -18)), R(14, 26, 14), c, 1f, Quaternion.Euler(0, 0, -12), 16);
                    b.Sphere(L(G.Head, headC + R(-40, 18, -14)), 6 * s, OutfitItem.Hex("#FF8A7A"));
                    break;
                case OutfitStyle.HairBun:
                    b.Sphere(L(G.Head, P(80, 24, -6 * s)), 15 * s, c);
                    break;
                case OutfitStyle.HairMessy:
                {
                    float[] ang = { -70, -42, -15, 12, 40, 68 };
                    for (int i = 0; i < ang.Length; i++)
                    {
                        var dir = Quaternion.Euler(i % 2 == 0 ? -12 : 10, 0, ang[i]) * Vector3.up;
                        var basePos = hairC + Vector3.Scale(dir, hairR) * 0.82f;
                        b.Frustum(L(G.Head, basePos), 13 * s, 0f, 22 * s, c, 1f, Quaternion.FromToRotation(Vector3.up, dir), 8);
                    }
                    break;
                }
                case OutfitStyle.HairCurly:
                {
                    var pts = new[] { (34f, 66f), (48f, 42f), (72f, 32f), (96f, 32f), (116f, 44f), (128f, 66f) };
                    foreach (var (x, y) in pts)
                    {
                        b.Sphere(L(G.Head, P(x, y, 2 * s)), 16 * s, c, 1f, 12);
                        b.Sphere(L(G.Head, P(x, y + 6, -22 * s)), 16 * s, c, 1f, 12);
                    }
                    b.Ellipsoid(L(G.Head, headC + R(0, -4, -18)), R(50, 44, 34), c, 1f, null, 16);
                    break;
                }
            }
        }

        void BuildHat(OutfitItem hat)
        {
            var b = B(G.Head);
            switch (hat.style)
            {
                case OutfitStyle.HatCap:
                {
                    var baseC = headC + R(0, 10, -2);
                    b.Dome(L(G.Head, baseC), Vector3.Scale(headR, new Vector3(1.1f, 1.08f, 1.14f)), hat.color, 0.5f, null, 28);
                    b.Ellipsoid(L(G.Head, baseC + new Vector3(0f, -0.004f, headR.z * 0.95f)), R(34, 3.5f, 24), hat.color);
                    b.Sphere(L(G.Head, baseC + new Vector3(0, headR.y * 1.08f, 0)), 4 * s, hat.accent);
                    break;
                }
                case OutfitStyle.HatCapBack:
                {
                    var baseC = headC + R(0, 10, -2);
                    b.Dome(L(G.Head, baseC), Vector3.Scale(headR, new Vector3(1.1f, 1.08f, 1.14f)), hat.color, 0.5f, null, 28);
                    b.Ellipsoid(L(G.Head, baseC + new Vector3(0f, -0.004f, -headR.z * 0.95f)), R(30, 3.5f, 22), hat.color);
                    break;
                }
                case OutfitStyle.HatHeadband:
                {
                    var y = 64f;
                    float dy = (P(80, y).y - hairC.y) / hairR.y;
                    float k = Mathf.Sqrt(Mathf.Max(0.05f, 1f - dy * dy));
                    b.Frustum(L(G.Head, P(80, y + 5, hairC.z)), hairR.x * k + 0.006f, hairR.x * k + 0.004f, 10 * s, hat.color, 1f, null, 24,
                        new Vector2(1f, hairR.z / hairR.x));
                    break;
                }
                case OutfitStyle.HatDragonHood:
                {
                    // 小黄龙兜帽: hood round the face, two cartoon eyes on top, cream horns, a row of little spikes.
                    var hoodC = headC + R(0, 6, -3);
                    var hoodR = Vector3.Scale(headR, new Vector3(1.14f, 1.12f, 1.18f));
                    b.Dome(L(G.Head, hoodC), hoodR, hat.color, 0.5f, null, 28);
                    b.Ellipsoid(L(G.Head, headC + R(0, -10, -22)), R(57, 47, 36), hat.color, 1f, null, 22);
                    foreach (var side in new[] { -1f, 1f })
                        b.Ellipsoid(L(G.Head, headC + R(side * 50, -10, -12)), R(9, 24, 24), hat.color);
                    var ink = OutfitItem.Hex("#2E2A2A");
                    foreach (var x in new[] { 63f, 97f })
                    {
                        var eye = OnEllipsoid(hoodC, hoodR, x, 34, out var n, 0.002f);
                        b.Sphere(L(G.Head, eye), 9 * s, Color.white, 1f, 12);
                        b.Sphere(L(G.Head, eye + n * 6 * s + Vector3.down * 1.5f * s), 4.5f * s, ink, 0f, 10);
                    }
                    foreach (var x in new[] { 52f, 108f })
                    {
                        var horn = OnEllipsoid(hoodC, hoodR, x, 30, out var n, -0.004f);
                        b.Frustum(L(G.Head, horn), 6 * s, 1.6f * s, 16 * s, hat.accent, 1f, Quaternion.FromToRotation(Vector3.up, (n + Vector3.up * 1.5f).normalized), 10);
                    }
                    var spikeC = Color.Lerp(hat.color, OutfitItem.Hex("#FF9F43"), 0.55f);
                    for (int i = 0; i < 3; i++)
                    {
                        var dir = Quaternion.Euler(-25f - i * 30f, 0f, 0f) * Vector3.up; // over the top towards the back
                        var p = hoodC + Vector3.Scale(dir, hoodR) * 0.98f;
                        if (i > 0) p = headC + R(0, -10, -22) + Vector3.Scale(dir, R(57, 47, 36)) * 0.98f;
                        b.Frustum(L(G.Head, p), 5 * s, 0.6f * s, 9 * s, spikeC, 1f, Quaternion.FromToRotation(Vector3.up, dir), 8);
                    }
                    break;
                }
                case OutfitStyle.HatNightcap:
                {
                    var baseC = headC + R(0, 12, -2);
                    b.Frustum(L(G.Head, baseC + R(0, 8, 0)), headR.x * 1.08f, headR.x * 1.06f, 8 * s, hat.accent, 1f, null, 24, new Vector2(1f, headR.z / headR.x));
                    b.Dome(L(G.Head, baseC + R(0, 14, 0)), Vector3.Scale(headR, new Vector3(1.04f, 0.6f, 1.06f)), hat.color, 0.5f, null, 22);
                    var tipBase = baseC + R(20, 38, -4);
                    b.Frustum(L(G.Head, tipBase), 20 * s, 3 * s, 46 * s, hat.color, 1f, Quaternion.Euler(0, 0, -70), 12);
                    b.Sphere(L(G.Head, tipBase + Quaternion.Euler(0, 0, -70) * Vector3.up * 46 * s), 8 * s, hat.accent);
                    break;
                }
                case OutfitStyle.HatHairFlower:
                {
                    var p = OnEllipsoid(hairC, hairR, 110, 38, out var n, 0.008f);
                    b.Sphere(L(G.Head, p), 7 * s, hat.color, 1f, 10);
                    b.Sphere(L(G.Head, p + R(7, 5, -1)), 5 * s, hat.accent, 1f, 8);
                    break;
                }
                case OutfitStyle.HatMortarboard:
                {
                    var top = headC + new Vector3(0f, headR.y * 1.06f + 8 * s, 0f);
                    b.Frustum(L(G.Head, top - R(0, 14, 0)), 32 * s, 32 * s, 15 * s, hat.color, 1f, null, 18, new Vector2(1f, headR.z / headR.x));
                    b.RoundedBox(L(G.Head, top + R(0, 2, 0)), R(124, 4, 124), 1.5f * s, hat.color, 1f, Quaternion.Euler(0, 45, 0));
                    var tassel = top + R(-56, 2, 0);
                    b.Stick(L(G.Head, top + R(0, 4.5f, 0)), L(G.Head, tassel), 1.2f * s, hat.accent);
                    b.Stick(L(G.Head, tassel), L(G.Head, tassel - R(0, 24, 0)), 1.5f * s, hat.accent);
                    b.Sphere(L(G.Head, tassel - R(0, 26, 0)), 4 * s, hat.accent);
                    break;
                }
                case OutfitStyle.HatBowTop:
                {
                    var p = OnEllipsoid(hairC, hairR, 80, 26, out var n, 0.006f);
                    var rot = Quaternion.LookRotation(n, Vector3.up);
                    b.Sphere(L(G.Head, p), 4 * s, hat.accent);
                    foreach (var side in new[] { -1f, 1f })
                        b.Frustum(L(G.Head, p), 0.5f * s, 11 * s, 15 * s, hat.color, 1f, rot * Quaternion.Euler(0, 0, side * 90f), 10, new Vector2(1f, 0.45f));
                    break;
                }
                case OutfitStyle.HatHelmet:
                {
                    var baseC = headC + R(0, 2, -1);
                    var r = Vector3.Scale(headR, new Vector3(1.12f, 1.2f, 1.14f));
                    b.Dome(L(G.Head, baseC), r, hat.color, 0.5f, null, 28);
                    b.Frustum(L(G.Head, baseC + R(0, 8, 0)), r.x * 0.985f, r.x * 0.965f, 5 * s, hat.accent, 1f, null, 22, new Vector2(1f, r.z / r.x));
                    break;
                }
                case OutfitStyle.HatGoggles:
                {
                    const float y = 47f;
                    float dy = (P(80, y).y - hairC.y) / hairR.y;
                    float scale = Mathf.Sqrt(Mathf.Max(0.05f, 1f - dy * dy));
                    b.Frustum(L(G.Head, P(80, y + 8, hairC.z)), hairR.x * scale * 1.03f, hairR.x * scale * 0.99f, 16 * s, hat.color, 1f, null, 22,
                        new Vector2(1f, hairR.z / hairR.x));
                    foreach (var x in new[] { 64f, 96f })
                    {
                        var p = OnEllipsoid(hairC, hairR, x, y, out var n, 0.03f);
                        b.Ellipsoid(L(G.Head, p), R(7, 7, 2.2f), hat.accent, 0f, Quaternion.LookRotation(n, Vector3.up));
                    }
                    break;
                }
                case OutfitStyle.HatHairClip:
                {
                    var p = OnEllipsoid(hairC, hairR, 112, 36, out var n, 0.01f);
                    var rot = Quaternion.LookRotation(n, Vector3.up);
                    b.Sphere(L(G.Head, p), 4 * s, hat.accent);
                    foreach (var side in new[] { -1f, 1f })
                        b.Frustum(L(G.Head, p), 0.5f * s, 10 * s, 14 * s, hat.color, 1f, rot * Quaternion.Euler(0, 0, side * 90f), 10, new Vector2(1f, 0.45f));
                    break;
                }
                case OutfitStyle.HatHeadphones:
                {
                    var c = headC + R(0, 2, 0);
                    float rx = hairR.x * 1.04f;
                    b.Torus(L(G.Head, c), rx, 2.6f * s, hat.color, 1f, Quaternion.identity, 0f, 180f, 18, 6);
                    foreach (var side in new[] { -1f, 1f })
                        b.RoundedBox(L(G.Head, c + new Vector3(side * rx, -6 * s, 0)), R(10, 24, 18), 5 * s, hat.color);
                    break;
                }
            }
        }

        void BuildGlasses(OutfitItem g)
        {
            var b = B(G.Head);
            if (g.style == OutfitStyle.GlassesRound)
            {
                foreach (var x in new[] { 64f, 96f })
                {
                    var p = OnHead(x, 86, out var n, 0.03f);
                    b.Torus(L(G.Head, p), 11 * s, 1.3f * s, g.color, 0f, Quaternion.LookRotation(n, Vector3.up), 0, 360, 20, 5);
                }
                b.Stick(L(G.Head, OnHead(75, 86, out _, 0.03f)), L(G.Head, OnHead(85, 86, out _, 0.03f)), 1.2f * s, g.color, 0f);
            }
            else if (g.style == OutfitStyle.GlassesSun)
            {
                foreach (var x in new[] { 64f, 96f })
                {
                    var p = OnHead(x, 85, out var n, 0.012f);
                    b.RoundedBox(L(G.Head, p), R(24, 14, 3), 6 * s, g.color, 0f, Quaternion.LookRotation(n, Vector3.up));
                }
                b.Stick(L(G.Head, OnHead(76, 84, out _, 0.016f)), L(G.Head, OnHead(84, 84, out _, 0.016f)), 1.5f * s, g.color, 0f);
            }
            else if (g.style == OutfitStyle.GlassesHalfMoon)
            {
                Arc(54, 74, 92, -5, 2.5f, g.color, 0.02f);
                Arc(86, 106, 92, -5, 2.5f, g.color, 0.02f);
            }
        }

        void BuildNeckGoggles(OutfitItem g, float build)
        {
            var p = OnTorso(80, 124, out var n, 0.01f);
            B(G.Body).RoundedBox(p, new Vector3(40 * s * Mathf.Min(build, 1.1f), 12 * s, 5 * s), 6 * s, g.color, 1f, Quaternion.LookRotation(n, Vector3.up));
        }

        // ---------- back & hand items ----------

        void BuildBack(OutfitItem back, float build)
        {
            var b = B(G.Body);
            float depth = torsoDomeR.z;
            var strap = back.style == OutfitStyle.BackDeliveryBox ? OutfitItem.Hex("#4F5D75") : back.color;
            foreach (var x in new[] { 80 - 17 * build, 80 + 17 * build })
            {
                Vector3 prev = OnTorso(x, 126, out _, 0.006f);
                for (float y = 136; y <= 166; y += 10)
                {
                    var next = OnTorso(x, y, out _, 0.006f);
                    b.Stick(prev, next, 2.5f * s, strap);
                    prev = next;
                }
            }
            if (back.style == OutfitStyle.BackDeliveryBox)
            {
                var c = P(80, 128, -depth - 26 * s);
                b.RoundedBox(c, R(54, 56, 50), 9 * s, back.color);
                b.RoundedBox(c + R(0, 2, 0), R(55, 5, 51), 2 * s, back.accent);
            }
            else
            {
                var c = P(80, 146, -depth - 9 * s);
                b.RoundedBox(c, R(42, 44, 20), 9 * s, back.color);
                b.RoundedBox(c + R(0, -8, -9), R(30, 16, 6), 5 * s, Color.Lerp(back.color, Color.white, 0.25f));
            }
        }

        static bool HoldsRight(OutfitStyle style) =>
            style == OutfitStyle.HandBook || style == OutfitStyle.HandKeys || style == OutfitStyle.HandSheetMusic || style == OutfitStyle.HandBag;

        /// <summary>Hand-held items, modelled in the arm's space; the animator keeps that arm raised forward.</summary>
        void BuildHandItem(OutfitItem item)
        {
            var g = HoldsRight(item.style) ? G.ArmR : G.ArmL;
            var b = B(g);
            var hand = new Vector3(0f, -24 * s, 6 * s);
            var up = Quaternion.Euler(CharacterAnimator.HoldAngle, 0f, 0f);
            Vector3 H(float x, float y, float z) => hand + up * R(x, y, z);
            float side = g == G.ArmR ? 1f : -1f;
            switch (item.style)
            {
                case OutfitStyle.HandBook:
                    b.RoundedBox(H(-side * 8, 6, 8), R(30, 36, 9), 3 * s, item.color, 1f, up);
                    b.Stick(H(-side * 8 - 9, 12, 13), H(-side * 8 + 9, 12, 13), 1.5f * s, item.accent);
                    b.Stick(H(-side * 8 - 9, 4, 13), H(-side * 8 + 3, 4, 13), 1.5f * s, item.accent);
                    break;
                case OutfitStyle.HandRiceBowl:
                    b.Frustum(H(0, 2, 16), 9 * s, 19 * s, 12 * s, item.color, 1f, up, 16);
                    b.Ellipsoid(H(0, 15, 16), R(17, 9, 17), Color.white);
                    b.Stick(H(4, 16, 18), H(20, 42, 22), 1.3f * s, item.accent);
                    b.Stick(H(9, 16, 14), H(26, 40, 18), 1.3f * s, item.accent);
                    break;
                case OutfitStyle.HandPointer:
                    b.Stick(H(0, 0, 8), H(-side * 20, 52, 30), 1.6f * s, item.color);
                    break;
                case OutfitStyle.HandClipboard:
                    b.RoundedBox(H(0, 8, 12), R(28, 36, 3), 3 * s, item.color, 1f, up);
                    b.RoundedBox(H(0, 6, 14), R(20, 24, 1), 1 * s, item.accent, 1f, up);
                    break;
                case OutfitStyle.HandKeys:
                    b.Torus(H(0, -6, 6), 7 * s, 1.6f * s, item.color, 1f, up, 0, 360, 14, 5);
                    foreach (var dx in new[] { -4f, 0f, 4f })
                        b.Stick(H(dx * 0.6f, -12, 6), H(dx, -22, 7), 1.5f * s, item.color);
                    break;
                case OutfitStyle.HandSheetMusic:
                    b.RoundedBox(H(-side * 6, 8, 10), R(28, 34, 2), 1.5f * s, item.color, 1f, up);
                    for (int i = 0; i < 3; i++)
                        b.Stick(H(-side * 6 - 8, 16 - i * 8, 11.5f), H(-side * 6 + (i == 2 ? 2 : 8), 16 - i * 8, 11.5f), 1f * s, item.accent);
                    break;
                case OutfitStyle.HandFlask:
                    b.Frustum(H(0, -2, 14), 17 * s, 5 * s, 24 * s, item.color, 1f, up, 16);
                    b.Frustum(H(0, -2.5f, 14), 17.5f * s, 12.5f * s, 8 * s, item.accent, 1f, up, 16);
                    b.Frustum(H(0, 20, 14), 5 * s, 5.5f * s, 14 * s, item.color, 1f, up, 10);
                    break;
                case OutfitStyle.HandFlowers:
                    b.Stick(H(0, -2, 10), H(4, 26, 12), 1.5f * s, item.color);
                    b.Sphere(H(4, 30, 12), 7 * s, item.accent, 1f, 10);
                    b.Sphere(H(-4, 25, 12), 6 * s, OutfitItem.Hex("#FFC4D6"), 1f, 10);
                    b.Sphere(H(10, 24, 12), 6 * s, OutfitItem.Hex("#FFD27F"), 1f, 10);
                    break;
                case OutfitStyle.HandBag:
                    b.RoundedBox(H(-side * 4, -10, 8), R(22, 16, 10), 5 * s, item.color, 1f, up);
                    b.Torus(H(-side * 4, -2, 8), 6 * s, 1.2f * s, item.accent, 1f, up, 0, 180, 10, 5);
                    break;
                case OutfitStyle.HandPillow:
                    b.RoundedBox(H(0, 4, 16), R(40, 28, 14), 11 * s, item.color, 1f, up);
                    break;
                case OutfitStyle.HandDiploma:
                {
                    var roll = up * Quaternion.Euler(0, 0, 70);
                    b.Frustum(H(-12, 6, 10), 6 * s, 6 * s, 36 * s, item.color, 1f, roll, 10);
                    b.Frustum(H(-1, 10, 10), 6.6f * s, 6.6f * s, 6 * s, item.accent, 1f, roll, 10);
                    break;
                }
                case OutfitStyle.HandCamera:
                    b.RoundedBox(H(0, 4, 14), R(24, 16, 12), 3 * s, item.color, 1f, up);
                    b.Frustum(H(0, 4, 22), 6 * s, 5 * s, 8 * s, item.accent, 1f, up * Quaternion.Euler(90, 0, 0), 12);
                    break;
                case OutfitStyle.HandBasketball:
                {
                    var c = H(0, 4, 18);
                    b.Sphere(c, 14 * s, item.color, 1f, 18);
                    foreach (var rot in new[] { Quaternion.identity, Quaternion.Euler(90, 0, 0), Quaternion.Euler(0, 0, 90) })
                        b.Torus(c, 14.2f * s, 0.7f * s, item.accent, 0f, up * rot, 0, 360, 24, 4);
                    break;
                }
                case OutfitStyle.HandMilkTea:
                    b.Frustum(H(0, -4, 12), 6 * s, 9 * s, 30 * s, item.color, 1f, up, 12);
                    b.Frustum(H(0, 26, 12), 10 * s, 10 * s, 3 * s, Color.white, 1f, up, 12);
                    b.Stick(H(2, 28, 12), H(5, 44, 12), 1.5f * s, item.accent);
                    break;
            }
        }

#if UNITY_EDITOR
        public void ConfigurePlaceholders(Renderer[] hide) => placeholders = hide;
#endif
    }
}
