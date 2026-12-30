using CampusRx.Interactions;
using UnityEngine;

namespace CampusRx.Editor.Campus
{
    /// <summary>
    /// Canteen dining hall after Reference/食堂内部.jpeg and 2食堂4.jpeg: serving windows with food trays along the
    /// back wall under a white header with window names and menu boards, rows of wooden tables with attached
    /// stools, a warm wood-slat ceiling with pendant lamps, and dark "tree" columns with ring lights.
    /// Building-local: +Z = door wall, origin = ground-floor centre. The gameplay "Counter" (CanteenCounter) is the
    /// middle window, straight back from the door along a clear central aisle; "OrderPoint" stands in front of it.
    /// </summary>
    internal static class CanteenInterior
    {
        public const string WindowRiceKey = "canteen.window_rice";
        public const string WindowNoodlesKey = "canteen.window_noodles";
        public const string WindowMalatangKey = "canteen.window_malatang";
        public const string WindowDumplingsKey = "canteen.window_dumplings";
        public const string WindowHalalKey = "canteen.window_halal";
        public const string WindowStirfryKey = "canteen.window_stirfry";
        public const string WindowRoastKey = "canteen.window_roast";
        public const string WindowPorridgeKey = "canteen.window_porridge";
        public const string WindowDrinksKey = "canteen.window_drinks";

        const float WindowWidth = 5f;

        /// <summary>
        /// 食堂排队: a pool of students who line up down the central aisle from the order point at meal times
        /// (CanteenQueue moves them; tuning in Data/Interactions/CanteenQueueConfig.asset).
        /// </summary>
        static void BuildQueue(InteriorContext ctx, Transform props, CanteenCounter counter, Transform orderPoint)
        {
            var config = GreyboxKit.LoadOrCreate<CanteenQueueConfig>(GreyboxKit.Root + "/Data/Interactions/CanteenQueueConfig.asset");
            var root = new GameObject("Queue").transform;
            root.SetParent(props, false);
            root.localPosition = orderPoint.localPosition;
            root.localRotation = Quaternion.identity; // forward = +Z = towards the door, down the line
            var tail = new GameObject("QueueTail").transform;
            tail.SetParent(root, false);
            tail.localPosition = new Vector3(0f, 0f, config.spacing);
            var catalog = GreyboxKit.OutfitCatalog();
            var material = GreyboxKit.CharacterMaterial();
            var rng = new System.Random(ctx.spec.id.GetHashCode());
            int count = config.rushPeople + config.dailyVariance + 1;
            var students = new Transform[count];
            for (int i = 0; i < count; i++)
            {
                var go = new GameObject($"Queue_Student_{i}");
                go.transform.SetParent(root, false);
                go.transform.localPosition = new Vector3(0f, 0f, config.spacing * (i + 1));
                go.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                var rig = go.AddComponent<CampusRx.Characters.CharacterRig>();
                rig.Setup(catalog, material, catalog.Random(rng), true);
                go.AddComponent<CampusRx.Characters.CharacterAnimator>();
                students[i] = go.transform;
            }
            var queue = root.gameObject.AddComponent<CanteenQueue>();
            GreyboxKit.SetRef(queue, "interactionPoint", tail);
            queue.Configure(ctx.session, config, counter, root, tail, students);
            counter.SetQueue(queue);
            UnityEditor.EditorUtility.SetDirty(queue);
            UnityEditor.EditorUtility.SetDirty(counter);
        }

