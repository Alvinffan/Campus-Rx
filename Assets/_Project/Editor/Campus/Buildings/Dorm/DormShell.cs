using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace CampusRx.Editor.Campus
{
    /// <summary>
    /// The dorm building's architecture (Reference/宿舍1-3): windowed facade on every floor, balconies with
    /// bathrooms and laundry at the back, entrance canopy and roof; inside floors 1-3: lobby, corridor
    /// (beige tile wainscot, white walls, slate pillars and door frames, grid ceiling with light panels),
    /// room shells with doors and number plates, bathrooms, and the staircase (visual steps + invisible ramps).
    /// Furniture of the enterable rooms comes from <see cref="DormRoomBuilder"/> in the interior pass.
    /// </summary>
    internal static class DormShell
    {
        const string DoorPlateKey = "dorm.door_plate";
        const string BuildingNameKey = "dorm.building_name";

        sealed class M
        {
            public Material ext, trim, slate, winGlass, wall, ceiling, grid, lightPanel, corrFloor, roomFloor, wainscot, seam,
                door, glass, curtain, railing, bathTile, porcelain, roof, riser;
            public Material[] cloth;
        }

        static M Load(ExteriorContext ctx)
        {
            var m = new M
            {
                ext = GreyboxKit.LoadOrCreateMaterial("M_Dorm_ExtWall", new Color(0.93f, 0.88f, 0.80f)),
                trim = GreyboxKit.LoadOrCreateMaterial("M_Dorm_ExtTrim", new Color(0.97f, 0.96f, 0.93f)),
                slate = GreyboxKit.LoadOrCreateMaterial("M_Dorm_Slate", new Color(0.27f, 0.35f, 0.42f)),
                winGlass = GreyboxKit.LoadOrCreateMaterial("M_Dorm_WindowGlass", new Color(0.47f, 0.60f, 0.68f)),
                wall = GreyboxKit.LoadOrCreateMaterial("M_Dorm_Wall", new Color(0.95f, 0.95f, 0.93f)),
                ceiling = GreyboxKit.LoadOrCreateMaterial("M_Dorm_Ceiling", new Color(0.96f, 0.96f, 0.95f)),
                grid = GreyboxKit.LoadOrCreateMaterial("M_Dorm_CeilingGrid", new Color(0.80f, 0.80f, 0.79f)),
                lightPanel = GreyboxKit.LoadOrCreateMaterial("M_Dorm_LightPanel", new Color(1f, 1f, 0.98f)),
                corrFloor = GreyboxKit.LoadOrCreateMaterial("M_Dorm_CorridorFloor", new Color(0.89f, 0.87f, 0.83f)),
                roomFloor = GreyboxKit.LoadOrCreateMaterial("M_Dorm_Floor", new Color(0.84f, 0.80f, 0.74f)),
                wainscot = GreyboxKit.LoadOrCreateMaterial("M_Dorm_Wainscot", new Color(0.80f, 0.74f, 0.64f)),
                seam = GreyboxKit.LoadOrCreateMaterial("M_Dorm_TileSeam", new Color(0.68f, 0.62f, 0.53f)),
                door = GreyboxKit.LoadOrCreateMaterial("M_Dorm_DoorWood", new Color(0.86f, 0.74f, 0.57f)),
                glass = GreyboxKit.LoadOrCreateMaterial("M_Dorm_Glass", new Color(0.62f, 0.78f, 0.86f)),
                curtain = GreyboxKit.LoadOrCreateMaterial("M_Dorm_Curtain", new Color(0.55f, 0.72f, 0.62f)),
                railing = GreyboxKit.LoadOrCreateMaterial("M_Dorm_BedWhite", new Color(0.95f, 0.95f, 0.94f)),
                bathTile = GreyboxKit.LoadOrCreateMaterial("M_Dorm_BathTile", new Color(0.90f, 0.93f, 0.95f)),
                riser = GreyboxKit.LoadOrCreateMaterial("M_Dorm_StairRiser", new Color(0.58f, 0.58f, 0.56f)),
                porcelain = GreyboxKit.LoadOrCreateMaterial("M_Dorm_Porcelain", new Color(0.98f, 0.98f, 0.98f)),
                roof = ctx.roof,
                cloth = new Material[6],
            };
            for (int i = 0; i < 4; i++) m.cloth[i] = GreyboxKit.LoadOrCreateMaterial($"M_Dorm_Bedding_{i}", Color.gray);
            m.cloth[4] = GreyboxKit.LoadOrCreateMaterial("M_Dorm_Book_2", Color.yellow);
            m.cloth[5] = GreyboxKit.LoadOrCreateMaterial("M_Dorm_Linen", Color.white);
            if (!m.lightPanel.IsKeywordEnabled("_EMISSION"))
            {
                m.lightPanel.EnableKeyword("_EMISSION");
                m.lightPanel.SetColor("_EmissionColor", new Color(1f, 1f, 0.96f) * 1.5f);
                m.lightPanel.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                EditorUtility.SetDirty(m.lightPanel);
            }
            return m;
        }

        public static void Build(ExteriorContext ctx)
        {
            var root = ctx.root;
            for (int i = root.childCount - 1; i >= 0; i--)
                Object.DestroyImmediate(root.GetChild(i).gameObject);
            var L = new DormLayout(ctx.spec.size.x, ctx.spec.size.y, ctx.storeyHeight, ctx.spec.floors);
            var m = Load(ctx);
            var b = new DormMeshBatch();
            glowVerts.Clear();
            var shell = new GameObject("Dorm_Shell").transform;
            shell.SetParent(root, false);
            var rng = new System.Random(7);

            for (int lv = 0; lv < L.floors; lv++)
            {
                Slab(b, L, m, lv);
                FrontWall(b, L, m, lv);
                SideWalls(b, L, m, lv);
                if (lv == 0) GroundFloor(b, L, m, shell);
                else
                {
                    for (int i = 0; i < DormLayout.RoomsPerFloor; i++) RoomBay(b, L, m, lv, i, shell, rng);
                    StairBayBack(b, L, m, lv);
                }
                if (lv < DormLayout.HollowLevels) Corridor(b, L, m, lv, shell);
            }
            Stairs(b, L, m, shell);
            // Closed upper floors: one solid mass behind the facade.
            float top = L.floors * L.h;
            b.Solid(L.x0, L.x1, DormLayout.HollowLevels * L.h, top, L.zRoomBack, L.zFront);
            Roof(b, L, m, top);
            Entrance(b, L, m, shell);
            b.Build(shell, $"Dorm_{ctx.spec.id}", ctx.meshes);
            BuildNightGlow(shell, $"Dorm_{ctx.spec.id}_NightWindows", ctx.meshes);
        }

        // ------------------------------------------------------------------ night window glow

        const float GlowChance = 0.5f;
        static readonly List<Vector3> glowVerts = new List<Vector3>();

        /// <summary>A lit-window quad just outside the glass (facing out, so invisible from inside), for about half the windows.</summary>
        static void Glow(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward)
        {
            var centre = (a + c) * 0.5f;
            unchecked
            {
                int h = Mathf.RoundToInt(centre.x * 3f) * 73856093 ^ Mathf.RoundToInt(centre.y * 3f) * 19349663 ^ Mathf.RoundToInt(centre.z * 3f) * 83492791;
                h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15;
                if ((h & 0xffff) / 65536f >= GlowChance) return;
            }
            bool flip = Vector3.Dot(Vector3.Cross(b - a, c - a), outward) < 0f;
            if (flip) { glowVerts.Add(a); glowVerts.Add(d); glowVerts.Add(c); glowVerts.Add(b); }
            else { glowVerts.Add(a); glowVerts.Add(b); glowVerts.Add(c); glowVerts.Add(d); }
        }

        static void BuildNightGlow(Transform shell, string name, List<Mesh> meshes)
        {
            if (glowVerts.Count == 0) return;
            var tris = new List<int>();
            for (int i = 0; i < glowVerts.Count; i += 4) { tris.Add(i); tris.Add(i + 1); tris.Add(i + 2); tris.Add(i); tris.Add(i + 2); tris.Add(i + 3); }
            var mesh = new Mesh { name = name };
            mesh.SetVertices(glowVerts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            meshes.Add(mesh);
            var go = new GameObject("NightWindows");
            go.transform.SetParent(shell, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = GreyboxKit.LoadOrCreateMaterial("M_NightWindow", new Color(1f, 0.7f, 0.4f));
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.enabled = false; // NightWindows turns them on at night
            glowVerts.Clear();
        }

        // ------------------------------------------------------------------ slabs and walls

        /// <summary>Half width of the ground-floor entrance opening in the front wall.</summary>
        const float EntranceHalf = 1.5f;
        /// <summary>Top of the ground-floor slab (m).</summary>
        const float GroundFloorTop = 0.075f;

        static void Slab(DormMeshBatch b, DormLayout L, M m, int lv)
        {
            float y = L.Y(lv), hw = L.w * 0.5f, hd = L.d * 0.5f;
            if (lv == 0)
            {
                // Top above the campus ground overlays (grass areas up to 0.03 m, roads up to 0.06 m) so they never show through.
                b.Range(m.corrFloor, L.x0, L.x1, -0.1f, GroundFloorTop, L.zBack + DormLayout.OuterWall, L.zFront + DormLayout.OuterWall, true);
                return;
            }
            float ya = y - DormLayout.Slab;
            bool hole = lv < DormLayout.HollowLevels;
            b.Range(m.ceiling, -hw, L.stairX0, ya, y, L.zBack, hd, true);
            if (hole)
            {
                b.Range(m.ceiling, L.stairX0, hw, ya, y, L.zStair, hd, true);
                b.Range(m.ceiling, L.stairX0, hw, ya, y, L.zBack, L.zLandingBack, true);
            }
            else b.Range(m.ceiling, L.stairX0, hw, ya, y, L.zBack, hd, true);
            // Floor band on the facade.
            b.Range(m.trim, -hw - 0.04f, hw + 0.04f, ya - 0.05f, y + 0.1f, hd - 0.02f, hd + 0.04f);
            b.Range(m.trim, -hw - 0.04f, -hw + 0.02f, ya - 0.05f, y + 0.1f, L.zBack, hd + 0.04f);
            b.Range(m.trim, hw - 0.02f, hw + 0.04f, ya - 0.05f, y + 0.1f, L.zBack, hd + 0.04f);
            b.Range(m.trim, -hw - 0.04f, hw + 0.04f, ya - 0.05f, y, L.zBack - 0.04f, L.zBack + 0.02f);
            if (lv < DormLayout.HollowLevels)
            {
                b.Range(m.corrFloor, L.x0, L.x1, y, y + 0.012f, L.zCorr, L.zFront);
                for (int i = 0; i < DormLayout.RoomsPerFloor; i++)
                    b.Range(m.roomFloor, L.RoomX0(i), L.RoomX1(i), y, y + 0.012f, L.zBack + 0.1f, L.zRoomFront);
            }
        }

        /// <summary>A wall across X (z range za..zb) from xa to xb with rectangular openings (x0, x1, y0, y1 relative to the floor).</summary>
        static void WallX(DormMeshBatch b, Material mat, float xa, float xb, float y, float hgt, float za, float zb, List<Vector4> holes, bool collider = true)
        {
            holes.Sort((p, q) => p.x.CompareTo(q.x));
            float cur = xa;
            foreach (var o in holes)
            {
                b.Range(mat, cur, o.x, y, y + hgt, za, zb, collider);
                b.Range(mat, o.x, o.y, y, y + o.z, za, zb, collider);
                b.Range(mat, o.x, o.y, y + o.w, y + hgt, za, zb, collider);
                cur = o.y;
            }
            b.Range(mat, cur, xb, y, y + hgt, za, zb, collider);
        }

        static void WallZ(DormMeshBatch b, Material mat, float x0, float x1, float y, float hgt, float za, float zb, List<Vector4> holes, bool collider = true)
        {
            holes.Sort((p, q) => p.x.CompareTo(q.x));
            float cur = za;
            foreach (var o in holes)
            {
                b.Range(mat, x0, x1, y, y + hgt, cur, o.x, collider);
                b.Range(mat, x0, x1, y, y + o.z, o.x, o.y, collider);
                b.Range(mat, x0, x1, y + o.w, y + hgt, o.x, o.y, collider);
                cur = o.y;
            }
            b.Range(mat, x0, x1, y, y + hgt, cur, zb, collider);
        }

        /// <summary>Window across X: glass, slate frame and sill, outer face at z = face (normal +/-Z).</summary>
        static void WindowX(DormMeshBatch b, M m, float xa, float xb, float ya, float yb, float face, float outward)
        {
            float zg = face - outward * 0.12f;
            b.Range(m.winGlass, xa, xb, ya, yb, zg - 0.02f, zg + 0.02f, true);
            float zl = zg + outward * 0.05f;
            Glow(new Vector3(xa + 0.06f, ya + 0.06f, zl), new Vector3(xb - 0.06f, ya + 0.06f, zl), new Vector3(xb - 0.06f, yb - 0.06f, zl), new Vector3(xa + 0.06f, yb - 0.06f, zl), new Vector3(0f, 0f, outward));
            float zf = face - outward * 0.06f;
            b.Range(m.slate, xa, xb, yb - 0.06f, yb, zf - 0.06f, zf + 0.06f);
            b.Range(m.slate, xa, xb, ya, ya + 0.06f, zf - 0.06f, zf + 0.06f);
            b.Range(m.slate, xa, xa + 0.06f, ya, yb, zf - 0.06f, zf + 0.06f);
            b.Range(m.slate, xb - 0.06f, xb, ya, yb, zf - 0.06f, zf + 0.06f);
            b.Range(m.slate, (xa + xb) * 0.5f - 0.03f, (xa + xb) * 0.5f + 0.03f, ya, yb, zf - 0.05f, zf + 0.05f);
            b.Range(m.trim, xa - 0.08f, xb + 0.08f, ya - 0.08f, ya, face - 0.05f, face + 0.1f * outward + 0.05f * outward);
        }

        static void WindowZ(DormMeshBatch b, M m, float za, float zb, float ya, float yb, float face, float outward)
        {
            float xg = face - outward * 0.12f;
            b.Range(m.winGlass, xg - 0.02f, xg + 0.02f, ya, yb, za, zb, true);
            float xl = xg + outward * 0.05f;
            Glow(new Vector3(xl, ya + 0.06f, za + 0.06f), new Vector3(xl, ya + 0.06f, zb - 0.06f), new Vector3(xl, yb - 0.06f, zb - 0.06f), new Vector3(xl, yb - 0.06f, za + 0.06f), new Vector3(outward, 0f, 0f));
            float xf = face - outward * 0.06f;
            b.Range(m.slate, xf - 0.06f, xf + 0.06f, yb - 0.06f, yb, za, zb);
            b.Range(m.slate, xf - 0.06f, xf + 0.06f, ya, ya + 0.06f, za, zb);
            b.Range(m.slate, xf - 0.06f, xf + 0.06f, ya, yb, za, za + 0.06f);
            b.Range(m.slate, xf - 0.06f, xf + 0.06f, ya, yb, zb - 0.06f, zb);
        }

        static void FrontWall(DormMeshBatch b, DormLayout L, M m, int lv)
        {
            float y = L.Y(lv), hw = L.w * 0.5f, hd = L.d * 0.5f, wallH = L.h - (lv + 1 < L.floors ? DormLayout.Slab : 0f);
            var holes = new List<Vector4>();
            var wins = new List<Vector2>();
            for (int i = 0; i <= DormLayout.RoomsPerFloor; i++)
            {
                float bx0 = i < DormLayout.RoomsPerFloor ? L.RoomX0(i) : L.stairX0, bx1 = i < DormLayout.RoomsPerFloor ? L.RoomX1(i) : L.x1;
                float cx = (bx0 + bx1) * 0.5f, ww = Mathf.Min(2.4f, bx1 - bx0 - 1.2f) * 0.5f;
                if (lv == 0 && Mathf.Abs(cx) < 1.5f + ww + 0.4f) continue; // entrance
                wins.Add(new Vector2(cx - ww, cx + ww));
                holes.Add(new Vector4(cx - ww, cx + ww, 0.9f, 2.5f));
            }
            if (lv == 0) holes.Add(new Vector4(-EntranceHalf, EntranceHalf, 0f, 2.8f));
            WallX(b, m.ext, -hw, hw, y, wallH, L.zFront, hd, holes);
            foreach (var wv in wins) WindowX(b, m, wv.x, wv.y, y + 0.9f, y + 2.5f, hd, 1f);
            // Slate pilasters between bays (the photo's dark columns, also outside).
            for (int i = 1; i <= DormLayout.RoomsPerFloor; i++)
            {
                float px = L.RoomX0(i) - DormLayout.Partition * 0.5f;
                if (i == DormLayout.RoomsPerFloor) px = L.stairX0 - DormLayout.Partition * 0.5f;
                if (lv == 0 && Mathf.Abs(px) < 1.8f) continue;
                b.Range(m.trim, px - 0.18f, px + 0.18f, y, y + L.h, hd, hd + 0.12f);
            }
        }

        static void SideWalls(DormMeshBatch b, DormLayout L, M m, int lv)
        {
            float y = L.Y(lv), hw = L.w * 0.5f, hd = L.d * 0.5f, wallH = L.h - (lv + 1 < L.floors ? DormLayout.Slab : 0f);
            WallZ(b, m.ext, -hw, L.x0, y, wallH, L.zBack, hd, new List<Vector4>
            {
                new Vector4(L.zCorr + 0.4f, L.zFront - 0.4f, 0.9f, 2.5f),
            });
            WindowZ(b, m, L.zCorr + 0.4f, L.zFront - 0.4f, y + 0.9f, y + 2.5f, -hw, -1f);
            // Staircase side: a window at each landing (staggered half a storey up).
            float wy0 = 1.0f, wy1 = 2.6f;
            WallZ(b, m.ext, L.x1, hw, y, wallH, L.zBack, hd, new List<Vector4>
            {
                new Vector4(L.zLandingBack + 0.3f, L.zLandingFront - 0.1f, wy0, wy1),
                new Vector4(L.zCorr + 0.4f, L.zFront - 0.4f, 0.9f, 2.5f),
            });
            WindowZ(b, m, L.zLandingBack + 0.3f, L.zLandingFront - 0.1f, y + wy0, y + wy1, hw, 1f);
            WindowZ(b, m, L.zCorr + 0.4f, L.zFront - 0.4f, y + 0.9f, y + 2.5f, hw, 1f);
        }

        static void StairBayBack(DormMeshBatch b, DormLayout L, M m, int lv)
        {
            float y = L.Y(lv), wallH = L.h - DormLayout.Slab;
            WallX(b, m.ext, L.stairX0 - DormLayout.Partition, L.x1, y, wallH, L.zBack, L.zBack + DormLayout.OuterWall,
                new List<Vector4> { new Vector4(L.stairX0 + 0.5f, L.x1 - 0.5f, 0.9f, 2.4f) });
            WindowX(b, m, L.stairX0 + 0.5f, L.x1 - 0.5f, y + 0.9f, y + 2.4f, L.zBack, -1f);
        }

        // ------------------------------------------------------------------ rooms

        static void RoomBay(DormMeshBatch b, DormLayout L, M m, int lv, int i, Transform shell, System.Random rng)
        {
            float y = L.Y(lv), wallH = L.h - DormLayout.Slab, P = DormLayout.Partition;
            float rx0 = L.RoomX0(i), rx1 = L.RoomX1(i);
            bool hollow = lv < DormLayout.HollowLevels, open = DormLayout.Enterable(lv, i);
            float bathX0 = rx1 - DormLayout.BathWidth, balX1 = bathX0 - P;
            float zb = L.zBack;

            // Partition to the next bay (full depth inside the hollow floors, back zone only above).
            float pz1 = hollow ? L.zCorr : L.zRoomBack;
            b.Range(m.wall, rx1, rx1 + P, y, y + wallH, zb, pz1, true);
            if (i == 0) b.Range(m.wall, rx0 - 0.01f, rx0, y, y + wallH, zb, pz1);

            // Balcony: solid parapet + slate rail, open above (guard collider so nobody climbs out).
            b.Range(m.ext, rx0, balX1, y, y + 1.05f, zb, zb + 0.15f, true);
            b.Range(m.slate, rx0, balX1, y + 1.05f, y + 1.12f, zb - 0.02f, zb + 0.17f);
            if (hollow) b.Guard(rx0, balX1, y + 1.05f, y + wallH, zb, zb + 0.15f);
            // Sink on the balcony against the bathroom wall.
            b.Range(m.porcelain, balX1 - 0.55f, balX1, y, y + 0.85f, zb + 0.25f, zb + 0.85f, hollow);
            b.Range(m.slate, balX1 - 0.06f, balX1 - 0.02f, y + 1.1f, y + 1.7f, zb + 0.3f, zb + 0.8f); // mirror
            // Drying rod + laundry.
            float rodY = y + wallH - 0.35f, rodZ = zb + 0.75f;
            b.Range(m.railing, rx0 + 0.05f, balX1 - 0.05f, rodY - 0.02f, rodY + 0.02f, rodZ - 0.02f, rodZ + 0.02f);
            int items = lv == DormLayout.PlayerLevel && i == DormLayout.PlayerRoom ? 5 : rng.Next(0, 5);
            float span = balX1 - rx0 - 0.4f;
            for (int k = 0; k < items; k++)
            {
                float cx = rx0 + 0.3f + span * (k + 0.5f) / Mathf.Max(items, 1);
                var cloth = m.cloth[rng.Next(m.cloth.Length)];
                int kind = rng.Next(3);
                Vector3 size = kind == 0 ? new Vector3(0.42f, 0.55f, 0.03f) : kind == 1 ? new Vector3(0.32f, 0.75f, 0.03f) : new Vector3(0.3f, 0.5f, 0.02f);
                b.Box(m.railing, new Vector3(cx, rodY - 0.08f, rodZ), new Vector3(0.36f, 0.02f, 0.02f)); // hanger
                b.Box(cloth, new Vector3(cx, rodY - 0.1f - size.y * 0.5f, rodZ), size);
                if (kind == 0) b.Box(cloth, new Vector3(cx, rodY - 0.18f, rodZ), new Vector3(0.62f, 0.14f, 0.03f)); // sleeves
            }

            // Bathroom: outer wall with a small window, side wall with a door off the balcony.
            WallX(b, m.ext, bathX0 - P, rx1, y, wallH, zb, zb + P, new List<Vector4> { new Vector4(bathX0 + 0.4f, rx1 - 0.4f, 1.6f, 2.3f) });
            b.Range(m.winGlass, bathX0 + 0.4f, rx1 - 0.4f, y + 1.6f, y + 2.3f, zb + 0.03f, zb + 0.07f, true);
            float dz0 = L.zBackZone - 0.95f, dz1 = L.zBackZone - 0.15f;
            WallZ(b, m.bathTile, bathX0 - P, bathX0, y, wallH, zb + P, L.zBackZone, new List<Vector4> { new Vector4(dz0, dz1, 0f, 2.05f) });
            b.Range(m.slate, bathX0 - P - 0.02f, bathX0 + 0.02f, y + 2.05f, y + 2.12f, dz0 - 0.05f, dz1 + 0.05f);
            if (open)
            {
                // Door swung into the bathroom, toilet, shower corner, lower ceiling with a light panel.
                b.Range(m.railing, bathX0, bathX0 + 0.8f, y, y + 2.03f, dz1 - 0.04f, dz1);
                b.Range(m.bathTile, bathX0, rx1, y, y + 0.02f, zb + P, L.zBackZone);
                float tx = bathX0 + 0.45f;
                b.Range(m.porcelain, tx - 0.2f, tx + 0.2f, y, y + 0.4f, zb + P + 0.15f, zb + P + 0.7f, true);
                b.Range(m.porcelain, tx - 0.22f, tx + 0.22f, y + 0.4f, y + 0.45f, zb + P + 0.12f, zb + P + 0.72f);
                b.Range(m.porcelain, tx - 0.2f, tx + 0.2f, y + 0.45f, y + 0.85f, zb + P, zb + P + 0.18f);
                float sx = rx1 - 0.45f;
                b.Range(m.porcelain, sx - 0.42f, rx1, y, y + 0.06f, zb + P, zb + P + 0.9f);
                b.Range(m.glass, sx - 0.45f, sx - 0.42f, y, y + 1.9f, zb + P, zb + P + 0.9f);
                b.Range(m.slate, rx1 - 0.08f, rx1 - 0.02f, y + 1.9f, y + 1.95f, zb + P + 0.4f, zb + P + 0.55f); // shower head
                b.Range(m.slate, rx1 - 0.04f, rx1 - 0.01f, y + 1.0f, y + 1.95f, zb + P + 0.45f, zb + P + 0.5f);
                b.Range(m.ceiling, bathX0, rx1, y + 2.55f, y + 2.6f, zb + P, L.zBackZone);
                b.Range(m.lightPanel, bathX0 + 0.5f, rx1 - 0.5f, y + 2.53f, y + 2.55f, zb + 0.7f, zb + 1.2f);
            }
            else b.Range(m.door, bathX0 - P + 0.02f, bathX0 - 0.02f, y, y + 2.03f, dz0, dz1, hollow);
            if (hollow) b.Range(m.bathTile, bathX0, rx1, y, y + wallH, L.zBackZone - 0.02f, L.zBackZone); // bath face toward the room wall

            // Room back wall with the sliding balcony door (glass, green curtains behind when closed).
            float gx0 = rx0 + 0.35f, gx1 = Mathf.Min(balX1 - 0.35f, gx0 + 1.8f);
            WallX(b, m.wall, rx0, rx1, y, wallH, L.zBackZone, L.zRoomBack, new List<Vector4> { new Vector4(gx0, gx1, 0f, 2.3f) });
            float gz = L.zBackZone + 0.06f;
            b.Range(m.slate, gx0, gx1, y + 2.26f, y + 2.3f, L.zBackZone, L.zRoomBack);
            b.Range(m.slate, gx0, gx0 + 0.05f, y, y + 2.3f, L.zBackZone, L.zRoomBack);
            b.Range(m.slate, gx1 - 0.05f, gx1, y, y + 2.3f, L.zBackZone, L.zRoomBack);
            float gm = (gx0 + gx1) * 0.5f;
            if (open)
                b.Range(m.glass, gx0 + 0.05f, gm, y, y + 2.26f, gz - 0.02f, gz + 0.02f, true); // one panel slid open
            else
            {
                b.Range(m.glass, gx0 + 0.05f, gx1 - 0.05f, y, y + 2.26f, gz - 0.02f, gz + 0.02f, hollow);
                b.Range(m.slate, gm - 0.03f, gm + 0.03f, y, y + 2.26f, gz - 0.04f, gz + 0.04f);
                float c = 0.4f + 0.5f * (float)rng.NextDouble();
                b.Range(m.curtain, gx0 + 0.05f, gx0 + 0.05f + c, y + 0.05f, y + 2.25f, gz + 0.05f, gz + 0.09f);
                b.Range(m.curtain, gx1 - 0.05f - c, gx1 - 0.05f, y + 0.05f, y + 2.25f, gz + 0.05f, gz + 0.09f);
            }
            // Air conditioner outdoor unit on the balcony.
            b.Range(m.railing, balX1 - 1.4f, balX1 - 0.7f, y + wallH - 0.7f, y + wallH - 0.2f, L.zBackZone - 0.3f, L.zBackZone);

            if (!hollow) return;
            // Corridor wall with the door, slate door frame + transom, number plate.
            float dcx = (rx0 + rx1) * 0.5f, hdw = DormLayout.DoorWidth * 0.5f;
            WallX(b, m.wall, rx0, rx1 + P, y, wallH, L.zRoomFront, L.zCorr, new List<Vector4> { new Vector4(dcx - hdw, dcx + hdw, 0f, DormLayout.DoorHeight) });
            float fz0 = L.zCorr, fz1 = L.zCorr + 0.05f;
            b.Range(m.slate, dcx - hdw - 0.09f, dcx - hdw, y, y + 2.75f, L.zRoomFront - 0.01f, fz1);
            b.Range(m.slate, dcx + hdw, dcx + hdw + 0.09f, y, y + 2.75f, L.zRoomFront - 0.01f, fz1);
            b.Range(m.slate, dcx - hdw, dcx + hdw, y + DormLayout.DoorHeight, y + DormLayout.DoorHeight + 0.07f, L.zRoomFront - 0.01f, fz1);
            b.Range(m.winGlass, dcx - hdw, dcx + hdw, y + DormLayout.DoorHeight + 0.07f, y + 2.68f, fz0, fz0 + 0.02f);
            b.Range(m.slate, dcx - hdw, dcx + hdw, y + 2.68f, y + 2.75f, L.zRoomFront - 0.01f, fz1);
            if (open)
            {
                float lx1 = Mathf.Min(dcx + hdw + DormLayout.DoorWidth - 0.04f, rx1 - 0.06f);
                b.Range(m.door, dcx + hdw + 0.02f, lx1, y, y + DormLayout.DoorHeight - 0.02f, L.zRoomFront - 0.07f, L.zRoomFront - 0.02f, true);
                b.Range(m.slate, lx1 - 0.16f, lx1 - 0.1f, y + 0.95f, y + 1.05f, L.zRoomFront - 0.11f, L.zRoomFront - 0.07f); // handle
            }
            else
            {
                b.Range(m.door, dcx - hdw, dcx + hdw, y, y + DormLayout.DoorHeight - 0.02f, L.zRoomFront + 0.02f, L.zRoomFront + 0.07f, true);
                b.Range(m.slate, dcx + hdw - 0.16f, dcx + hdw - 0.1f, y + 0.95f, y + 1.05f, L.zRoomFront + 0.07f, L.zRoomFront + 0.11f); // handle
            }
            // Number plate on the door (white plate, dark digits).
            float plateZ = open ? L.zCorr + 0.03f : L.zRoomFront + 0.08f;
            float plateX = open ? dcx - hdw - 0.35f : dcx;
            b.Range(m.trim, plateX - 0.17f, plateX + 0.17f, y + 1.62f, y + 1.8f, plateZ - 0.01f, plateZ + 0.01f);
            Sign(shell, $"Plate_{L.RoomNumber(lv, i)}", DoorPlateKey, L.RoomNumber(lv, i).ToString(), new Vector3(plateX, y + 1.71f, plateZ + 0.015f), 0.11f, new Color(0.2f, 0.25f, 0.3f));
            if (open)
            {
                // Green exit signs: inside next to the door (出门右转 · 下楼) and on the corridor wall opposite the door
                // (安全出口 →). The stairs are always to the right when you walk out (+X end of the corridor).
                var green = GreyboxKit.LoadOrCreateMaterial("M_Dorm_ExitSign", new Color(0.10f, 0.58f, 0.32f));
                float sx = dcx - hdw - 0.65f, sz = L.zRoomFront - 0.03f;
                b.Range(green, sx - 0.5f, sx + 0.5f, y + 1.86f, y + 2.14f, sz, sz + 0.03f);
                Sign(shell, $"ExitHint_{L.RoomNumber(lv, i)}", "dorm.exit_hint", null, new Vector3(sx, y + 2.0f, sz - 0.005f), 0.1f, Color.white, 0f);
                float cz = L.zFront - 0.05f;
                b.Range(green, dcx - 0.4f, dcx + 0.4f, y + 2.62f, y + 2.86f, cz, cz + 0.03f);
                Sign(shell, $"ExitSign_{L.RoomNumber(lv, i)}", "dorm.exit_sign", null, new Vector3(dcx, y + 2.74f, cz - 0.005f), 0.09f, Color.white, 0f);
            }
        }

        // ------------------------------------------------------------------ corridor, lobby

        static void Corridor(DormMeshBatch b, DormLayout L, M m, int lv, Transform shell)
        {
            float y = L.Y(lv), ch = y + DormLayout.CorridorCeiling, zc = L.zCorr, zf = L.zFront;
            // Beige stone-tile wainscot (lower 1.1 m) on both corridor walls, with seams.
            const float wh = 1.1f;
            foreach (var (z0, z1) in new[] { (zf - 0.02f, zf), (zc, zc + 0.02f) })
            {
                if (lv == 0 && z0 < zc + 0.1f) continue; // ground floor: open lobby, no room wall
                // Ground floor front wall: the wainscot stops at the entrance (it used to run across the doorway).
                (float, float)[] spans;
                if (z0 < zc + 0.1f)
                {
                    // Room-side wall: stop at every door (frame included) and at the stair hall opening, which it
                    // used to run straight across (a see-through, walk-through board in front of each door).
                    var list = new List<(float, float)>();
                    float xa = L.x0, hdw = DormLayout.DoorWidth * 0.5f + 0.09f;
                    for (int i = 0; i < DormLayout.RoomsPerFloor; i++)
                    {
                        float dcx = L.RoomCx(i);
                        list.Add((xa, dcx - hdw));
                        xa = dcx + hdw;
                    }
                    list.Add((xa, L.stairX0 - DormLayout.Partition));
                    spans = list.ToArray();
                }
                else spans = lv == 0
                    ? new[] { (L.x0, -EntranceHalf), (EntranceHalf, L.x1) }
                    : new[] { (L.x0, L.x1) };
                foreach (var (xa, xb) in spans)
                {
                    b.Range(m.wainscot, xa, xb, y, y + wh, z0, z1);
                    b.Range(m.seam, xa, xb, y + wh - 0.01f, y + wh + 0.01f, z0 - 0.005f, z1 + 0.005f);
                    b.Range(m.seam, xa, xb, y + wh * 0.5f - 0.005f, y + wh * 0.5f + 0.005f, z0 - 0.005f, z1 + 0.005f);
                    for (float x = xa + 0.6f; x < xb; x += 0.6f)
                        b.Range(m.seam, x - 0.005f, x + 0.005f, y, y + wh, z0 - 0.005f, z1 + 0.005f);
                }
            }
            // Suspended grid ceiling with long light panels.
            b.Range(m.ceiling, L.x0, L.x1, ch, ch + 0.03f, zc, zf);
            for (float x = L.x0 + 0.6f; x < L.x1; x += 0.6f)
                b.Range(m.grid, x - 0.012f, x + 0.012f, ch - 0.01f, ch, zc, zf);
            for (float z = zc + 0.6f; z < zf; z += 0.6f)
                b.Range(m.grid, L.x0, L.x1, ch - 0.01f, ch, z - 0.012f, z + 0.012f);
            float czm = (zc + zf) * 0.5f;
            for (float x = L.x0 + 1.5f; x < L.x1 - 0.5f; x += 3.0f)
                b.Range(m.lightPanel, x - 0.6f, x + 0.6f, ch - 0.02f, ch, czm - 0.15f, czm + 0.15f);
            // Slate pillars at each partition, on both corridor walls.
            for (int i = 1; i <= DormLayout.RoomsPerFloor; i++)
            {
                float px = (i < DormLayout.RoomsPerFloor ? L.RoomX0(i) : L.stairX0) - DormLayout.Partition * 0.5f;
                b.Range(m.slate, px - 0.17f, px + 0.17f, y, ch, zf - 0.14f, zf, true);
                if (lv > 0) b.Range(m.slate, px - 0.17f, px + 0.17f, y, ch, zc, zc + 0.14f, true);
            }
            // Corridor end walls are the outer side walls; lights.
            for (float x = -L.w * 0.5f + L.w / 6f; x < L.w * 0.5f; x += L.w / 3f)
                PointLight(shell, $"Corridor_Light_{lv}", new Vector3(x, ch - 0.3f, czm), 9f, 2.2f);
        }

        static void GroundFloor(DormMeshBatch b, DormLayout L, M m, Transform shell)
        {
            float h = L.h - DormLayout.Slab, zb = L.zBack;
            // Back wall with windows per bay.
            var holes = new List<Vector4>();
            for (int i = 0; i < DormLayout.RoomsPerFloor; i++)
                holes.Add(new Vector4(L.RoomCx(i) - 1.2f, L.RoomCx(i) + 1.2f, 0.9f, 2.5f));
            WallX(b, m.ext, -L.w * 0.5f, L.stairX0 - DormLayout.Partition, 0f, h, zb, zb + DormLayout.OuterWall, holes);
            foreach (var o in holes) WindowX(b, m, o.x, o.y, 0.9f, 2.5f, zb, -1f);
            StairBayBack(b, L, m, 0);
            b.Range(m.wainscot, L.x0, L.stairX0 - DormLayout.Partition, 0f, 1.1f, zb + DormLayout.OuterWall, zb + DormLayout.OuterWall + 0.02f);
            // Lobby: 宿管 counter by the left wall, mailboxes, notice board, benches, a few pillars.
            float lx = L.x0;
            b.Range(m.door, lx + 2.0f, lx + 2.6f, 0f, 1.05f, -2.5f, 2.5f, true);
            b.Range(m.trim, lx + 1.95f, lx + 2.65f, 1.05f, 1.1f, -2.55f, 2.55f);
            b.Range(m.glass, lx + 2.25f, lx + 2.3f, 1.1f, 2.4f, -2.5f, 2.5f);
            b.Range(m.wall, lx, lx + 2.0f, 0f, h, -2.55f, -2.5f, true);
            b.Range(m.wall, lx, lx + 2.0f, 0f, h, 2.5f, 2.55f, true);
            for (int k = 0; k < 6; k++) // mailboxes on the back wall
                b.Range(k % 2 == 0 ? m.slate : m.grid, -3f + k * 0.55f, -2.5f + k * 0.55f, 0.9f, 2.0f, zb + DormLayout.OuterWall, zb + DormLayout.OuterWall + 0.3f, true);
            b.Range(m.trim, 2.0f, 4.0f, 1.2f, 2.2f, zb + DormLayout.OuterWall, zb + DormLayout.OuterWall + 0.04f); // notice board
            b.Range(m.cloth[0], 2.2f, 2.7f, 1.4f, 1.9f, zb + DormLayout.OuterWall + 0.04f, zb + DormLayout.OuterWall + 0.05f);
            b.Range(m.cloth[3], 3.0f, 3.7f, 1.5f, 2.0f, zb + DormLayout.OuterWall + 0.04f, zb + DormLayout.OuterWall + 0.05f);
            for (int k = 0; k < 2; k++)
                b.Range(m.door, -6.5f + k * 9f, -4.7f + k * 9f, 0f, 0.45f, zb + 0.6f, zb + 1.0f, true);
            for (int i = 1; i < DormLayout.RoomsPerFloor; i++)
            {
                float px = L.RoomX0(i) - DormLayout.Partition * 0.5f;
                if (Mathf.Abs(px) < 2f) continue;
                b.Range(m.slate, px - 0.2f, px + 0.2f, 0f, h, L.zRoomFront - 0.2f, L.zRoomFront + 0.2f, true);
            }
            b.Range(m.ceiling, L.x0, L.x1, h - 0.02f, h, zb, L.zCorr);
            for (float x = L.x0 + 3f; x < L.stairX0 - 1f; x += 4f)
                b.Range(m.lightPanel, x - 0.6f, x + 0.6f, h - 0.04f, h - 0.02f, -0.15f, 0.15f);
            PointLight(shell, "Lobby_Light_L", new Vector3(-L.w * 0.25f, h - 0.5f, 0f), 10f, 2.5f);
            PointLight(shell, "Lobby_Light_R", new Vector3(L.w * 0.2f, h - 0.5f, 0f), 10f, 2.5f);
        }

        // ------------------------------------------------------------------ staircase

        static void Stairs(DormMeshBatch b, DormLayout L, M m, Transform shell)
        {
            float P = DormLayout.Partition, hdh = L.h * 0.5f;
            var root = new GameObject("Dorm_Stairs").transform;
            root.SetParent(shell, false);
            float a0 = L.stairX0, a1 = L.stairX0 + L.laneW, b0 = L.x1 - L.laneW, b1 = L.x1;
            int path = 0;
            void Waypoint(Vector3 p)
            {
                var t = new GameObject($"StairPath_{path++}").transform;
                t.SetParent(root, false);
                t.localPosition = p;
            }
            Waypoint(new Vector3(L.LaneA, 0.05f, L.zCorr + 0.8f));
            for (int lv = 0; lv < DormLayout.HollowLevels; lv++)
            {
                float y = L.Y(lv), wallH = L.h - DormLayout.Slab;
                // Walls of the stairwell: partition to the rooms, back wall behind the landing.
                b.Range(m.wall, a0 - P, a0, y, y + wallH, L.zBack, L.zCorr, true);
                b.Range(m.wall, a0, b1, y, y + wallH, L.zLandingBack - P, L.zLandingBack, true);
                b.Range(m.wainscot, a0, a0 + 0.02f, y, y + 1.1f, L.zLandingBack, L.zCorr);
                if (lv == DormLayout.HollowLevels - 1)
                {
                    // Top hollow floor: railing over the shaft of the flight below.
                    b.Range(m.slate, a0, a1 + 0.05f, y + 1.0f, y + 1.05f, L.zStair - 0.05f, L.zStair);
                    for (float x = a0 + 0.1f; x < a1; x += 0.12f)
                        b.Range(m.railing, x - 0.01f, x + 0.01f, y, y + 1.0f, L.zStair - 0.03f, L.zStair - 0.01f);
                    b.Guard(a0, a1 + 0.05f, y, y + 2.2f, L.zStair - 0.1f, L.zStair);
                    PointLight(shell, $"Stair_Light_{lv}", new Vector3((a0 + b1) * 0.5f, y + 2.6f, (L.zLandingBack + L.zStair) * 0.5f), 7f, 1.6f);
                    continue;
                }
                bool solid = lv == 0;
                for (int s = 0; s < DormLayout.StepsPerFlight - 1; s++)
                {
                    float top = y + (s + 1) * L.rise;
                    float za = L.zStair - (s + 1) * DormLayout.Tread, zbb = L.zStair - s * DormLayout.Tread;
                    b.Range(m.corrFloor, a0, a1, solid ? y : top - L.rise - 0.25f, top, za, zbb);
                    float topB = y + hdh + (s + 1) * L.rise;
                    float zb0 = L.zLandingFront + s * DormLayout.Tread, zb1 = zb0 + DormLayout.Tread;
                    b.Range(m.corrFloor, b0, b1, solid ? y : topB - L.rise - 0.25f, topB, zb0, zb1);
                    // Darker risers so each step reads (all-white steps looked like one flat floor from above), slate nosing strips.
                    b.Range(m.riser, a0, a1, top - L.rise, top - 0.01f, zbb, zbb + 0.01f);
                    b.Range(m.riser, b0, b1, topB - L.rise, topB - 0.01f, zb0 - 0.01f, zb0);
                    b.Range(m.slate, a0, a1, top - 0.01f, top + 0.005f, zbb - 0.04f, zbb + 0.01f);
                    b.Range(m.slate, b0, b1, topB - 0.01f, topB + 0.005f, zb0 - 0.01f, zb0 + 0.04f);
                }
                if (!solid)
                {
                    // Sloped concrete soffit under both flights: without it the steps were separate blocks and their
                    // stepped undersides looked like a slab floating over the stairwell.
                    float run = (DormLayout.StepsPerFlight - 1) * DormLayout.Tread, climb = (DormLayout.StepsPerFlight - 1) * L.rise;
                    float th = L.rise + 0.12f, slen = Mathf.Sqrt(run * run + climb * climb);
                    var dirA = new Vector3(0f, climb, -run).normalized;
                    var rotA = Quaternion.LookRotation(dirA, Vector3.up);
                    var topA = new Vector3(L.LaneA, y - 0.25f + climb * 0.5f, L.zStair - run * 0.5f);
                    b.OrientedBox(m.wall, topA - (rotA * Vector3.up) * (th * 0.5f), new Vector3(L.laneW, th, slen), rotA);
                    var dirB = new Vector3(0f, climb, run).normalized;
                    var rotB2 = Quaternion.LookRotation(dirB, Vector3.up);
                    var topB2 = new Vector3(L.LaneB, y + hdh - 0.25f + climb * 0.5f, L.zLandingFront + run * 0.5f);
                    b.OrientedBox(m.wall, topB2 - (rotB2 * Vector3.up) * (th * 0.5f), new Vector3(L.laneW, th, slen), rotB2);
                }
                // Last riser of each flight: the slab edge at the landing (lane A) and the floor above (lane B).
                b.Range(m.riser, a0, a1, y + hdh - L.rise, y + hdh - 0.01f, L.zLandingFront, L.zLandingFront + 0.01f);
                b.Range(m.slate, a0, a1, y + hdh - 0.01f, y + hdh + 0.005f, L.zLandingFront - 0.04f, L.zLandingFront + 0.01f);
                b.Range(m.riser, b0, b1, y + L.h - L.rise, y + L.h - 0.01f, L.zStair - 0.01f, L.zStair);
                b.Range(m.slate, b0, b1, y + L.h - 0.01f, y + L.h + 0.005f, L.zStair - 0.01f, L.zStair + 0.04f);
                // Landing.
                b.Range(m.corrFloor, a0, b1, solid ? y : y + hdh - 0.25f, y + hdh, L.zLandingBack, L.zLandingFront, true);
                // Invisible ramps along the step nosings (CharacterController: slope < 45, no step snagging).
                b.Ramp(new Vector3(L.LaneA, y, L.zStair), new Vector3(L.LaneA, y + hdh, L.zLandingFront), L.laneW);
                b.Ramp(new Vector3(L.LaneB, y + hdh, L.zLandingFront), new Vector3(L.LaneB, y + L.h, L.zStair), L.laneW);
                if (solid)
                {
                    // Only under the upper flight: a fill under the first flight stood above its ramp and blocked the stairs.
                    b.Solid(b0, b1, y, y + hdh - 0.3f, L.zLandingFront, L.zStair - 0.6f);
                }
                // Balustrade between the flights: white bars, slate handrail; a tall guard so nobody hops across.
                float gx = (a1 + b0) * 0.5f;
                for (int s = 0; s <= DormLayout.StepsPerFlight - 1; s += 2)
                {
                    float z = L.zStair - s * DormLayout.Tread - 0.1f;
                    float yA = y + s * L.rise;
                    b.Range(m.railing, gx - 0.02f, gx + 0.02f, yA, yA + 1.0f, z - 0.02f, z + 0.02f);
                }
                float len = Mathf.Sqrt(Mathf.Pow(L.zStair - L.zLandingFront, 2) + hdh * hdh);
                var rot = Quaternion.LookRotation(new Vector3(0f, hdh, L.zLandingFront - L.zStair).normalized);
                b.OrientedBox(m.slate, new Vector3(gx, y + hdh * 0.5f + 1.0f, (L.zStair + L.zLandingFront) * 0.5f), new Vector3(0.06f, 0.05f, len), rot);
                var rotB = Quaternion.LookRotation(new Vector3(0f, hdh, L.zStair - L.zLandingFront).normalized);
                b.OrientedBox(m.slate, new Vector3(gx + 0.04f, y + hdh * 1.5f + 1.0f, (L.zStair + L.zLandingFront) * 0.5f), new Vector3(0.06f, 0.05f, len), rotB);
                b.Guard(a1, b0, y, y + L.h + 2.0f, L.zLandingFront, L.zStair);
                Waypoint(new Vector3(L.LaneA, y + hdh + 0.05f, L.zLandingFront - 0.5f));
                Waypoint(new Vector3(L.LaneB, y + hdh + 0.05f, L.zLandingFront - 0.5f));
                Waypoint(new Vector3(L.LaneB, y + L.h + 0.05f, L.zCorr + 0.8f));
                if (lv + 1 < DormLayout.HollowLevels - 1) Waypoint(new Vector3(L.LaneA, y + L.h + 0.05f, L.zCorr + 0.8f));
                PointLight(shell, $"Stair_Light_{lv}", new Vector3((a0 + b1) * 0.5f, y + hdh + 2.2f, L.zLandingFront - 0.5f), 7f, 1.6f);
                // Ceiling of the closed store room behind the landing (keeps the shaft tidy).
                b.Range(m.ceiling, a0, b1, y + L.h + hdh + 1.6f, y + L.h + hdh + 1.62f, L.zLandingBack - 0.01f, L.zLandingBack);
            }
        }

        // ------------------------------------------------------------------ roof and entrance

        static void Roof(DormMeshBatch b, DormLayout L, M m, float top)
        {
            float hw = L.w * 0.5f, hd = L.d * 0.5f;
            b.Range(m.roof, -hw, hw, top - DormLayout.Slab, top + 0.05f, L.zBack, hd, true);
            b.Range(m.trim, -hw - 0.05f, hw + 0.05f, top, top + 1.0f, hd - 0.2f, hd + 0.05f, true);
            b.Range(m.trim, -hw - 0.05f, hw + 0.05f, top, top + 1.0f, L.zBack - 0.05f, L.zBack + 0.2f, true);
            b.Range(m.trim, -hw - 0.05f, -hw + 0.2f, top, top + 1.0f, L.zBack, hd, true);
            b.Range(m.trim, hw - 0.2f, hw + 0.05f, top, top + 1.0f, L.zBack, hd, true);
            b.Range(m.slate, -hw - 0.06f, hw + 0.06f, top + 1.0f, top + 1.08f, hd - 0.2f, hd + 0.06f);
            b.Range(m.slate, -hw - 0.06f, hw + 0.06f, top + 1.0f, top + 1.08f, L.zBack - 0.06f, L.zBack + 0.2f);
            // Stair head house and water tank.
            b.Range(m.ext, L.stairX0 - 0.3f, hw - 0.2f, top, top + 3.0f, L.zLandingBack - 0.5f, L.zFront, true);
            b.Range(m.trim, L.stairX0 - 0.45f, hw - 0.05f, top + 3.0f, top + 3.15f, L.zLandingBack - 0.65f, L.zFront + 0.15f);
            b.Range(m.slate, L.stairX0 - 0.31f, L.stairX0 - 0.29f, top, top + 2.1f, L.zCorr, L.zCorr + 1.0f);
            b.Range(m.trim, L.stairX0 - 3.5f, L.stairX0 - 1.0f, top + 0.5f, top + 2.0f, -2f, 0f);
            b.Range(m.slate, L.stairX0 - 3.4f, L.stairX0 - 1.1f, top, top + 0.5f, -1.9f, -0.1f);
            for (int k = 0; k < 4; k++) // a row of AC units / vents
                b.Range(m.grid, -hw + 2f + k * 2.2f, -hw + 3.2f + k * 2.2f, top, top + 0.6f, L.zBack + 1.0f, L.zBack + 1.6f);
        }

        static void Entrance(DormMeshBatch b, DormLayout L, M m, Transform shell)
        {
            float hd = L.d * 0.5f;
            // Canopy on two slate columns, glass doors folded open, steps.
            b.Range(m.trim, -2.6f, 2.6f, 3.0f, 3.25f, hd, hd + 2.2f, true);
            b.Range(m.slate, -2.62f, 2.62f, 2.92f, 3.0f, hd + 2.0f, hd + 2.22f);
            foreach (float sx in new[] { -2.4f, 2.4f })
                b.Range(m.slate, sx - 0.14f, sx + 0.14f, 0f, 3.0f, hd + 1.8f, hd + 2.08f, true);
            b.Range(m.slate, -1.58f, 1.58f, 2.8f, 2.9f, hd - 0.05f, hd + 0.05f);
            b.Range(m.slate, -1.58f, -1.5f, 0f, 2.8f, hd - 0.05f, hd + 0.05f);
            b.Range(m.slate, 1.5f, 1.58f, 0f, 2.8f, hd - 0.05f, hd + 0.05f);
            b.Range(m.glass, -1.5f, -1.45f, 0f, 2.75f, hd - 0.25f - 1.4f, hd - 0.25f);
            b.Range(m.glass, 1.45f, 1.5f, 0f, 2.75f, hd - 0.25f - 1.4f, hd - 0.25f);
            b.Range(m.trim, -2.6f, 2.6f, -0.05f, 0.05f, hd, hd + 2.2f);
            Sign(shell, "BuildingName", BuildingNameKey, null, new Vector3(0f, 3.55f, hd + 0.08f), 0.45f, new Color(0.25f, 0.3f, 0.38f));
        }

        // ------------------------------------------------------------------ helpers

        static void PointLight(Transform parent, string name, Vector3 local, float range, float intensity)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = local;
            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.range = range;
            light.intensity = intensity;
            light.color = new Color(1f, 0.98f, 0.94f);
            light.shadows = LightShadows.None;
        }

        /// <summary>Localized 3D lettering facing +Z (the corridor / street).</summary>
        /// <summary>World text; <paramref name="yaw"/> 180 (default) reads from +Z (the corridor), 0 reads from -Z.</summary>
        static void Sign(Transform parent, string name, string key, string arg, Vector3 local, float letterHeight, Color color, float yaw = 180f)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = local;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f); // TextMesh reads towards -Z of its transform
            go.AddComponent<TextMesh>();
            var ws = go.AddComponent<CampusRx.UI.WorldSign>();
            var so = new SerializedObject(ws);
            so.FindProperty("textKey").stringValue = key;
            so.FindProperty("textArg").stringValue = arg ?? "";
            so.FindProperty("letterHeight").floatValue = letterHeight;
            so.FindProperty("color").colorValue = color;
            so.FindProperty("shader").objectReferenceValue = Shader.Find("CampusRx/WorldText");
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
