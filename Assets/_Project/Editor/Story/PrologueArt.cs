using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace CampusRx.Editor.Story
{
    /// <summary>
    /// Paints the prologue's flat, blue-grey silhouette art (城市清晨 / 地铁 / 工位 / 雨夜) into Art/Prologue/*.png.
    /// Everything is drawn from code so the look can be re-tuned here; the only colour in the prologue is the pink
    /// cherry petal at the end (added at runtime). Layer size 2112×1188 = 1920×1080 + 10 % for slow pans.
    /// </summary>
    internal static class PrologueArt
    {
        public const string Dir = GreyboxKit.Root + "/Art/Prologue";
        public const int LW = 2112, LH = 1188;

        static Color C(float r, float g, float b, float a = 1f) => new Color(r, g, b, a);
        static Color Clear => new Color(0f, 0f, 0f, 0f);

        public struct Result
        {
            /// <summary>Monitors in the office background (x, y, w, h in layer pixels, y down); the first one is the player's.</summary>
            public List<Vector4> officeMonitors;
            public Vector2 officeClock;
            public Vector2 phoneSpot;
        }

        public static Result PaintAll()
        {
            var r = new Result { officeMonitors = new List<Vector4>() };
            CityFar(); CityMid(); CityFront();
            Walker("walker_a", 0, false); Walker("walker_b", 1, false);
            Walker("walkerp_a", 0, true); Walker("walkerp_b", 1, true);
            Subway(); Rider("rider_hold", true, 11); Rider("rider_hold2", true, 23); Rider("rider_phone", false, 37);
            r.officeClock = Office(r.officeMonitors); OfficeFront(); ClockFace();
            r.phoneSpot = RainBack(); RainFront();
            SoftDot(); Rounded("rounded");
            AssetDatabase.Refresh();
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { Dir }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (AssetImporter.GetAtPath(path) is TextureImporter ti)
                {
                    bool changed = ti.mipmapEnabled || ti.wrapMode != TextureWrapMode.Clamp || !ti.alphaIsTransparency || ti.maxTextureSize != 4096;
                    ti.mipmapEnabled = false;
                    ti.wrapMode = TextureWrapMode.Clamp;
                    ti.alphaIsTransparency = true;
                    ti.maxTextureSize = 4096;
                    ti.textureCompression = TextureImporterCompression.CompressedHQ;
                    ti.npotScale = TextureImporterNPOTScale.None;
                    if (path.EndsWith("rounded.png"))
                    {
                        ti.textureType = TextureImporterType.Sprite;
                        ti.spriteBorder = new Vector4(24, 24, 24, 24);
                        changed = true;
                    }
                    if (changed) ti.SaveAndReimport();
                }
            }
            return r;
        }

        static string P(string name) => $"{Dir}/{name}.png";

        // ------------------------------------------------------------------ figures

        /// <summary>Pose in figure units (feet at 0, y up, about 7.6 units tall).</summary>
        struct Pose
        {
            public Vector2 footL, footR, elbowL, handL, elbowR, handR, head;
            public float shoulder, waist, coat; // half widths; coat = hem height (0 = no coat)
            public bool bun, briefcase, bag, side;
        }

        static Pose Standing(System.Random rng)
        {
            float s = 0.9f + (float)rng.NextDouble() * 0.15f;
            return new Pose
            {
                footL = new Vector2(-0.3f, 0.2f), footR = new Vector2(0.3f, 0.2f),
                elbowL = new Vector2(-0.98f, 4.9f), handL = new Vector2(-0.95f, 3.7f),
                elbowR = new Vector2(0.98f, 4.9f), handR = new Vector2(0.95f, 3.7f),
                head = new Vector2(0f, 7.05f), shoulder = 0.9f * s, waist = 0.68f * s,
                coat = rng.NextDouble() < 0.5 ? 2.5f + (float)rng.NextDouble() * 0.6f : 0f,
                bun = rng.NextDouble() < 0.35,
                bag = rng.NextDouble() < 0.4,
            };
        }

        static void Person(SilhouettePainter p, Vector2 feet, float height, Color c, Pose q)
        {
            float u = height / 7.6f;
            Vector2 W(Vector2 v) => new Vector2(feet.x + v.x * u, feet.y - v.y * u);
            // legs: thigh to ankle, narrowing; shoes
            p.Taper(W(new Vector2(-0.3f, 3.75f)), W(q.footL + new Vector2(0f, 0.15f)), 0.34f * u, 0.15f * u, c);
            p.Taper(W(new Vector2(0.3f, 3.75f)), W(q.footR + new Vector2(0f, 0.15f)), 0.34f * u, 0.15f * u, c);
            p.Taper(W(q.footL + new Vector2(0.02f, 0.08f)), W(q.footL + new Vector2(-0.32f, 0f)), 0.16f * u, 0.11f * u, c);
            p.Taper(W(q.footR + new Vector2(-0.02f, 0.08f)), W(q.footR + new Vector2(q.side ? -0.32f : 0.32f, 0f)), 0.16f * u, 0.11f * u, c);
            // torso: sloped shoulders, a slight waist, hips (or a coat that flares)
            float hem = q.coat > 0f ? q.coat : 3.55f, hemW = q.coat > 0f ? q.waist + 0.22f : q.waist + 0.08f;
            p.Polygon(new[]
            {
                W(new Vector2(-0.24f, 6.62f)), W(new Vector2(0.24f, 6.62f)), W(new Vector2(q.shoulder - 0.1f, 6.28f)),
                W(new Vector2(q.shoulder, 6.0f)), W(new Vector2(q.waist, 4.55f)), W(new Vector2(hemW, hem)),
                W(new Vector2(-hemW, hem)), W(new Vector2(-q.waist, 4.55f)), W(new Vector2(-q.shoulder, 6.0f)), W(new Vector2(-q.shoulder + 0.1f, 6.28f)),
            }, c);
            p.Circle(W(new Vector2(-q.shoulder + 0.2f, 6.02f)).x, W(new Vector2(0f, 6.02f)).y, 0.26f * u, c);
            p.Circle(W(new Vector2(q.shoulder - 0.2f, 6.02f)).x, W(new Vector2(0f, 6.02f)).y, 0.26f * u, c);
            p.Taper(W(new Vector2(0f, 6.5f)), W(new Vector2(0f, 6.85f)), 0.2f * u, 0.15f * u, c); // neck
            // arms: upper arm and forearm, narrowing to the wrist, a small hand
            Vector2 sl = new Vector2(-q.shoulder + 0.18f, 6.02f), sr = new Vector2(q.shoulder - 0.18f, 6.02f);
            p.Taper(W(sl), W(q.elbowL), 0.23f * u, 0.17f * u, c); p.Taper(W(q.elbowL), W(q.handL), 0.17f * u, 0.12f * u, c);
            p.Taper(W(sr), W(q.elbowR), 0.23f * u, 0.17f * u, c); p.Taper(W(q.elbowR), W(q.handR), 0.17f * u, 0.12f * u, c);
            var hl = W(q.handL); p.Ellipse(hl.x, hl.y, 0.13f * u, 0.17f * u, c);
            var hr = W(q.handR); p.Ellipse(hr.x, hr.y, 0.13f * u, 0.17f * u, c);
            // head: face oval, ears, hair mass (bun or a side part), chin taper
            var h = W(q.head);
            p.Ellipse(h.x, h.y, 0.42f * u, 0.5f * u, c);
            if (q.side)
                p.Ellipse(h.x + 0.4f * u, h.y + 0.08f * u, 0.1f * u, 0.12f * u, c); // nose
            else
            {
                p.Ellipse(h.x - 0.41f * u, h.y + 0.02f * u, 0.08f * u, 0.13f * u, c);
                p.Ellipse(h.x + 0.41f * u, h.y + 0.02f * u, 0.08f * u, 0.13f * u, c);
            }
            if (q.bun)
            {
                p.Ellipse(h.x, h.y - 0.12f * u, 0.47f * u, 0.46f * u, c);
                p.Circle(h.x + 0.08f * u, h.y - 0.62f * u, 0.22f * u, c);
            }
            else
                p.Ellipse(h.x + (q.side ? -0.08f : 0.04f) * u, h.y - 0.18f * u, 0.47f * u, 0.38f * u, c);
            if (q.briefcase)
            {
                var hand = W(q.handR);
                p.Rect(hand.x - 0.55f * u, hand.y + 0.08f * u, 1.1f * u, 0.8f * u, c, 0.1f * u);
                p.Capsule(new Vector2(hand.x - 0.2f * u, hand.y + 0.05f * u), new Vector2(hand.x + 0.2f * u, hand.y + 0.05f * u), 0.06f * u, c);
            }
            else if (q.bag)
            {
                // shoulder bag: strap across the body, bag at the opposite hip
                p.Capsule(W(new Vector2(-q.shoulder + 0.3f, 6.2f)), W(new Vector2(q.waist + 0.25f, 4.0f)), 0.06f * u, c);
                var b = W(new Vector2(q.waist + 0.3f, 3.9f));
                p.Rect(b.x - 0.35f * u, b.y - 0.3f * u, 0.7f * u, 0.65f * u, c, 0.12f * u);
            }
        }

        // ------------------------------------------------------------------ 1. city morning

        static void CityFar()
        {
            var p = new SilhouettePainter(LW, LH, Color.black);
            p.Gradient((0f, C(0.10f, 0.13f, 0.17f)), (0.62f, C(0.40f, 0.45f, 0.51f)), (0.75f, C(0.47f, 0.51f, 0.56f)), (1f, C(0.30f, 0.34f, 0.39f)));
            p.Circle(1480f, 470f, 64f, C(0.80f, 0.80f, 0.77f, 0.30f), 40f); // pale sun behind haze
            p.Circle(1480f, 470f, 40f, C(0.86f, 0.85f, 0.80f, 0.45f), 6f);
            var rng = new System.Random(5);
            float horizon = 900f;
            for (float x = -20f; x < LW; )
            {
                float w = 50f + (float)rng.NextDouble() * 120f, h = 160f + (float)rng.NextDouble() * 330f;
                p.Rect(x, horizon - h, w, h + 300f, C(0.31f, 0.36f, 0.42f));
                if (rng.NextDouble() < 0.2) p.Rect(x + w * 0.4f, horizon - h - 40f, 4f, 40f, C(0.31f, 0.36f, 0.42f));
                x += w + (float)rng.NextDouble() * 10f;
            }
            p.SavePng(P("p1_far"));
        }

        static void CityMid()
        {
            var p = new SilhouettePainter(LW + 200, LH, Clear);
            var rng = new System.Random(9);
            float ground = 960f;
            Color wall = C(0.19f, 0.23f, 0.28f), off = C(0.23f, 0.27f, 0.32f), lit = C(0.76f, 0.70f, 0.56f, 0.9f);
            for (float x = -30f; x < p.W; )
            {
                float w = 160f + (float)rng.NextDouble() * 220f, h = 300f + (float)rng.NextDouble() * 520f;
                p.Rect(x, ground - h, w, h + 100f, wall);
                for (float wy = ground - h + 30f; wy < ground - 40f; wy += 34f)
                    for (float wx = x + 18f; wx < x + w - 22f; wx += 26f)
                        p.Rect(wx, wy, 12f, 18f, rng.NextDouble() < 0.12 ? lit : off);
                x += w + 20f + (float)rng.NextDouble() * 60f;
            }
            p.SavePng(P("p1_mid"));
        }

        static void CityFront()
        {
            var p = new SilhouettePainter(LW + 400, LH, Clear);
            Color c = C(0.11f, 0.14f, 0.18f);
            p.Rect(0f, 1000f, p.W, LH - 1000f, c);           // pavement
            p.Rect(0f, 990f, p.W, 12f, C(0.16f, 0.19f, 0.23f)); // kerb
            for (float x = 140f; x < p.W; x += 620f)             // street lamps
            {
                p.Capsule(new Vector2(x, 1000f), new Vector2(x, 520f), 7f, c);
                p.Capsule(new Vector2(x, 520f), new Vector2(x + 70f, 500f), 6f, c);
                p.Rect(x + 50f, 492f, 60f, 16f, c, 6f);
            }
            p.SavePng(P("p1_front"));
        }

        static void Walker(string name, int phase, bool hero)
        {
            var p = new SilhouettePainter(220, 460, Clear);
            var q = Standing(new System.Random(hero ? 3 : 17));
            q.coat = hero ? 0f : 3.0f;
            q.bun = false;
            // side view, walking towards -x (left): legs and arms swing fore and aft
            float s = phase == 0 ? 1f : -1f;
            q.side = true; q.bag = false;
            q.shoulder = 0.5f; q.waist = 0.42f;
            q.footL = new Vector2(-0.55f * s, 0.2f); q.footR = new Vector2(0.55f * s, 0.2f);
            q.elbowL = new Vector2(0.22f * s, 4.95f); q.handL = new Vector2(0.5f * s, 3.95f);
            q.elbowR = new Vector2(-0.22f * s, 4.95f); q.handR = new Vector2(-0.5f * s, 3.95f);
            if (hero) { q.head = new Vector2(-0.12f, 6.85f); q.shoulder = 0.55f; } // head down, a little slumped
            Person(p, new Vector2(110f, 450f), 430f, hero ? C(0.07f, 0.09f, 0.12f) : C(0.12f, 0.15f, 0.19f), q);
            p.SavePng(P(name));
        }

        // ------------------------------------------------------------------ 2. subway

        static void Subway()
        {
            var p = new SilhouettePainter(LW, LH, Clear);
            Color wall = C(0.26f, 0.30f, 0.35f), dark = C(0.17f, 0.20f, 0.24f), metal = C(0.52f, 0.56f, 0.60f);
            p.Rect(0f, 0f, LW, 330f, wall);                    // upper wall
            p.Rect(0f, 0f, LW, 120f, C(0.32f, 0.36f, 0.41f));  // ceiling
            for (float x = 80f; x < LW; x += 520f) p.Rect(x, 52f, 360f, 26f, C(0.86f, 0.89f, 0.91f), 8f); // light strips
            p.Rect(0f, 640f, LW, LH - 640f, wall);             // lower wall
            for (float x = -60f; x < LW; x += 560f) p.Rect(x, 300f, 70f, 370f, wall, 10f); // window pillars
            p.Rect(0f, 300f, LW, 36f, dark); p.Rect(0f, 628f, LW, 30f, dark); // window frame
            p.Rect(0f, 740f, LW, 90f, C(0.20f, 0.24f, 0.29f), 12f); // bench
            p.Rect(0f, 830f, LW, LH - 830f, C(0.15f, 0.18f, 0.22f)); // floor shadow
            p.Capsule(new Vector2(-10f, 205f), new Vector2(LW + 10f, 205f), 7f, metal); // grab bar
            for (float x = 90f; x < LW; x += 150f)
            {
                p.Capsule(new Vector2(x, 205f), new Vector2(x, 262f), 4f, metal);
                p.Fill(v => Mathf.Abs((v - new Vector2(x, 282f)).magnitude - 20f) - 4f, new Rect(x - 26f, 256f, 52f, 52f), metal);
            }
            for (float x = 400f; x < LW; x += 1040f) p.Capsule(new Vector2(x, 120f), new Vector2(x, LH), 9f, metal); // poles
            p.SavePng(P("p2_car"));
        }

        static void Rider(string name, bool hold, int seed)
        {
            var p = new SilhouettePainter(420, 1100, Clear);
            var rng = new System.Random(seed);
            var q = Standing(rng);
            if (hold)
            {
                q.elbowR = new Vector2(1.0f, 7.25f); q.handR = new Vector2(0.72f, 8.2f);
            }
            else
            {
                q.elbowL = new Vector2(-0.75f, 4.75f); q.handL = new Vector2(-0.2f, 5.25f);
                q.elbowR = new Vector2(0.75f, 4.75f); q.handR = new Vector2(0.2f, 5.25f);
                q.head = new Vector2(0f, 6.85f); q.bun = false; q.coat = 0f;
            }
            Person(p, new Vector2(210f, 1180f), 1050f, hold ? C(0.11f, 0.13f, 0.17f) : C(0.06f, 0.08f, 0.11f), q);
            p.SavePng(P(name));
        }

        // ------------------------------------------------------------------ 3. office

        static Vector2 Office(List<Vector4> monitors)
        {
            var p = new SilhouettePainter(LW, LH, Color.black);
            p.Gradient((0f, C(0.13f, 0.15f, 0.19f)), (1f, C(0.18f, 0.21f, 0.25f)));
            // back window: night city
            p.Rect(120f, 150f, LW - 240f, 360f, C(0.07f, 0.09f, 0.13f));
            var rng = new System.Random(21);
            for (float x = 120f; x < LW - 120f; )
            {
                float w = 60f + (float)rng.NextDouble() * 110f, h = 80f + (float)rng.NextDouble() * 220f;
                p.Rect(x, 510f - h, w, h, C(0.11f, 0.13f, 0.17f));
                for (float wy = 510f - h + 12f; wy < 500f; wy += 18f)
                    for (float wx = x + 8f; wx < x + w - 10f; wx += 14f)
                        if (rng.NextDouble() < 0.18) p.Rect(wx, wy, 6f, 8f, C(0.62f, 0.60f, 0.52f, 0.8f));
                x += w + 6f;
            }
            for (float x = 120f; x <= LW - 120f; x += 312f) p.Rect(x - 6f, 150f, 12f, 360f, C(0.20f, 0.23f, 0.27f)); // mullions
            p.Rect(0f, 0f, LW, 70f, C(0.20f, 0.23f, 0.27f));
            for (float x = 60f; x < LW; x += 400f) p.Rect(x, 26f, 260f, 18f, C(0.80f, 0.83f, 0.85f, 0.9f), 6f); // ceiling lights
            // three rows of desks, back to front, each with partitions and monitors
            float[] rowY = { 560f, 650f, 760f };
            float[] scale = { 0.55f, 0.75f, 1.0f };
            Color[] part = { C(0.20f, 0.23f, 0.27f), C(0.17f, 0.20f, 0.24f), C(0.14f, 0.17f, 0.21f) };
            var mons = new List<Vector4>();
            for (int r = 0; r < 3; r++)
            {
                float s = scale[r], mw = 110f * s, mh = 70f * s, gap = 230f * s;
                for (float x = 40f + r * 60f; x < LW - 40f; x += gap)
                {
                    if (r == 2 && Mathf.Abs(x + mw * 0.5f - LW * 0.5f) < gap * 0.6f) continue; // the player's desk sits here (front layer)
                    float my = rowY[r] - mh - 30f * s;
                    p.Rect(x - 4f * s, my - 4f * s, mw + 8f * s, mh + 8f * s, C(0.08f, 0.09f, 0.11f), 4f * s); // bezel
                    p.Rect(x + mw * 0.45f, my + mh, mw * 0.1f, 30f * s, C(0.08f, 0.09f, 0.11f));
                    mons.Add(new Vector4(x, my, mw, mh));
                }
                p.Rect(0f, rowY[r], LW, 40f * s, part[r]);            // desk / partition top
                p.Rect(0f, rowY[r] + 40f * s, LW, LH, part[r] * 0.85f + C(0, 0, 0, 0.15f));
            }
            // the player's monitor first (front centre), then the others
            monitors.Add(new Vector4(LW * 0.5f - 210f, 590f, 420f, 250f));
            monitors.AddRange(mons);
            p.Rect(LW * 0.5f - 222f, 578f, 444f, 274f, C(0.06f, 0.07f, 0.09f), 10f);
            // wall clock frame (hands are runtime images)
            var clock = new Vector2(LW - 330f, 100f);
            p.SavePng(P("p3_bg"));
            return clock;
        }

        static void OfficeFront()
        {
            var p = new SilhouettePainter(LW, LH, Clear);
            Color c = C(0.05f, 0.06f, 0.08f);
            float cx = LW * 0.5f;
            p.Rect(0f, 880f, LW, LH - 880f, C(0.09f, 0.10f, 0.13f)); // desk
            p.Rect(cx - 30f, 850f, 60f, 40f, c);                     // monitor stand
            p.Rect(cx - 170f, 760f, 340f, 420f, C(0.07f, 0.08f, 0.10f), 40f); // chair back
            // the player from behind: shoulders slumped, head slightly forward
            p.Polygon(new[] { new Vector2(cx - 210f, 1188f), new Vector2(cx - 190f, 900f), new Vector2(cx - 120f, 840f), new Vector2(cx + 120f, 840f), new Vector2(cx + 190f, 900f), new Vector2(cx + 210f, 1188f) }, c);
            p.Capsule(new Vector2(cx - 120f, 870f), new Vector2(cx + 120f, 870f), 40f, c);
            p.Capsule(new Vector2(cx, 830f), new Vector2(cx, 800f), 34f, c);
            p.Ellipse(cx, 750f, 72f, 82f, c);
            p.SavePng(P("p3_front"));
        }

        static void ClockFace()
        {
            var p = new SilhouettePainter(256, 256, Clear);
            p.Circle(128f, 128f, 120f, C(0.24f, 0.27f, 0.31f));
            p.Circle(128f, 128f, 108f, C(0.70f, 0.72f, 0.73f));
            for (int i = 0; i < 12; i++)
            {
                float a = i * Mathf.PI / 6f;
                var dir = new Vector2(Mathf.Sin(a), -Mathf.Cos(a));
                p.Capsule(new Vector2(128f, 128f) + dir * 88f, new Vector2(128f, 128f) + dir * (i % 3 == 0 ? 72f : 80f), i % 3 == 0 ? 4f : 2.5f, C(0.22f, 0.24f, 0.27f));
            }
            p.Circle(128f, 128f, 7f, C(0.22f, 0.24f, 0.27f));
            p.SavePng(P("clock_face"));
        }

        // ------------------------------------------------------------------ 4. rainy night

        static Vector2 RainBack()
        {
            var p = new SilhouettePainter(LW, LH, Color.black);
            p.Gradient((0f, C(0.05f, 0.07f, 0.10f)), (1f, C(0.12f, 0.15f, 0.19f)));
            var rng = new System.Random(33);
            for (int i = 0; i < 150; i++) // city lights out of focus behind the wet glass
            {
                float x = (float)rng.NextDouble() * LW, y = 200f + (float)rng.NextDouble() * 650f, r = 10f + (float)rng.NextDouble() * 38f;
                bool warm = rng.NextDouble() < 0.6;
                var col = warm ? C(0.85f, 0.62f, 0.36f, 0.18f + (float)rng.NextDouble() * 0.3f) : C(0.48f, 0.60f, 0.74f, 0.15f + (float)rng.NextDouble() * 0.25f);
                p.Circle(x, y, r, col, r * 0.5f);
            }
            for (float x = 650f; x < LW; x += 760f) p.Rect(x, 0f, 26f, LH, C(0.04f, 0.05f, 0.07f)); // mullions
            p.Rect(0f, 900f, LW, 30f, C(0.08f, 0.09f, 0.12f));      // sill
            p.Rect(0f, 930f, LW, LH - 930f, C(0.06f, 0.07f, 0.09f));
            p.SavePng(P("p4_bg"));
            return new Vector2(1430f, 1035f);
        }

        static void RainFront()
        {
            var p = new SilhouettePainter(LW, LH, Clear);
            Color c = C(0.03f, 0.04f, 0.05f);
            p.Rect(0f, 1010f, LW, LH - 1010f, C(0.05f, 0.06f, 0.07f)); // desk top
            // asleep on the desk, side view: back curve, folded arms, head resting on them
            float bx = 760f;
            p.Polygon(new[]
            {
                new Vector2(bx - 330f, 1188f), new Vector2(bx - 320f, 980f), new Vector2(bx - 270f, 860f), new Vector2(bx - 160f, 800f),
                new Vector2(bx - 20f, 790f), new Vector2(bx + 90f, 830f), new Vector2(bx + 150f, 900f), new Vector2(bx + 160f, 1010f), new Vector2(bx - 120f, 1188f),
            }, c);
            p.Rect(bx - 40f, 950f, 420f, 70f, c, 34f);                // folded arms on the desk
            p.Ellipse(bx + 160f, 905f, 95f, 82f, c);                  // head on the arms
            p.Capsule(new Vector2(bx - 320f, 1060f), new Vector2(bx - 300f, 1188f), 60f, C(0.05f, 0.06f, 0.08f)); // chair back
            // a cold mug and a stack of papers
            p.Rect(1700f, 950f, 70f, 62f, c, 8f);
            p.Fill(v => Mathf.Abs((v - new Vector2(1782f, 980f)).magnitude - 18f) - 6f, new Rect(1760f, 958f, 44f, 44f), c);
            for (int i = 0; i < 4; i++) p.Rect(1850f + i * 3f, 990f - i * 9f, 200f, 8f, C(0.10f + i * 0.01f, 0.11f, 0.13f));
            p.SavePng(P("p4_front"));
        }

        // ------------------------------------------------------------------ shared

        static void SoftDot()
        {
            var p = new SilhouettePainter(64, 64, Clear);
            p.Circle(32f, 32f, 16f, Color.white, 32f); // full at the centre, zero at the edge
            p.SavePng(P("soft_dot"));
        }

        static void Rounded(string name)
        {
            var p = new SilhouettePainter(64, 64, Clear);
            p.Rect(0f, 0f, 64f, 64f, Color.white, 22f);
            p.SavePng(P(name));
        }
    }
}
