using CampusRx.Editor.Automation;
using UnityEngine;

namespace CampusRx.Editor.Campus
{
    /// <summary>
    /// Ground floor of the lab building: an entrance lobby (beige spiral stair from Reference/实验楼3.jpeg) behind
    /// the doors, then a glazed partition and the teaching lab (Reference/实验室.jpeg): island benches with dark
    /// resin tops and reagent shelves, fume hoods along the back wall, sinks and reagent cabinets on the left,
    /// instruments and gas cylinders on the right. Decor is merged into one mesh; gameplay pieces stay separate.
    /// </summary>
    internal static class LabInterior
    {
        const string RoomSignKey = "buildings_lab.sign_room";

        const float BenchWidth = 1.5f, BenchLength = 5.5f, BenchHeight = 0.9f;
        static readonly float[] BenchColumns = { -5.6f, 0f, 5.6f };
        static readonly float[] BenchRows = { 3f, -7f };

        public static void Build(InteriorContext ctx)
        {
            var props = ctx.props;
            var mats = LabMaterials.Load();
            var kit = new LabMeshKit();
            float hx = ctx.w * 0.5f, hz = ctx.d * 0.5f, h = ctx.storeyHeight;
            float inX = hx - LabBuilding.BandDepth - LabBuilding.WallThickness;   // inner face of the glass ring
            float inZ = hz - LabBuilding.BandDepth - LabBuilding.WallThickness;
            float r = LabBuilding.CornerRadius(ctx.spec.size) - LabBuilding.BandDepth - LabBuilding.WallThickness;
            float ceil = h - 0.02f;
            float partitionZ = inZ - 8f;

            // --- partition between lobby and lab: white dado, glass, white head; doorway in the middle.
            float pw = inX - (r > 0f ? 0f : 0f);
            foreach (float side in new[] { -1f, 1f })
            {
                float x0 = 1.5f, x1 = pw;
                float cx = side * (x0 + x1) * 0.5f, len = x1 - x0;
                kit.Box(mats.wall, new Vector3(cx, 0.45f, partitionZ), new Vector3(len, 0.9f, 0.15f));
                kit.Box(mats.glassClear, new Vector3(cx, 1.9f, partitionZ), new Vector3(len, 2f, 0.04f));
                kit.Box(mats.wall, new Vector3(cx, (2.9f + ceil) * 0.5f, partitionZ), new Vector3(len, ceil - 2.9f, 0.15f));
                for (float x = x0; x <= x1 + 0.01f; x += 1.5f)
                    kit.Box(mats.metal, new Vector3(side * x, 1.9f, partitionZ), new Vector3(0.05f, 2f, 0.08f));
                LabBuilding.ColliderBox(props, side < 0 ? "Partition_L" : "Partition_R", new Vector3(cx, h * 0.5f, partitionZ), new Vector3(len, h, 0.15f));
            }
            kit.Box(mats.wall, new Vector3(0f, (2.6f + ceil) * 0.5f, partitionZ), new Vector3(3f, ceil - 2.6f, 0.15f));
            kit.Box(mats.signPlate, new Vector3(0f, 3.05f, partitionZ + 0.09f), new Vector3(2.6f, 0.5f, 0.03f));
            LabBuilding.Sign(props, "Lab_Room_Sign", new Vector3(0f, 3.05f, partitionZ + 0.11f), 180f, RoomSignKey, Color.white, 0.3f);

            BuildLobby(props, kit, mats, inX, inZ, partitionZ);

            // --- fume hoods along the back wall (on a white panel covering the glazing).
            float backZ = -inZ;
            float straight = Mathf.Max(2f, inX - Mathf.Max(0f, r));
            kit.Box(mats.wall, new Vector3(0f, h * 0.5f, backZ + 0.05f), new Vector3(straight * 2f + 0.6f, h - 0.04f, 0.08f));
            int hoods = Mathf.Clamp(Mathf.FloorToInt(straight * 2f / 1.7f), 2, 6);
            for (int i = 0; i < hoods; i++)
            {
                float x = (i - (hoods - 1) * 0.5f) * 1.65f;
                FumeHood(props, kit, mats, i, x, backZ + 0.1f, ceil);
            }

            // --- left wall: sink counter and glass-door reagent cabinets.
            float leftX = -inX;
            float sideZ0 = -inZ + Mathf.Max(0f, r) + 0.3f;
            WallCounter(props, kit, mats, "SinkCounter", leftX + 0.38f, sideZ0, -1.5f, sinks: true, instruments: false);
            for (int i = 0; i < 4; i++)
            {
                float z = -0.6f + i * 1.05f;
                ReagentCabinet(kit, mats, leftX + 0.3f, z);
            }
            LabBuilding.ColliderBox(props, "ReagentCabinets", new Vector3(leftX + 0.3f, 1.05f, -0.6f + 1.5f * 1.05f), new Vector3(0.55f, 2.1f, 4.2f));

            // --- right wall: instrument counter and gas cylinders.
            float rightX = inX;
            WallCounter(props, kit, mats, "InstrumentCounter", rightX - 0.38f, sideZ0, 5.5f, sinks: false, instruments: true);
            for (int i = 0; i < 3; i++)
            {
                var p = new Vector3(rightX - 0.3f, 0f, 6.6f + i * 0.4f);
                kit.Cylinder(mats.cylinder, p, 0.13f, 0.13f, 1.35f, 12);
                kit.Cylinder(mats.cylinder, p + Vector3.up * 1.35f, 0.13f, 0.05f, 0.15f, 12);
                kit.Cylinder(mats.shelfMetal, p + Vector3.up * 1.5f, 0.03f, 0.03f, 0.1f, 6);
            }
            kit.Box(mats.metal, new Vector3(rightX - 0.18f, 1.0f, 7f), new Vector3(0.04f, 0.04f, 1.2f));
            LabBuilding.ColliderBox(props, "GasCylinders", new Vector3(rightX - 0.3f, 0.8f, 7f), new Vector3(0.4f, 1.6f, 1.2f));

            // --- island benches (gameplay: LabBench_{i} with a ClassroomSeat).
            int index = 0;
            foreach (float z in BenchRows)
                foreach (float x in BenchColumns)
                {
                    var bench = GreyboxKit.LocalBlock(props, $"LabBench_{index}", new Vector3(x, BenchHeight * 0.5f, z),
                        new Vector3(BenchWidth, BenchHeight, BenchLength), mats.cabinet);
                    bench.GetComponent<Renderer>().enabled = false;
                    CampusStage2Content.AddSeat(bench, ctx.spec.id, ctx.balance, ctx.save);
                    Bench(kit, mats, x, z, index);
                    index++;
                }

            // --- ceiling light panels.
            for (float z = -inZ + 3f; z < inZ - 1.5f; z += 3.2f)
                for (float x = -7.2f; x <= 7.21f; x += 3.6f)
                    kit.Box(mats.lightPanel, new Vector3(x, ceil - 0.015f, z), new Vector3(0.6f, 0.03f, 1.2f));

            kit.Build(props, "Lab_Interior_Decor", $"Lab_Interior_{ctx.spec.id}", null);

            // Lights (no shadows).
            AddLight(props, new Vector3(0f, h - 0.6f, (partitionZ + inZ) * 0.5f), 11f, 3.5f);
            foreach (float z in new[] { 2f, -10f })
                foreach (float x in new[] { -5.5f, 5.5f })
                    AddLight(props, new Vector3(x, h - 0.6f, z), 11f, 3.2f);

            GreyboxKit.PlaceCharacter(props, "Teacher_Lab", new Vector3(1.2f, 0f, backZ + 2.4f), 0f, "teacher_lab");
            GreyboxKit.PlaceCharacter(props, "Lab_Partner", new Vector3(BenchColumns[0] + BenchWidth * 0.5f + 0.55f, 0f, BenchRows[0] + 0.9f), -90f, "lab_partner");
        }