        public static void Build(InteriorContext ctx)
        {
            var props = ctx.props;
            float w = ctx.w, d = ctx.d, h = ctx.storeyHeight > 0f ? ctx.storeyHeight : 3.6f, t = ctx.wallThickness > 0f ? ctx.wallThickness : 0.3f;
            float ix = w * 0.5f - t, iz = d * 0.5f - t;   // inner half extents

            var wood = GreyboxKit.LoadOrCreateMaterial("M_Canteen_TableWood", new Color(0.78f, 0.60f, 0.42f));
            var metal = GreyboxKit.LoadOrCreateMaterial("M_Prop_Metal", new Color(0.25f, 0.27f, 0.28f));
            var steel = GreyboxKit.LoadOrCreateMaterial("M_Canteen_Steel", new Color(0.74f, 0.76f, 0.77f));
            var counterFront = GreyboxKit.LoadOrCreateMaterial("M_Canteen_CounterFront", new Color(0.62f, 0.45f, 0.30f));
            var header = GreyboxKit.LoadOrCreateMaterial("M_Canteen_Header", new Color(0.95f, 0.95f, 0.93f));
            var green = GreyboxKit.LoadOrCreateMaterial("M_Canteen_Green", new Color(0.55f, 0.74f, 0.36f));
            var board = GreyboxKit.LoadOrCreateMaterial("M_Canteen_MenuBoard", new Color(0.18f, 0.20f, 0.21f));
            var ceiling = GreyboxKit.LoadOrCreateMaterial("M_Canteen_Ceiling", new Color(0.30f, 0.27f, 0.24f));
            var slat = GreyboxKit.LoadOrCreateMaterial("M_Canteen_CeilingWood", new Color(0.66f, 0.46f, 0.28f));
            var trunk = GreyboxKit.LoadOrCreateMaterial("M_Canteen_TreeColumn", new Color(0.33f, 0.24f, 0.18f));
            var glow = Emissive("M_Canteen_LampGlow", new Color(1f, 0.93f, 0.78f), 1.6f);
            var windowGlow = Emissive("M_Canteen_WindowGlow", new Color(0.78f, 0.88f, 0.94f), 0.5f);
            var stoolMats = new[]
            {
                GreyboxKit.LoadOrCreateMaterial("M_Canteen_StoolOrange", new Color(0.90f, 0.60f, 0.24f)),
                GreyboxKit.LoadOrCreateMaterial("M_Canteen_StoolWhite", new Color(0.93f, 0.93f, 0.91f)),
                GreyboxKit.LoadOrCreateMaterial("M_Canteen_StoolYellow", new Color(0.95f, 0.79f, 0.30f)),
            };
            var food = new[]
            {
                GreyboxKit.LoadOrCreateMaterial("M_Canteen_Food_Braised", new Color(0.55f, 0.27f, 0.15f)),
                GreyboxKit.LoadOrCreateMaterial("M_Canteen_Food_Greens", new Color(0.36f, 0.58f, 0.25f)),
                GreyboxKit.LoadOrCreateMaterial("M_Canteen_Food_Egg", new Color(0.96f, 0.80f, 0.30f)),
                GreyboxKit.LoadOrCreateMaterial("M_Canteen_Food_Rice", new Color(0.97f, 0.96f, 0.92f)),
                GreyboxKit.LoadOrCreateMaterial("M_Canteen_Food_Chili", new Color(0.80f, 0.25f, 0.14f)),
                GreyboxKit.LoadOrCreateMaterial("M_Canteen_Food_Tofu", new Color(0.93f, 0.86f, 0.66f)),
            };

            // Floor, ceiling.
            Block(props, "Floor_Tiles", new Vector3(0f, 0.025f, 0f), new Vector3(ix * 2f, 0.02f, iz * 2f), CanteenTextures.FloorTile(new Vector2(ix * 2f, iz * 2f)));
            Block(props, "Ceiling", new Vector3(0f, h - 0.04f, 0f), new Vector3(ix * 2f, 0.06f, iz * 2f), ceiling);
            for (float z = -iz + 0.3f; z < iz; z += 0.6f)
                Block(props, "Ceiling_Slat", new Vector3(0f, h - 0.2f, z), new Vector3(ix * 2f, 0.22f, 0.12f), slat);

            // --- Serving line along the back wall ---
            float counterZ = -d * 0.5f + 2.5f, counterDepth = 1f, counterH = 1f;
            float frontZ = counterZ + counterDepth * 0.5f;
            var counter = GreyboxKit.LocalBlock(props, "Counter", new Vector3(0f, counterH * 0.5f, counterZ), new Vector3(WindowWidth - 0.4f, counterH, counterDepth), counterFront);
            var point = new GameObject("OrderPoint").transform;
            point.SetParent(props, false);
            point.localPosition = new Vector3(0f, 0f, -d * 0.5f + 3.4f);
            var component = counter.AddComponent<CanteenCounter>();
            GreyboxKit.SetRef(component, "balance", ctx.balance);
            GreyboxKit.SetRef(component, "interactionPoint", point);
            CampusStage2Content.SetString(component, "canteenId", ctx.spec.id);
            BuildQueue(ctx, props, component, point);
            float sideL = WindowWidth * 0.5f - 0.2f;
            Block(props, "ServingLine_L", new Vector3(-(ix + sideL) * 0.5f, counterH * 0.5f, counterZ), new Vector3(ix - sideL, counterH, counterDepth), counterFront, true);
            Block(props, "ServingLine_R", new Vector3((ix + sideL) * 0.5f, counterH * 0.5f, counterZ), new Vector3(ix - sideL, counterH, counterDepth), counterFront, true);
            Block(props, "ServingLine_Top", new Vector3(0f, counterH + 0.02f, counterZ), new Vector3(ix * 2f, 0.04f, counterDepth + 0.1f), steel);
            Block(props, "Kitchen_Backsplash", new Vector3(0f, 1.3f, -iz + 0.03f), new Vector3(ix * 2f, 2.6f, 0.04f), steel);
            Block(props, "Kitchen_Bench", new Vector3(0f, 0.45f, -iz + 0.4f), new Vector3(ix * 2f, 0.9f, 0.7f), steel);

            // Header over the windows: green band with window names, dark menu boards below.
            float headerZ = counterZ - 0.3f;
            Block(props, "Header", new Vector3(0f, (2.45f + h) * 0.5f, headerZ), new Vector3(ix * 2f, h - 2.45f, 0.3f), header);
            Block(props, "Header_Stripe", new Vector3(0f, 2.5f, headerZ + 0.16f), new Vector3(ix * 2f, 0.08f, 0.02f), green);
            string[] names = { WindowDrinksKey, WindowPorridgeKey, WindowDumplingsKey, WindowNoodlesKey, WindowRiceKey, WindowMalatangKey, WindowStirfryKey, WindowRoastKey, WindowHalalKey };
            int half = names.Length / 2;
            for (int i = 0; i < names.Length; i++)
            {
                float x = (i - half) * WindowWidth;
                if (Mathf.Abs(x) + WindowWidth * 0.5f > ix + 0.5f) continue;
                Block(props, $"Window_{i}_Plate", new Vector3(x, 3.1f, headerZ + 0.16f), new Vector3(WindowWidth - 1.2f, 0.5f, 0.02f), green);
                CanteenExterior.Sign(props, $"Window_{i}_Name", names[i], new Vector3(x, 3.1f, headerZ + 0.18f), 180f, 0.36f, Color.white, sans: true);
                Block(props, $"Window_{i}_Menu", new Vector3(x, 2.7f, headerZ + 0.16f), new Vector3(WindowWidth - 1.4f, 0.32f, 0.02f), board);
                for (int k = 0; k < 4; k++)
                    Block(props, $"Window_{i}_MenuPic", new Vector3(x - 1.35f + k * 0.9f, 2.7f, headerZ + 0.175f), new Vector3(0.7f, 0.22f, 0.01f), food[(i + k) % food.Length]);
                // Food trays: two rows of four steel pans on the counter.
                for (int r = 0; r < 2; r++)
                    for (int k = 0; k < 4; k++)
                        Block(props, $"Window_{i}_Tray", new Vector3(x - 1.5f + k * 1.0f, counterH + 0.06f, counterZ - 0.2f + r * 0.38f),
                            new Vector3(0.8f, 0.06f, 0.32f), food[(i * 3 + r * 4 + k) % food.Length]);
                // Sneeze guard and window divider.
                Block(props, $"Window_{i}_Guard", new Vector3(x, counterH + 0.3f, frontZ - 0.04f), new Vector3(WindowWidth - 0.8f, 0.04f, 0.5f), windowGlow);
                Block(props, $"Window_{i}_Divider", new Vector3(x + WindowWidth * 0.5f, (counterH + 2.45f) * 0.5f, counterZ - 0.1f), new Vector3(0.08f, 2.45f - counterH, 0.8f), steel);
                if (i % 2 == 0)
                    GreyboxKit.PlaceCharacter(props, $"Canteen_Staff_{i}", new Vector3(x + 0.3f, 0f, counterZ - 1.1f), 0f, "dorm_auntie");
            }

            // --- Tables with attached stools, rows either side of the central aisle ---
            // A side door (第一食堂's east door) keeps a clear lane in from that wall.
            int sideDoor = ctx.spec != null ? ctx.spec.sideDoor : 0;
            float sideZ = CampusGreyboxBuilder.SideDoorZ(d);
            bool InSideLane(Vector3 p, float halfWidth) => sideDoor != 0 && Mathf.Sign(p.x) == sideDoor
                                                          && Mathf.Abs(p.z - sideZ) < halfWidth && Mathf.Abs(p.x) > ix - 7f;
            float[] treeX = { -11.5f, 11.5f };
            float treeZ = 1.5f;
            int n = 0;
            for (float z = frontZ + 2.4f; z < iz - 1.6f; z += 2.7f)
                for (float x = 3.6f; x < ix - 1.0f; x += 3.1f)
                    foreach (float sx in new[] { -1f, 1f })
                    {
                        var c = new Vector3(sx * x, 0f, z);
                        bool nearTree = false;
                        foreach (float tx in treeX) if (Mathf.Abs(c.x - tx) < 2.2f && Mathf.Abs(c.z - treeZ) < 2.0f) nearTree = true;
                        if (nearTree || InSideLane(c, 2.6f)) continue;
                        Table(props, $"Table_{n}", c, wood, metal, stoolMats[n % stoolMats.Length]);
                        n++;
                    }

            // --- Tree columns with ring lights (2食堂4) ---
            foreach (float tx in treeX)
            {
                if (Mathf.Abs(tx) > ix - 3f) continue;
                var c = new Vector3(tx, 0f, treeZ);
                Block(props, "TreeColumn_Trunk", c + Vector3.up * h * 0.5f, new Vector3(0.8f, h, 0.8f), trunk, true);
                Block(props, "TreeColumn_Flare1", c + Vector3.up * (h - 0.75f), new Vector3(1.3f, 0.3f, 1.3f), trunk);
                Block(props, "TreeColumn_Flare2", c + Vector3.up * (h - 0.5f), new Vector3(2.2f, 0.25f, 2.2f), trunk);
                Block(props, "TreeColumn_Flare3", c + Vector3.up * (h - 0.3f), new Vector3(3.4f, 0.2f, 3.4f), trunk);
                for (int k = 0; k < 16; k++)
                {
                    float a = k * Mathf.PI * 2f / 16f;
                    var seg = Block(props, "TreeColumn_Ring", c + new Vector3(Mathf.Cos(a) * 2.4f, h - 0.6f, Mathf.Sin(a) * 2.4f), new Vector3(0.96f, 0.08f, 0.14f), glow);
                    seg.transform.localRotation = Quaternion.Euler(0f, -a * Mathf.Rad2Deg + 90f, 0f);
                }
            }

            // Pendant lamps over the table rows.
            for (float z = frontZ + 2.4f; z < iz - 1.6f; z += 2.7f)
                for (float x = -ix + 2.5f; x < ix - 1f; x += 6.2f)
                {
                    if (Mathf.Abs(x) < 1.5f) continue;
                    Block(props, "Pendant_Cord", new Vector3(x, h - 0.5f, z), new Vector3(0.02f, 0.6f, 0.02f), metal);
                    Block(props, "Pendant_Shade", new Vector3(x, h - 0.85f, z), new Vector3(0.4f, 0.14f, 0.4f), glow);
                }

            // Windows on the inside of the side and front walls; green plant panels between.
            foreach (float sx in new[] { -1f, 1f })
                for (float z = -iz + 4f; z < iz - 1.5f; z += 3.2f)
                {
                    if (!InSideLane(new Vector3(sx * ix, 0f, z), 2.6f))
                        Block(props, "Wall_Window", new Vector3(sx * (ix - 0.02f), 1.9f, z), new Vector3(0.03f, 1.9f, 2.4f), windowGlow);
                    if (!InSideLane(new Vector3(sx * ix, 0f, z + 1.6f), 1.9f))
                        Block(props, "Wall_Plants", new Vector3(sx * (ix - 0.03f), 1.0f, z + 1.6f), new Vector3(0.05f, 1.6f, 0.7f), green);
                }
            for (float x = 3.2f; x < ix - 1f; x += 3.2f)
                foreach (float sx in new[] { -1f, 1f })
                    Block(props, "Front_Window", new Vector3(sx * x, 1.6f, iz - 0.02f), new Vector3(2.6f, 2.2f, 0.03f), windowGlow);

            // A few soft fill lights (the default building light sits in the middle).
            foreach (float lx in new[] { -ix * 0.55f, ix * 0.55f })
                foreach (float lz in new[] { -iz * 0.45f, iz * 0.45f })
                {
                    var go = new GameObject("Hall_Light");
                    go.transform.SetParent(props, false);
                    go.transform.localPosition = new Vector3(lx, h - 0.7f, lz);
                    var l = go.AddComponent<Light>();
                    l.type = LightType.Point;
                    l.range = 14f;
                    l.intensity = 3f;
                    l.color = new Color(1f, 0.93f, 0.82f);
                    l.shadows = LightShadows.None;
                }
        }

