using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace CampusRx.Editor.Campus
{
    /// <summary>
    /// 田径场 after Reference/images (1).jpeg and 下载 (2).jpeg: around the main football pitch of the OSM stadium
    /// area, a blue running track (white lane lines) with an artificial-turf infield (mowing stripes, pitch markings,
    /// goals), and on the long side facing the gym a grandstand: stepped seats in red / white / blue under a white
    /// scalloped membrane roof on columns, with a red name banner. Outdoor basketball courts (the OSM pitches of
    /// court size) get a hard-court surface, lines and hoops. Everything is in world space under "SportsGround".
    /// Returns footprints (track, stand, courts) so trees and props keep clear.
    /// </summary>
    internal static partial class SportsGroundBuilder
    {
        const float TurfY = 0.030f, StripeY = 0.033f, LineY = 0.037f, TrackY = 0.031f, TrackLineY = 0.035f;
        const float LineWidth = 0.1f;
        const string StandSignKey = "sports.stand.sign";

        sealed class Frame
        {
            public Vector2 c, a, r; // centre, long axis, right (= a rotated -90°)
            public Vector3 W(float u, float v, float y) => new Vector3(c.x + a.x * u + r.x * v, y, c.y + a.y * u + r.y * v);
            public Vector2 P(float u, float v) => c + a * u + r * v;
            public Quaternion Rot => Quaternion.LookRotation(new Vector3(a.x, 0f, a.y));
        }

        public static List<List<Vector2>> Build(Transform env, OsmCampusData data, OsmCampusConfig config, List<Mesh> meshes)
        {
            var footprints = new List<List<Vector2>>();
            float ps = config.positionScale;
            var stadiums = data.areas.Where(x => x.kind == "stadium").Select(x => Scaled(x.pts, ps)).ToList();
            var pitches = data.areas.Where(x => x.kind == "pitch").Select(x => Scaled(x.pts, ps)).ToList();
            if (stadiums.Count == 0 || pitches.Count == 0)
                return footprints;

            var root = new GameObject("SportsGround").transform;
            root.SetParent(env);
            var mats = Materials();

            // Main football pitch: the biggest pitch inside a stadium area.
            List<Vector2> main = null;
            float bestArea = 0f;
            foreach (var p in pitches)
            {
                var cen = PolygonUtil.Centroid(p);
                if (!stadiums.Any(s => PolygonUtil.Contains(s, cen))) continue;
                float area = Mathf.Abs(PolygonUtil.SignedArea(p));
                if (area > bestArea) { bestArea = area; main = p; }
            }
            if (main != null && bestArea > 600f)
                footprints.AddRange(BuildTrackAndPitch(root, main, data, ps, mats, meshes));

            // Basketball courts: pitches of court size anywhere on campus.
            int courts = 0;
            var courtTop = new MeshBuilder();
            var courtLines = new MeshBuilder();
            var hoops = new MeshBuilder();
            var rims = new MeshBuilder();
            foreach (var p in pitches)
            {
                PolygonUtil.OrientedBox(p, out var cen, out var axis, out var size);
                if (size.y > size.x) { axis = new Vector2(-axis.y, axis.x); size = new Vector2(size.y, size.x); }
                if (size.x < 10f || size.x > 16f || size.y < 5f || size.y > 9.5f) continue;
                var f = new Frame { c = cen, a = axis, r = new Vector2(axis.y, -axis.x) };
                Court(f, size.x, size.y, courtTop, courtLines, hoops, rims);
                footprints.Add(Rect(f, size.x * 0.5f + 1.2f, size.y * 0.5f + 1f));
                courts++;
            }
            if (courts > 0)
            {
                OsmCampusBuilder.AddMeshObject(root, "Courts", courtTop.ToMesh("SportsCourts"), mats.court, meshes, collider: false);
                OsmCampusBuilder.AddMeshObject(root, "Courts_Lines", courtLines.ToMesh("SportsCourtLines"), mats.line, meshes, collider: false);
                OsmCampusBuilder.AddMeshObject(root, "Courts_Hoops", hoops.ToMesh("SportsHoops"), mats.metal, meshes, collider: true);
                OsmCampusBuilder.AddMeshObject(root, "Courts_Rims", rims.ToMesh("SportsRims"), mats.rim, meshes, collider: false);
            }
            BuildOtherPitches(root, pitches, main, mats, meshes, footprints); // tennis row, 5-a-side pitch
            Natatorium(root, data, ps, mats, footprints);                    // 游泳馆 over the OSM pool
            Debug.Log($"[Campus Rx] Sports ground: {(main != null ? "track + pitch + stand" : "no main pitch")}, {courts} basketball courts.");
            return footprints;
        }

        static List<Vector2> Scaled(float[] pts, float ps) =>
            PolygonUtil.Clean(OsmCampusData.Points(pts).Select(p => p * ps).ToList());

        // ------------------------------------------------------------------ track, pitch, stand

        static List<List<Vector2>> BuildTrackAndPitch(Transform root, List<Vector2> pitch, OsmCampusData data, float ps, Mats mats, List<Mesh> meshes)
        {
            PolygonUtil.OrientedBox(pitch, out var cen, out var axis, out var size);
            if (size.y > size.x) { axis = new Vector2(-axis.y, axis.x); size = new Vector2(size.y, size.x); }
            var f = new Frame { c = cen, a = axis, r = new Vector2(axis.y, -axis.x) };
            float len = size.x, wid = size.y;

            // Track proportions as a real 400 m track around a 105 x 68 pitch, scaled with the pitch.
            float L = len * 0.40f;           // half of the straight
            float rIn = wid * 0.5f + 1.2f;   // inner kerb radius
            const int Lanes = 8;
            float lane = 0.62f;
            float rOut = rIn + Lanes * lane;

            // Infield turf and stripes.
            var turf = new MeshBuilder();
            turf.AddFlatPolygon(Outline(f, L, rIn), TurfY);
            OsmCampusBuilder.AddMeshObject(root, "Infield", turf.ToMesh("SportsInfield"), mats.turf, meshes, collider: false);
            var stripes = new MeshBuilder();
            int n = 12;
            for (int i = 0; i < n; i += 2)
            {
                float u0 = -len * 0.5f + len * i / n, u1 = u0 + len / n;
                stripes.AddFlatPolygon(new List<Vector2> { f.P(u0, -wid * 0.5f), f.P(u1, -wid * 0.5f), f.P(u1, wid * 0.5f), f.P(u0, wid * 0.5f) }, StripeY);
            }
            OsmCampusBuilder.AddMeshObject(root, "Infield_Stripes", stripes.ToMesh("SportsStripes"), mats.turfStripe, meshes, collider: false);

            // Track ring and lane lines.
            var track = new MeshBuilder();
            Ring(track, f, L, rIn, rOut, TrackY);
            OsmCampusBuilder.AddMeshObject(root, "Track", track.ToMesh("SportsTrack"), mats.track, meshes, collider: false);
            var lines = new MeshBuilder();
            for (int k = 0; k <= Lanes; k++)
            {
                float rr = rIn + k * lane;
                Ring(lines, f, L, rr - 0.03f, rr + 0.03f, TrackLineY);
            }
            // Finish line across the home straight (stand side) and a start line on the back straight.
            foreach (float sv in new[] { -1f, 1f })
            {
                float u = sv < 0 ? L * 0.7f : -L * 0.3f;
                lines.AddSegment(f.P(u, sv * rIn), f.P(u, sv * rOut), 0.12f, TrackLineY);
            }
            // Pitch markings.
            float hl = len * 0.5f, hw = wid * 0.5f;
            Rect(lines, f, 0f, 0f, hl, hw, LineY);
            lines.AddSegment(f.P(0f, -hw), f.P(0f, hw), LineWidth, LineY);
            Ring(lines, f, 0f, wid * 0.135f - LineWidth * 0.5f, wid * 0.135f + LineWidth * 0.5f, LineY);
            foreach (float su in new[] { -1f, 1f })
            {
                float boxD = len * 0.157f, boxW = wid * 0.593f * 0.5f;
                Rect(lines, f, su * (hl - boxD * 0.5f), 0f, boxD * 0.5f, boxW, LineY);
                float gD = len * 0.052f, gW = wid * 0.269f * 0.5f;
                Rect(lines, f, su * (hl - gD * 0.5f), 0f, gD * 0.5f, gW, LineY);
            }
            OsmCampusBuilder.AddMeshObject(root, "Lines", lines.ToMesh("SportsLines"), mats.line, meshes, collider: false);

            // Goals.
            var goals = new MeshBuilder();
            var q = f.Rot;
            float goalW = Mathf.Max(3.2f, wid * 0.108f), goalH = 2.0f, goalD = 1.2f;
            foreach (float su in new[] { -1f, 1f })
            {
                float u = su * hl;
                foreach (float sv in new[] { -1f, 1f })
                {
                    goals.AddOrientedBox(f.W(u, sv * goalW * 0.5f, goalH * 0.5f), new Vector3(0.1f, goalH, 0.1f), q);
                    goals.AddOrientedBox(f.W(u + su * goalD, sv * goalW * 0.5f, goalH * 0.35f), new Vector3(0.06f, goalH * 0.7f, 0.06f), q);
                    goals.AddOrientedBox(f.W(u + su * goalD * 0.5f, sv * goalW * 0.5f, 0.03f), new Vector3(0.05f, 0.05f, goalD), q);
                }
                goals.AddOrientedBox(f.W(u, 0f, goalH), new Vector3(goalW + 0.1f, 0.1f, 0.1f), q);
            }
            OsmCampusBuilder.AddMeshObject(root, "Goals", goals.ToMesh("SportsGoals"), mats.line, meshes, collider: true);

            var footprints = new List<List<Vector2>> { Outline(f, L, rOut + 2f) };

            // Grandstand on the long side facing the gym (or the -r side when there is none).
            var gym = data.buildings.FirstOrDefault(b => b.name != null && b.name.Contains("体育馆"));
            float side = -1f;
            if (gym != null)
            {
                var gc = PolygonUtil.Centroid(OsmCampusData.Points(gym.pts).Select(p => p * ps).ToList());
                side = Vector2.Dot(gc - f.c, f.r) >= 0f ? 1f : -1f;
            }
            footprints.Add(BuildStand(root, f, L * 2f, rOut + 1.5f, side, mats, meshes));
            TrackFence(root, f, L, rOut + 3f, side, meshes);
            footprints[0] = Outline(f, L, rOut + 3.5f);
            return footprints;
        }

        /// <summary>Stadium outline (two straights of half-length L and semicircles of radius R) as a polygon.</summary>
        static List<Vector2> Outline(Frame f, float L, float R)
        {
            var pts = new List<Vector2>();
            const int Arc = 24;
            for (int i = 0; i <= Arc; i++)
            {
                float t = -90f + 180f * i / Arc;
                float rad = t * Mathf.Deg2Rad;
                pts.Add(f.P(L + R * Mathf.Cos(rad), R * Mathf.Sin(rad)));
            }
            for (int i = 0; i <= Arc; i++)
            {
                float t = 90f + 180f * i / Arc;
                float rad = t * Mathf.Deg2Rad;
                pts.Add(f.P(-L + R * Mathf.Cos(rad), R * Mathf.Sin(rad)));
            }
            return pts;
        }

        /// <summary>Flat ring between two stadium outlines (L = 0 gives a circle).</summary>
        static void Ring(MeshBuilder mb, Frame f, float L, float r0, float r1, float y)
        {
            var a = Outline(f, L, r0);
            var b = Outline(f, L, r1);
            for (int i = 0; i < a.Count; i++)
            {
                int j = (i + 1) % a.Count;
                mb.AddQuad(V(a[i], y), V(a[j], y), V(b[j], y), V(b[i], y), Vector3.up);
            }
        }

        static void Rect(MeshBuilder mb, Frame f, float cu, float cv, float hu, float hv, float y)
        {
            Vector2 p0 = f.P(cu - hu, cv - hv), p1 = f.P(cu + hu, cv - hv), p2 = f.P(cu + hu, cv + hv), p3 = f.P(cu - hu, cv + hv);
            mb.AddSegment(p0, p1, LineWidth, y);
            mb.AddSegment(p1, p2, LineWidth, y);
            mb.AddSegment(p2, p3, LineWidth, y);
            mb.AddSegment(p3, p0, LineWidth, y);
        }

        static List<Vector2> Rect(Frame f, float hu, float hv) => new List<Vector2>
        {
            f.P(-hu, -hv), f.P(hu, -hv), f.P(hu, hv), f.P(-hu, hv),
        };

        static Vector3 V(Vector2 p, float y) => new Vector3(p.x, y, p.y);

        /// <summary>Stepped stand along u (length), front edge at v = side * front, rising away from the track.</summary>
        static List<Vector2> BuildStand(Transform root, Frame f, float length, float front, float side, Mats mats, List<Mesh> meshes)
        {
            const int Rows = 9;
            const float RowDepth = 0.85f, RowRise = 0.42f, FrontWall = 1.2f;
            var q = f.Rot;
            var steps = new MeshBuilder();
            var red = new MeshBuilder();
            var white = new MeshBuilder();
            var blue = new MeshBuilder();
            float hl = length * 0.5f;

            // Front wall (red banner face) and the stepped rows.
            steps.AddOrientedBox(f.W(0f, side * (front + 0.15f), FrontWall * 0.5f), new Vector3(0.3f, FrontWall, length), q);
            for (int k = 0; k < Rows; k++)
            {
                float top = FrontWall + k * RowRise;
                float v = front + 0.3f + (k + 0.5f) * RowDepth;
                steps.AddOrientedBox(f.W(0f, side * v, top * 0.5f), new Vector3(RowDepth, top, length), q);
                // Seats: blocks of colour along the row (big red blocks with white and blue bands, as in the photo).
                const float Block = 1.6f;
                int blocks = Mathf.FloorToInt(length / Block);
                for (int b = 0; b < blocks; b++)
                {
                    float u = -hl + (b + 0.5f) * Block;
                    int pattern = (b / 3 + (k >= 6 ? 1 : 0)) % 4;
                    var mb = pattern == 3 ? blue : (k % 4 == 3 || pattern == 2) ? white : red;
                    mb.AddOrientedBox(f.W(u, side * (v + RowDepth * 0.15f), top + 0.16f), new Vector3(0.38f, 0.32f, Block - 0.1f), q);
                }
            }
            float back = front + 0.3f + Rows * RowDepth;
            float backTop = FrontWall + (Rows - 1) * RowRise;
            steps.AddOrientedBox(f.W(0f, side * (back + 0.15f), (backTop + 1.2f) * 0.5f), new Vector3(0.3f, backTop + 1.2f, length), q);
            // End walls.
            foreach (float su in new[] { -1f, 1f })
                steps.AddOrientedBox(f.W(su * (hl + 0.15f), side * (front + back) * 0.5f, (backTop + 1f) * 0.5f), new Vector3(back - front + 0.3f, backTop + 1f, 0.3f), q);
            OsmCampusBuilder.AddMeshObject(root, "Stand", steps.ToMesh("SportsStand"), mats.concrete, meshes, collider: true);
            OsmCampusBuilder.AddMeshObject(root, "Stand_SeatsRed", red.ToMesh("SportsSeatsRed"), mats.seatRed, meshes, collider: false);
            OsmCampusBuilder.AddMeshObject(root, "Stand_SeatsWhite", white.ToMesh("SportsSeatsWhite"), mats.seatWhite, meshes, collider: false);
            OsmCampusBuilder.AddMeshObject(root, "Stand_SeatsBlue", blue.ToMesh("SportsSeatsBlue"), mats.seatBlue, meshes, collider: false);

            // Red banner on the front wall + the ground's name.
            var banner = new MeshBuilder();
            banner.AddOrientedBox(f.W(0f, side * front, FrontWall * 0.55f), new Vector3(0.04f, FrontWall * 0.7f, length * 0.5f), q);
            OsmCampusBuilder.AddMeshObject(root, "Stand_Banner", banner.ToMesh("SportsBanner"), mats.banner, meshes, collider: false);
            var sign = new GameObject("Stand_Sign");
            sign.transform.SetParent(root, false);
            sign.transform.position = f.W(0f, side * (front - 0.03f), FrontWall * 0.55f);
            // Text faces the track: its back (+Z) must point away from the track, along +side*r.
            sign.transform.rotation = Quaternion.LookRotation(new Vector3(f.r.x, 0f, f.r.y) * side);
            sign.AddComponent<TextMesh>();
            var ws = sign.AddComponent<CampusRx.UI.WorldSign>();
            var so = new SerializedObject(ws);
            so.FindProperty("textKey").stringValue = StandSignKey;
            so.FindProperty("shader").objectReferenceValue = Shader.Find("CampusRx/WorldText");
            so.FindProperty("letterHeight").floatValue = 0.55f;
            so.FindProperty("color").colorValue = new Color(1f, 0.95f, 0.85f);
            so.ApplyModifiedPropertiesWithoutUndo();

            // Roof: columns at the back, beams forward, white scalloped membrane bays.
            var frame = new MeshBuilder();
            var membrane = new MeshBuilder();
            float roofBack = backTop + 4.2f, roofFront = roofBack - 1.2f;
            float over = front - 0.6f; // the roof reaches just past the front wall
            const float Bay = 6f;
            int bays = Mathf.Max(1, Mathf.RoundToInt(length / Bay));
            float bay = length / bays;
            for (int b = 0; b <= bays; b++)
            {
                float u = -hl + b * bay;
                frame.AddOrientedBox(f.W(u, side * (back + 0.5f), roofBack * 0.5f), new Vector3(0.35f, roofBack, 0.35f), q);
                // Sloping beam from the column top to the front edge.
                Vector3 p0 = f.W(u, side * (back + 0.5f), roofBack), p1 = f.W(u, side * over, roofFront);
                var mid = (p0 + p1) * 0.5f;
                var dir = p1 - p0;
                frame.AddOrientedBox(mid, new Vector3(0.22f, 0.3f, dir.magnitude), Quaternion.LookRotation(dir));
            }
            const int SU = 8, SV = 6;
            for (int b = 0; b < bays; b++)
            {
                float u0 = -hl + b * bay;
                for (int i = 0; i < SU; i++)
                    for (int j = 0; j < SV; j++)
                    {
                        Vector3 M(int ii, int jj)
                        {
                            float tu = ii / (float)SU, tv = jj / (float)SV;
                            float v = Mathf.Lerp(back + 0.5f, over, tv);
                            float y = Mathf.Lerp(roofBack, roofFront, tv) + 0.9f * Mathf.Sin(tu * Mathf.PI) * (0.4f + 0.6f * tv);
                            return f.W(u0 + tu * bay, side * v, y);
                        }
                        Vector3 a = M(i, j), bb = M(i + 1, j), c = M(i + 1, j + 1), d = M(i, j + 1);
                        Vector3 nrm = Vector3.Cross(bb - a, d - a);
                        if (nrm.y < 0f) nrm = -nrm;
                        membrane.AddQuad(a, bb, c, d, nrm);   // top
                        membrane.AddQuad(a, bb, c, d, -nrm);  // underside
                    }
            }
            OsmCampusBuilder.AddMeshObject(root, "Stand_RoofFrame", frame.ToMesh("SportsRoofFrame"), mats.metal, meshes, collider: true);
            OsmCampusBuilder.AddMeshObject(root, "Stand_Roof", membrane.ToMesh("SportsRoof"), mats.membrane, meshes, collider: false);

            return new List<Vector2>
            {
                f.P(-hl - 1f, side * (front - 0.5f)), f.P(hl + 1f, side * (front - 0.5f)),
                f.P(hl + 1f, side * (back + 2f)), f.P(-hl - 1f, side * (back + 2f)),
            };
        }

        // ------------------------------------------------------------------ basketball

        static void Court(Frame f, float len, float wid, MeshBuilder top, MeshBuilder lines, MeshBuilder hoops, MeshBuilder rims)
        {
            float hl = len * 0.5f, hw = wid * 0.5f;
            top.AddFlatPolygon(new List<Vector2> { f.P(-hl - 0.6f, -hw - 0.6f), f.P(hl + 0.6f, -hw - 0.6f), f.P(hl + 0.6f, hw + 0.6f), f.P(-hl - 0.6f, hw + 0.6f) }, TurfY);
            Rect(lines, f, 0f, 0f, hl, hw, LineY);
            lines.AddSegment(f.P(0f, -hw), f.P(0f, hw), LineWidth * 0.8f, LineY);
            Ring(lines, f, 0f, wid * 0.12f - 0.04f, wid * 0.12f + 0.04f, LineY);
            var q = f.Rot;
            foreach (float su in new[] { -1f, 1f })
            {
                float keyD = len * 0.207f, keyW = wid * 0.327f * 0.5f;
                Rect(lines, f, su * (hl - keyD * 0.5f), 0f, keyD * 0.5f, keyW, LineY);
                // Three-point arc around the basket (semicircle facing the centre line).
                float bu = su * (hl - len * 0.056f), r3 = wid * 0.45f;
                const int Seg = 16;
                for (int i = 0; i < Seg; i++)
                {
                    float t0 = Mathf.Lerp(-90f, 90f, i / (float)Seg) * Mathf.Deg2Rad, t1 = Mathf.Lerp(-90f, 90f, (i + 1) / (float)Seg) * Mathf.Deg2Rad;
                    lines.AddSegment(f.P(bu - su * r3 * Mathf.Cos(t0), r3 * Mathf.Sin(t0)), f.P(bu - su * r3 * Mathf.Cos(t1), r3 * Mathf.Sin(t1)), LineWidth * 0.8f, LineY);
                }
                // Hoop: post behind the baseline, arm, backboard, rim.
                float postU = su * (hl + 0.9f);
                hoops.AddOrientedBox(f.W(postU, 0f, 1.45f), new Vector3(0.14f, 2.9f, 0.14f), q);
                hoops.AddOrientedBox(f.W(su * (hl + 0.45f), 0f, 2.8f), new Vector3(0.1f, 0.1f, 0.9f), q);
                hoops.AddOrientedBox(f.W(bu + su * 0.35f, 0f, 2.75f), new Vector3(1.5f, 0.9f, 0.05f), q);
                float rimU = bu;
                for (int i = 0; i < 8; i++)
                {
                    float t = i * Mathf.PI * 2f / 8f;
                    rims.AddOrientedBox(f.W(rimU + 0.22f * Mathf.Cos(t), 0.22f * Mathf.Sin(t), 2.5f), new Vector3(0.05f, 0.04f, 0.05f), q);
                }
            }
        }

        // ------------------------------------------------------------------ materials

        sealed class Mats
        {
            public Material turf, turfStripe, track, line, court, metal, rim, concrete, seatRed, seatWhite, seatBlue, banner, membrane;
        }

        static Mats Materials() => new Mats
        {
            turf = GreyboxKit.LoadOrCreateMaterial("M_Sports_Turf", new Color(0.30f, 0.56f, 0.28f)),
            turfStripe = GreyboxKit.LoadOrCreateMaterial("M_Sports_TurfStripe", new Color(0.36f, 0.62f, 0.32f)),
            track = GreyboxKit.LoadOrCreateMaterial("M_Sports_Track", new Color(0.20f, 0.42f, 0.78f)),
            line = GreyboxKit.LoadOrCreateMaterial("M_Sports_Line", new Color(0.95f, 0.95f, 0.93f)),
            court = GreyboxKit.LoadOrCreateMaterial("M_Sports_Court", new Color(0.24f, 0.46f, 0.42f)),
            metal = GreyboxKit.LoadOrCreateMaterial("M_Sports_Metal", new Color(0.82f, 0.83f, 0.85f)),
            rim = GreyboxKit.LoadOrCreateMaterial("M_Sports_Rim", new Color(0.90f, 0.40f, 0.12f)),
            concrete = GreyboxKit.LoadOrCreateMaterial("M_Sports_Concrete", new Color(0.72f, 0.72f, 0.70f)),
            seatRed = GreyboxKit.LoadOrCreateMaterial("M_Sports_SeatRed", new Color(0.78f, 0.16f, 0.16f)),
            seatWhite = GreyboxKit.LoadOrCreateMaterial("M_Sports_SeatWhite", new Color(0.93f, 0.93f, 0.92f)),
            seatBlue = GreyboxKit.LoadOrCreateMaterial("M_Sports_SeatBlue", new Color(0.16f, 0.32f, 0.70f)),
            banner = GreyboxKit.LoadOrCreateMaterial("M_Sports_Banner", new Color(0.70f, 0.10f, 0.12f)),
            membrane = GreyboxKit.LoadOrCreateMaterial("M_Sports_Membrane", new Color(0.96f, 0.96f, 0.95f)),
        };
    }
}