        static void AddLight(Transform parent, Vector3 pos, float range, float intensity)
        {
            var go = new GameObject("Lab_Light");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.range = range;
            light.intensity = intensity;
            light.color = new Color(1f, 0.97f, 0.92f);
            light.shadows = LightShadows.None;
        }

        // ------------------------------------------------------------------ pieces

        static void BuildLobby(Transform props, LabMeshKit kit, LabMaterials mats, float inX, float inZ, float partitionZ)
        {
            // Beige spiral stair wrapped round a column (decorative; goes up through the ceiling).
            var c = new Vector3(-7.5f, 0f, (partitionZ + inZ) * 0.5f);
            kit.Cylinder(mats.stair, c, 0.35f, 0.35f, 3.58f, 14);
            const int steps = 14;
            for (int i = 0; i < steps; i++)
            {
                float a = i * 26f;
                var rot = Quaternion.Euler(0f, a, 0f);
                float y = 0.2f + i * 0.24f;
                kit.Box(mats.stair, c + rot * new Vector3(0.95f, y, 0f), new Vector3(1.3f, 0.12f, 0.5f), rot);
                kit.Box(mats.stair, c + rot * new Vector3(1.6f, y + 0.5f, 0f), new Vector3(0.12f, 0.9f, 0.62f), rot);
            }
            LabBuilding.ColliderBox(props, "SpiralStair", c + Vector3.up * 1.8f, new Vector3(3.4f, 3.6f, 3.4f));

            // Notice board, a wooden bench and a potted plant.
            kit.Box(mats.board, new Vector3(6f, 1.55f, partitionZ + 0.1f), new Vector3(2.4f, 1.1f, 0.04f));
            kit.Box(mats.wood, new Vector3(6f, 1.55f, partitionZ + 0.09f), new Vector3(2.55f, 1.25f, 0.03f));
            kit.Box(mats.instrumentWhite, new Vector3(5.4f, 1.6f, partitionZ + 0.125f), new Vector3(0.4f, 0.55f, 0.01f));
            kit.Box(mats.liquidAmber, new Vector3(6.3f, 1.45f, partitionZ + 0.125f), new Vector3(0.5f, 0.35f, 0.01f));
            kit.Box(mats.wood, new Vector3(6f, 0.42f, partitionZ + 1.2f), new Vector3(2f, 0.08f, 0.5f));
            kit.Box(mats.metal, new Vector3(6f, 0.19f, partitionZ + 1.2f), new Vector3(1.8f, 0.38f, 0.3f));
            LabBuilding.ColliderBox(props, "Lobby_Bench", new Vector3(6f, 0.23f, partitionZ + 1.2f), new Vector3(2f, 0.46f, 0.5f));
            var potPos = new Vector3(inX - 1.2f, 0f, partitionZ + 0.8f);
            kit.Cylinder(mats.pot, potPos, 0.28f, 0.34f, 0.55f, 10);
            kit.Cylinder(mats.leaf, potPos + Vector3.up * 0.5f, 0.15f, 0.5f, 0.6f, 8);
            kit.Cylinder(mats.leaf, potPos + Vector3.up * 1.1f, 0.5f, 0.05f, 0.7f, 8);
        }