        /// <summary>Four-seat canteen table: wooden top on a metal frame, round stools attached on cross bars.</summary>
        static void Table(Transform props, string name, Vector3 c, Material wood, Material metal, Material stool)
        {
            var top = Block(props, name, c + new Vector3(0f, 0.74f, 0f), new Vector3(1.3f, 0.04f, 0.75f), wood, true);
            var box = top.GetComponent<BoxCollider>();
            box.center = new Vector3(0f, -8f, 0f);      // collider spans the whole table height (top is 0.04 tall)
            box.size = new Vector3(1f, 18.5f, 1f);
            foreach (float x in new[] { -0.45f, 0.45f })
            {
                Block(props, $"{name}_Leg", c + new Vector3(x, 0.38f, 0f), new Vector3(0.05f, 0.72f, 0.05f), metal);
                Block(props, $"{name}_Bar", c + new Vector3(x, 0.12f, 0f), new Vector3(0.05f, 0.04f, 1.3f), metal);
                foreach (float z in new[] { -0.62f, 0.62f })
                {
                    Block(props, $"{name}_StoolPost", c + new Vector3(x, 0.28f, z), new Vector3(0.04f, 0.32f, 0.04f), metal);
                    var seat = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    seat.name = $"{name}_Stool";
                    seat.transform.SetParent(props, false);
                    seat.transform.localPosition = c + new Vector3(x, 0.45f, z);
                    seat.transform.localScale = new Vector3(0.32f, 0.025f, 0.32f);
                    seat.GetComponent<Renderer>().sharedMaterial = stool;
                    Object.DestroyImmediate(seat.GetComponent<Collider>());
                    seat.isStatic = true;
                }
            }
        }

        static GameObject Block(Transform p, string name, Vector3 pos, Vector3 size, Material mat, bool collider = false) =>
            GreyboxKit.LocalBlock(p, name, pos, size, mat, collider);

        static Material Emissive(string name, Color color, float intensity)
        {
            var mat = GreyboxKit.LoadOrCreateMaterial(name, color);
            var e = color * intensity;
            if (!mat.IsKeywordEnabled("_EMISSION") || mat.GetColor("_EmissionColor") != e)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", e);
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                UnityEditor.EditorUtility.SetDirty(mat);
            }
            return mat;
        }
    }
}