        static void FumeHood(Transform props, LabMeshKit kit, LabMaterials mats, int i, float x, float z0, float ceil)
        {
            const float w = 1.5f, d = 0.9f;
            float zc = z0 + d * 0.5f, zf = z0 + d;
            kit.Box(mats.hoodBody, new Vector3(x, 0.42f, zc), new Vector3(w, 0.84f, d - 0.04f));
            foreach (float s in new[] { -0.36f, 0.36f })
                kit.Box(mats.cabinetDoor, new Vector3(x + s, 0.46f, zf - 0.015f), new Vector3(0.66f, 0.66f, 0.01f));
            kit.Box(mats.benchTop, new Vector3(x, 0.87f, zc), new Vector3(w, 0.06f, d));
            foreach (float s in new[] { -1f, 1f })
                kit.Box(mats.hoodBody, new Vector3(x + s * (w * 0.5f - 0.04f), 1.5f, zc), new Vector3(0.08f, 1.2f, d));
            kit.Box(mats.hoodInside, new Vector3(x, 1.5f, z0 + 0.04f), new Vector3(w - 0.1f, 1.2f, 0.04f));
            kit.Box(mats.hoodBody, new Vector3(x, 2.35f, zc), new Vector3(w, 0.5f, d));
            kit.Box(mats.glassClear, new Vector3(x, 1.62f, zf - 0.06f), new Vector3(w - 0.16f, 0.8f, 0.02f));
            kit.Box(mats.hoodTrim, new Vector3(x, 1.2f, zf - 0.04f), new Vector3(w - 0.16f, 0.06f, 0.05f));
            kit.Box(mats.screen, new Vector3(x + w * 0.5f - 0.2f, 2.35f, zf + 0.005f), new Vector3(0.16f, 0.12f, 0.01f));
            kit.Box(mats.shelfMetal, new Vector3(x, (2.6f + ceil) * 0.5f, z0 + 0.3f), new Vector3(0.35f, ceil - 2.6f, 0.35f));
            Flask(kit, mats, new Vector3(x - 0.3f, 0.9f, zc), mats.liquidAmber);
            Beaker(kit, mats, new Vector3(x + 0.25f, 0.9f, zc + 0.1f), mats.liquidGreen);
            LabBuilding.ColliderBox(props, $"FumeHood_{i}", new Vector3(x, 1.3f, zc), new Vector3(w, 2.6f, d));
        }

        static void WallCounter(Transform props, LabMeshKit kit, LabMaterials mats, string name, float x, float z0, float z1,
            bool sinks, bool instruments)
        {
            if (z1 - z0 < 1f) return;
            float zc = (z0 + z1) * 0.5f, len = z1 - z0;
            const float depth = 0.72f;
            kit.Box(mats.cabinet, new Vector3(x, 0.42f, zc), new Vector3(depth - 0.04f, 0.84f, len));
            float face = x + (x < 0f ? 1f : -1f) * (depth * 0.5f - 0.01f);
            for (float z = z0 + 0.4f; z < z1 - 0.3f; z += 0.65f)
                kit.Box(mats.cabinetDoor, new Vector3(face, 0.47f, z), new Vector3(0.01f, 0.64f, 0.58f));
            kit.Box(mats.benchTop, new Vector3(x, 0.87f, zc), new Vector3(depth, 0.06f, len));
            LabBuilding.ColliderBox(props, name, new Vector3(x, 0.45f, zc), new Vector3(depth, 0.9f, len));
            float wallSide = x < 0f ? -1f : 1f;
            if (sinks)
            {
                for (float z = z0 + 1.5f; z < z1 - 0.5f; z += 4f)
                {
                    kit.Box(mats.hoodInside, new Vector3(x, 0.905f, z), new Vector3(0.45f, 0.02f, 0.6f));
                    kit.Cylinder(mats.shelfMetal, new Vector3(x + wallSide * 0.28f, 0.9f, z), 0.025f, 0.025f, 0.35f, 6);
                    kit.Box(mats.shelfMetal, new Vector3(x + wallSide * 0.17f, 1.23f, z), new Vector3(0.22f, 0.03f, 0.03f));
                }
                // Reagent shelf on the wall above.
                kit.Box(mats.wood, new Vector3(x + wallSide * 0.2f, 1.6f, zc), new Vector3(0.3f, 0.03f, len));
                Bottles(kit, mats, new Vector3(x + wallSide * 0.2f, 1.615f, z0 + 0.3f), len - 0.6f, 0);
            }
            if (instruments)
            {
                for (float z = z0 + 0.8f, k = 0; z < z1 - 0.6f; z += 2.2f, k++)
                {
                    if (k % 2 == 0)
                    {
                        // HPLC-style stack: white modules with a blue side.
                        for (int m = 0; m < 4; m++)
                            kit.Box(m % 2 == 0 ? mats.instrumentWhite : mats.instrumentBlue, new Vector3(x + wallSide * 0.05f, 0.98f + m * 0.2f, z),
                                new Vector3(0.5f, 0.19f, 0.42f));
                        kit.Box(mats.screen, new Vector3(x - wallSide * 0.21f, 1.25f, z), new Vector3(0.01f, 0.14f, 0.2f));
                    }
                    else
                    {
                        kit.Box(mats.screen, new Vector3(x + wallSide * 0.1f, 1.18f, z), new Vector3(0.04f, 0.34f, 0.55f));
                        kit.Box(mats.metal, new Vector3(x + wallSide * 0.12f, 0.95f, z), new Vector3(0.12f, 0.1f, 0.12f));
                        kit.Box(mats.instrumentWhite, new Vector3(x - wallSide * 0.05f, 0.93f, z + 0.6f), new Vector3(0.3f, 0.06f, 0.32f));
                        kit.Box(mats.glassClear, new Vector3(x - wallSide * 0.05f, 1.02f, z + 0.6f), new Vector3(0.22f, 0.12f, 0.22f));
                    }
                }
            }
        }

        static void ReagentCabinet(LabMeshKit kit, LabMaterials mats, float x, float z)
        {
            kit.Box(mats.cabinet, new Vector3(x, 1.05f, z), new Vector3(0.5f, 2.1f, 1f));
            float face = x + 0.255f;
            kit.Box(mats.hoodInside, new Vector3(face, 1.3f, z), new Vector3(0.01f, 1.4f, 0.9f));
            for (int s = 0; s < 3; s++)
            {
                float y = 0.75f + s * 0.45f;
                kit.Box(mats.shelfMetal, new Vector3(x + 0.18f, y, z), new Vector3(0.14f, 0.02f, 0.88f));
                Bottles(kit, mats, new Vector3(x + 0.2f, y + 0.01f, z - 0.38f), 0.76f, s + Mathf.RoundToInt(z * 3f));
            }
            kit.Box(mats.glassClear, new Vector3(face + 0.01f, 1.3f, z), new Vector3(0.01f, 1.4f, 0.92f));
            kit.Box(mats.metal, new Vector3(face + 0.02f, 1.2f, z), new Vector3(0.02f, 0.2f, 0.02f));
        }

        static void Bench(LabMeshKit kit, LabMaterials mats, float x, float z, int seed)
        {
            float hw = BenchWidth * 0.5f, hl = BenchLength * 0.5f;
            kit.Box(mats.rubber, new Vector3(x, 0.05f, z), new Vector3(BenchWidth - 0.16f, 0.1f, BenchLength - 0.1f));
            kit.Box(mats.cabinet, new Vector3(x, 0.47f, z), new Vector3(BenchWidth - 0.06f, 0.75f, BenchLength - 0.04f));
            foreach (float s in new[] { -1f, 1f })
                for (float dz = -hl + 0.45f; dz < hl - 0.3f; dz += 0.62f)
                    kit.Box(mats.cabinetDoor, new Vector3(x + s * (hw - 0.025f), 0.47f, z + dz), new Vector3(0.01f, 0.62f, 0.56f));
            kit.Box(mats.benchTop, new Vector3(x, BenchHeight - 0.03f, z), new Vector3(BenchWidth + 0.04f, 0.06f, BenchLength + 0.04f));
            // Central reagent shelf: posts and two wooden shelves full of bottles.
            foreach (float dz in new[] { -hl + 0.2f, 0f, hl - 0.2f })
                kit.Box(mats.shelfMetal, new Vector3(x, BenchHeight + 0.55f, z + dz), new Vector3(0.05f, 1.1f, 0.05f));
            foreach (float y in new[] { 1.3f, 1.75f })
            {
                kit.Box(mats.wood, new Vector3(x, y, z), new Vector3(0.34f, 0.03f, BenchLength - 0.3f));
                Bottles(kit, mats, new Vector3(x, y + 0.015f, z - hl + 0.3f), BenchLength - 0.6f, seed * 7 + (int)(y * 10f));
            }
            // Sink at the front end.
            float sz = z + hl - 0.45f;
            kit.Box(mats.hoodInside, new Vector3(x, BenchHeight + 0.005f, sz), new Vector3(0.5f, 0.02f, 0.4f));
            kit.Cylinder(mats.shelfMetal, new Vector3(x, BenchHeight, sz - 0.28f), 0.02f, 0.02f, 0.32f, 6);
            kit.Box(mats.shelfMetal, new Vector3(x, BenchHeight + 0.31f, sz - 0.18f), new Vector3(0.03f, 0.03f, 0.2f));
            // Glassware and notebooks at the work places on both sides.
            var liquids = new[] { mats.liquidGreen, mats.liquidRed, mats.liquidAmber };
            foreach (float s in new[] { -1f, 1f })
                for (int k = 0; k < 2; k++)
                {
                    float wz = z - hl + 1.2f + k * 2.0f;
                    float wx = x + s * (hw - 0.3f);
                    var liq = liquids[(seed + k + (s > 0 ? 1 : 0)) % 3];
                    Beaker(kit, mats, new Vector3(wx, BenchHeight, wz - 0.25f), liq);
                    Flask(kit, mats, new Vector3(wx - s * 0.12f, BenchHeight, wz + 0.15f), liquids[(seed + k + 2) % 3]);
                    // Test-tube rack.
                    kit.Box(mats.wood, new Vector3(wx, BenchHeight + 0.04f, wz + 0.55f), new Vector3(0.1f, 0.08f, 0.3f));
                    for (int t = 0; t < 4; t++)
                        kit.Cylinder(t % 2 == 0 ? liq : mats.glassClear, new Vector3(wx, BenchHeight + 0.02f, wz + 0.44f + t * 0.075f), 0.012f, 0.012f, 0.15f, 6);
                    kit.Box(mats.instrumentWhite, new Vector3(wx + s * 0.05f, BenchHeight + 0.01f, wz + 0.95f), new Vector3(0.22f, 0.02f, 0.3f));
                    // Stools.
                    float stx = x + s * (hw + 0.45f);
                    foreach (float oz in new[] { -0.9f, 0.9f })
                    {
                        var p = new Vector3(stx, 0f, wz + oz * 0.6f);
                        kit.Cylinder(mats.metal, p, 0.2f, 0.2f, 0.03f, 10);
                        kit.Cylinder(mats.shelfMetal, p, 0.03f, 0.03f, 0.6f, 6);
                        kit.Cylinder(mats.stoolSeat, p + Vector3.up * 0.6f, 0.18f, 0.18f, 0.06f, 12);
                    }
                }
        }

        static void Bottles(LabMeshKit kit, LabMaterials mats, Vector3 start, float length, int seed)
        {
            var bodies = new[] { mats.bottleBrown, mats.glassClear, mats.bottleBrown, mats.instrumentWhite };
            var liquids = new[] { mats.liquidGreen, mats.liquidRed, mats.liquidAmber };
            int n = Mathf.FloorToInt(length / 0.14f);
            for (int i = 0; i < n; i++)
            {
                int k = ((i * 5 + seed * 3) % 11 + 11) % 11; // never negative (seed can be)
                if (k == 3 || k == 8) continue; // gaps
                var p = start + new Vector3(0f, 0f, i * 0.14f + 0.07f);
                float hgt = 0.14f + (k % 3) * 0.03f;
                var body = bodies[k % bodies.Length];
                kit.Cylinder(body, p, 0.045f, 0.045f, hgt, 8);
                if (body == mats.glassClear)
                    kit.Cylinder(liquids[k % 3], p, 0.04f, 0.04f, hgt * 0.6f, 8);
                kit.Cylinder(k % 2 == 0 ? mats.rubber : mats.instrumentBlue, p + Vector3.up * hgt, 0.022f, 0.022f, 0.035f, 6);
            }
        }

        static void Beaker(LabMeshKit kit, LabMaterials mats, Vector3 p, Material liquid)
        {
            kit.Cylinder(liquid, p, 0.05f, 0.05f, 0.07f, 10);
            kit.Cylinder(mats.glassClear, p, 0.056f, 0.056f, 0.13f, 10, caps: false);
        }

        static void Flask(LabMeshKit kit, LabMaterials mats, Vector3 p, Material liquid)
        {
            kit.Cylinder(liquid, p, 0.075f, 0.045f, 0.06f, 10);
            kit.Cylinder(mats.glassClear, p, 0.08f, 0.022f, 0.15f, 10);
            kit.Cylinder(mats.glassClear, p + Vector3.up * 0.15f, 0.022f, 0.022f, 0.07f, 8);
        }

        /// <summary>Interior shots for LabBuilding.Preview.</summary>
        internal static void PreviewShots(Transform root)
        {
            Vector3 W(float x, float y, float z) => root.TransformPoint(new Vector3(x, y, z));
            PreviewKit.Shoot(W(9f, 2f, 9.5f), W(-4f, 0.9f, -12f), "lab_interior");
            PreviewKit.Shoot(W(-2.6f, 1.6f, 7.5f), W(-5.6f, 1f, 1.5f), "lab_bench");
            PreviewKit.Shoot(W(0f, 1.7f, -9f), W(0f, 1.3f, -18f), "lab_hoods");
            PreviewKit.Shoot(W(8f, 1.7f, 18f), W(-7.5f, 1.5f, 13f), "lab_lobby");
            PreviewKit.Shoot(W(5f, 1.6f, 34f), W(0f, 4f, 19.5f), "lab_entrance");
        }
    }
}
