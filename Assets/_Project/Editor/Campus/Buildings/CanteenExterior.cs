using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace CampusRx.Editor.Campus
{
    /// <summary>
    /// Canteen exterior after Reference/2食堂2.jpeg and 2食堂5.jpeg: a three-storey block with a grey
    /// aluminium-and-glass curtain wall, a white end wall on the left, a dark grey brick stair tower on the right
    /// carrying the vertical name (第一食堂), a deep flat roof whose front cantilevers out as a white louvred
    /// pergola on slender round columns, and a glazed ground floor with red banners and an eave over the entrance.
    /// The default ground-floor walls stay (colliders, white inside the hall); the facade skins sit just outside them.
    /// </summary>
    internal static class CanteenExterior
    {
        public const string Sign1Key = "canteen.sign_1";
        public const string Sign2Key = "canteen.sign_2";
        public const string BannerKey = "canteen.banner";
        public const string BannerMenuKey = "canteen.banner_menu";
        public const string SideDoorKey = "canteen.side_door";

        const float Gap = 0.04f;      // facade skins sit this far outside the greybox walls
        const float TowerWidth = 5.0f, TowerOut = 0.8f, FinWidth = 1.4f, FinOut = 1.2f;
        const float PergolaDepth = 3.0f, ColumnZ = 2.7f;
        // 第二食堂 (2食堂5): a deep portico; the external stair climbs inside it, under the roof, beside the end wall.
        const float PergolaDepth2 = 7.6f, ColumnZ2 = 7.3f;
        const float GalleryDepth = 1.8f, StairRun = 6.4f, StairWidth = 1.6f;

        public static void Build(ExteriorContext ctx)
        {
            var root = ctx.root;
            float w = ctx.spec.size.x, d = ctx.spec.size.y, h = ctx.storeyHeight;
            float H = Mathf.Max(1, ctx.spec.floors) * h;
            float fz = d * 0.5f, lx = -w * 0.5f, rx = w * 0.5f;

            var white = GreyboxKit.LoadOrCreateMaterial("M_Canteen_Frame", new Color(0.93f, 0.93f, 0.91f));
            var column = GreyboxKit.LoadOrCreateMaterial("M_Canteen_Column", new Color(0.86f, 0.87f, 0.87f));
            var stone = GreyboxKit.LoadOrCreateMaterial("M_Canteen_Stone", new Color(0.82f, 0.81f, 0.78f));
            var dark = GreyboxKit.LoadOrCreateMaterial("M_Canteen_DarkFrame", new Color(0.24f, 0.26f, 0.28f));
            var banner = GreyboxKit.LoadOrCreateMaterial("M_Canteen_Banner", new Color(0.70f, 0.20f, 0.17f));
            var paving = GreyboxKit.LoadOrCreateMaterial("M_Canteen_Paving", new Color(0.70f, 0.68f, 0.64f));
            var innerWall = GreyboxKit.LoadOrCreateMaterial("M_Canteen_InnerWall", new Color(0.93f, 0.92f, 0.89f));
            var curtain = CanteenTextures.Curtain(h);
            var storefront = CanteenTextures.Storefront(h);
            var brick = CanteenTextures.Brick();

            // Greybox: keep colliders, hide the masses, ground-floor walls become the hall's white inner walls.
            bool enterable = root.Find("Wall_Back") != null;
            bool first = ctx.spec.id != "canteen_2";
            float pDepth = first ? PergolaDepth : PergolaDepth2, colZ = first ? ColumnZ : ColumnZ2;
            float finOut = first ? FinOut : PergolaDepth2 + 0.2f;   // 第二食堂's end wall runs out to the portico's front
            foreach (var n in new[] { "Upper_Floors", "Mass", "Roof" })
                if (root.Find(n) is Transform t && t.TryGetComponent<MeshRenderer>(out var r)) r.enabled = false;
            foreach (var n in new[] { "Wall_Back", "Wall_Left", "Wall_Right", "Wall_Front_L", "Wall_Front_R", "Door_Lintel",
                                     "Wall_Left_Back", "Wall_Left_Front", "Wall_Right_Back", "Wall_Right_Front", "SideDoor_Lintel" })
                if (root.Find(n) is Transform t && t.TryGetComponent<MeshRenderer>(out var r)) r.sharedMaterial = innerWall;

            float doorHalf = 1.5f, doorH = 2.8f;
            if (root.Find("Door_Lintel") is Transform lintel)
            {
                doorHalf = lintel.localScale.x * 0.5f;
                doorH = lintel.localPosition.y - lintel.localScale.y * 0.5f;
            }

            float bodyL = lx + FinWidth, bodyR = rx - TowerWidth;   // curtain wall between the fin and the tower

            // --- Facade skins (metre UVs) ---
            var ground = new Skin();
            if (enterable)
            {
                ground.Wall(2, fz + Gap, +1, bodyL, -doorHalf, 0f, h, 1.6f);
                ground.Wall(2, fz + Gap, +1, doorHalf, bodyR, 0f, h, 1.6f);
                ground.Wall(2, fz + Gap, +1, -doorHalf, doorHalf, doorH, h, 1.6f);
            }
            else ground.Wall(2, fz + Gap, +1, bodyL, bodyR, 0f, h, 1.6f);
            ground.Wall(2, -fz - Gap, -1, lx, bodyR, 0f, h, 0f);
            Emit(root, "Skin_GroundFloor", ground, storefront, ctx);

            var upper = new Skin();
            upper.Wall(2, fz + Gap, +1, bodyL, bodyR, h, H, 1.6f);
            upper.Wall(2, -fz - Gap, -1, lx, bodyR, h, H, 0f);
            Emit(root, "Skin_Upper", upper, curtain, ctx);

            // --- Stair tower (grey brick, right end, a little proud of the front) ---
            float towerTop = H + 1.8f, tz = fz + TowerOut;
            // A side door may sit in the tower's outer face (第一食堂's north door: the tower is the north end).
            var sideLintel = root.Find("SideDoor_Lintel");
            bool doorOnTower = sideLintel != null && sideLintel.localPosition.x * MX > 0f;
            float sdW = 0f, sdH = 0f, sdZ = 0f;
            if (sideLintel != null)
            {
                sdW = sideLintel.localScale.z;
                sdH = sideLintel.localPosition.y - sideLintel.localScale.y * 0.5f;
                sdZ = sideLintel.localPosition.z;
            }
            var tower = new Skin();
            tower.Wall(2, tz, +1, bodyR, rx + Gap, 0f, towerTop, 0f);
            tower.Wall(2, -fz - Gap, -1, bodyR, rx + Gap, 0f, towerTop, 0f);
            if (doorOnTower)
            {
                float a = sdZ - sdW * 0.5f, b = sdZ + sdW * 0.5f;
                tower.Wall(0, rx + Gap, +1, -fz - Gap, a, 0f, towerTop, 0f);
                tower.Wall(0, rx + Gap, +1, b, tz, 0f, towerTop, 0f);
                tower.Wall(0, rx + Gap, +1, a, b, sdH, towerTop, 0f);
                // Reveal: the opening runs through the wall thickness into the hall.
                tower.Wall(2, a, +1, rx - 0.3f, rx + Gap, 0f, sdH, 0f);
                tower.Wall(2, b, -1, rx - 0.3f, rx + Gap, 0f, sdH, 0f);
            }
            else tower.Wall(0, rx + Gap, +1, -fz - Gap, tz, 0f, towerTop, 0f);
            tower.Wall(0, bodyR, -1, fz, tz, 0f, towerTop, 0f);
            tower.Wall(0, bodyR, -1, -fz - Gap, fz, H, towerTop, 0f);
            tower.Top(bodyR, rx + Gap, -fz - Gap, tz, towerTop);
            var towerGo = Emit(root, "Stair_Tower", tower, brick, ctx);
            var towerCol = towerGo.AddComponent<BoxCollider>();
            towerCol.center = M(new Vector3(rx - TowerWidth * 0.5f, towerTop * 0.5f, fz + TowerOut * 0.5f));
            towerCol.size = new Vector3(TowerWidth, towerTop, TowerOut);
            float tcx = rx - TowerWidth * 0.5f + Gap * 0.5f;
            // Light stone bands at the floor lines and a coping on top, as in 2食堂2.
            foreach (float y in new[] { h, h * 2f, H })
                Block(root, "Tower_Band", new Vector3(tcx, y, (tz - fz - Gap) * 0.5f), new Vector3(TowerWidth + 0.16f, 0.22f, tz + fz + Gap + 0.16f), stone);
            Block(root, "Tower_Coping", new Vector3(tcx, towerTop + 0.1f, (tz - fz) * 0.5f), new Vector3(TowerWidth + 0.24f, 0.2f, tz + fz + 0.24f), stone);
            // Narrow stair windows on the outer side.
            Block(root, "Tower_StairWindow", new Vector3(rx + Gap + 0.02f, H * 0.5f + 1f, doorOnTower ? -fz + 2.2f : fz - 2.2f), new Vector3(0.04f, H - 2f, 0.9f), dark);
            if (doorOnTower) SideDoorDressing(root, rx + Gap, +1f, sdZ, sdW, sdH, white, dark, stone);
            // Vertical name in white characters on the tower front.
            string signKey = ctx.spec.id == "canteen_2" ? Sign2Key : Sign1Key;
            var nameSign = Sign(root, "Name_Sign", signKey, M(new Vector3(tcx, H * 0.5f + 1.6f, tz + 0.03f)), 180f, 1.1f,
                new Color(0.97f, 0.97f, 0.95f), sans: true);
            var signSo = new SerializedObject(nameSign.GetComponent<CampusRx.UI.WorldSign>());
            signSo.FindProperty("maxWidth").floatValue = TowerWidth - 1.2f; // "Canteen" must fit the brick tower
            signSo.ApplyModifiedPropertiesWithoutUndo();
            nameSign.SetActive(false); nameSign.SetActive(true); // re-run WorldSign.Refresh with the width limit

            // --- White end wall on the left (fin proud of the front, full side face) ---
            float finTop = H + 0.9f;
            Block(root, "EndWall_Front", new Vector3(lx + FinWidth * 0.5f, finTop * 0.5f, fz + finOut * 0.5f), new Vector3(FinWidth, finTop, finOut), white, collider: true);
            if (sideLintel != null && !doorOnTower)
            {
                // Side door (第一食堂's east door) through the end wall: two wall parts, a lintel, frame and canopy.
                float zc = sdZ;
                float zb = -d * 0.5f, zf2 = d * 0.5f + finOut, a = zc - sdW * 0.5f, b = zc + sdW * 0.5f;
                Block(root, "EndWall_Side_Back", new Vector3(lx, finTop * 0.5f, (zb + a) * 0.5f), new Vector3(0.14f, finTop, a - zb), white, collider: true);
                Block(root, "EndWall_Side_Front", new Vector3(lx, finTop * 0.5f, (b + zf2) * 0.5f), new Vector3(0.14f, finTop, zf2 - b), white, collider: true);
                Block(root, "EndWall_Side_Lintel", new Vector3(lx, (sdH + finTop) * 0.5f, zc), new Vector3(0.14f, finTop - sdH, sdW), white, collider: true);
                SideDoorDressing(root, lx, -1f, zc, sdW, sdH, white, dark, stone);
            }
            else
                Block(root, "EndWall_Side", new Vector3(lx, finTop * 0.5f, finOut * 0.5f), new Vector3(0.14f, finTop, d + finOut), white, collider: true);
            Block(root, "EndWall_Top", new Vector3(lx + FinWidth * 0.5f, finTop - 0.3f, 0f), new Vector3(FinWidth, 0.6f, d), white);

            // --- Roof slab + cantilevered louvre pergola on round columns ---
            Block(root, "Roof_Slab", new Vector3((lx + bodyR) * 0.5f, H + 0.3f, 0f), new Vector3(bodyR - lx, 0.6f, d + 0.3f), white, collider: true);
            Block(root, "Roof_Top", new Vector3((lx + bodyR) * 0.5f, H + 0.61f, -0.2f), new Vector3(bodyR - lx - 0.6f, 0.02f, d - 0.4f), ctx.roof);
            float stairR = first ? bodyL : bodyL + StairWidth + 0.5f;   // canteen_2: the stair inside the portico, by the end wall
            float pz = fz + pDepth * 0.5f;
            float pl = bodyL, pr = bodyR;
            if (!first)
            {
                Block(root, "Pergola_Edge", new Vector3((pl + pr) * 0.5f, H + 0.25f, fz + pDepth - 0.2f), new Vector3(pr - pl, 0.7f, 0.4f), white);
                Block(root, "Pergola_Back", new Vector3((pl + pr) * 0.5f, H + 0.4f, fz + 0.15f), new Vector3(pr - pl, 0.4f, 0.3f), white);
                for (float x = pl + 0.6f; x < pr - 0.3f; x += 1.2f)
                    Block(root, "Pergola_Louvre", new Vector3(x, H + 0.3f, pz), new Vector3(0.16f, 0.6f, pDepth - 0.2f), white);
            }
            var fascia = GreyboxKit.LoadOrCreateMaterial("M_Canteen_Fascia", new Color(0.46f, 0.48f, 0.51f));
            // Columns, evenly spaced, none in front of the door (or the vending machine beside it).
            float c0 = bodyL + 2.4f, c1 = bodyR - 1.6f;
            int count = Mathf.Max(2, Mathf.RoundToInt((c1 - c0) / 6.4f) + 1);
            for (int i = 0; i < count; i++)
            {
                float x = Mathf.Lerp(c0, c1, i / (float)(count - 1));
                if (Mathf.Abs(x) < 4.6f || first) continue;
                if (x < stairR + 0.6f) continue;
                if (!first)
                {
                    // 2食堂5: slender grey square columns running up into the deep roof fascia.
                    Block(root, "Column", new Vector3(x, (H + 1.2f) * 0.5f, fz + colZ), new Vector3(0.5f, H + 1.2f, 0.5f), fascia, collider: true);
                    Block(root, "Column_Base", new Vector3(x, 0.15f, fz + colZ), new Vector3(0.75f, 0.3f, 0.75f), stone);
                    continue;
                }
                var col = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                col.name = "Column";
                col.transform.SetParent(root, false);
                col.transform.localPosition = M(new Vector3(x, H * 0.5f, fz + colZ));
                col.transform.localScale = new Vector3(0.55f, H * 0.5f, 0.55f);
                col.GetComponent<Renderer>().sharedMaterial = column;
                col.isStatic = true;
                Block(root, "Column_Base", new Vector3(x, 0.15f, fz + colZ), new Vector3(0.8f, 0.3f, 0.8f), stone);
            }
            // Floor slabs reach out to the column line between floors (light ribs, as in 2食堂5).
            if (first) FirstCanteenGalleries(root, ctx, bodyL, bodyR, fz, h, H, white, dark, stone);
            else SecondCanteenRoofAndStair(root, ctx, lx, bodyL, bodyR, fz, h, H, pDepth, white, fascia, dark, stone);

            // --- Ground floor: eave over the shop front, red banners, entrance ---
            if (!first)
            {
                float e0 = stairR + 1.2f;
                Block(root, "Eave", new Vector3((e0 + bodyR) * 0.5f, h + 0.1f, fz + 0.9f), new Vector3(bodyR - e0, 0.3f, 1.8f), white);
                Block(root, "Eave_Soffit", new Vector3((e0 + bodyR) * 0.5f, h - 0.06f, fz + 0.9f), new Vector3(bodyR - e0, 0.02f, 1.76f), stone);
            }
            float bw = Mathf.Min(9f, (bodyR - bodyL) * 0.5f - 4f);
            if (!first) bw = Mathf.Min(bw, -stairR - 1.2f - doorHalf - 2.4f);   // keep the left banner clear of the stair
            if (bw > 3f)
            {
                float bx = (doorHalf + 2.4f + bw * 0.5f);
                Block(root, "Banner_L", new Vector3(-bx, doorH + 0.35f, fz + Gap + 0.04f), new Vector3(bw, 0.55f, 0.06f), banner);
                Block(root, "Banner_R", new Vector3(bx, doorH + 0.35f, fz + Gap + 0.04f), new Vector3(bw, 0.55f, 0.06f), banner);
                Sign(root, "Banner_L_Text", BannerKey, M(new Vector3(-bx, doorH + 0.35f, fz + Gap + 0.08f)), 180f, 0.34f, new Color(1f, 0.95f, 0.85f), sans: true);
                Sign(root, "Banner_R_Text", BannerMenuKey, M(new Vector3(bx, doorH + 0.35f, fz + Gap + 0.08f)), 180f, 0.34f, new Color(1f, 0.95f, 0.85f), sans: true);
            }
            // Door frame (dark aluminium) and the open glass leaves folded back against the jambs.
            float zf = fz + Gap + 0.03f;
            Block(root, "Door_Jamb_L", new Vector3(-doorHalf - 0.06f, doorH * 0.5f, zf), new Vector3(0.12f, doorH, 0.12f), dark);
            Block(root, "Door_Jamb_R", new Vector3(doorHalf + 0.06f, doorH * 0.5f, zf), new Vector3(0.12f, doorH, 0.12f), dark);
            Block(root, "Door_Head", new Vector3(0f, doorH + 0.06f, zf), new Vector3(doorHalf * 2f + 0.24f, 0.12f, 0.12f), dark);
            if (!enterable)
                Block(root, "Door_Closed", new Vector3(0f, doorH * 0.5f, fz + Gap + 0.01f), new Vector3(doorHalf * 2f, doorH, 0.02f), dark);
            Block(root, "Entrance_Paving", new Vector3((bodyL + bodyR) * 0.5f, 0.012f, fz + colZ * 0.5f + 0.3f), new Vector3(bodyR - bodyL, 0.02f, colZ + 1.2f), paving);
        }


        /// <summary>Frame, canopy, step and a small sign outside a side door; x = the wall's outer face (pre-mirror),
        /// outward = +1 / -1 along pre-mirror x.</summary>
        static void SideDoorDressing(Transform root, float x, float outward, float zc, float sdW, float sdH, Material white, Material dark, Material stone)
        {
            float o = outward;
            Block(root, "SideDoor_Jamb_B", new Vector3(x + o * 0.1f, sdH * 0.5f, zc - sdW * 0.5f - 0.06f), new Vector3(0.12f, sdH, 0.12f), dark);
            Block(root, "SideDoor_Jamb_F", new Vector3(x + o * 0.1f, sdH * 0.5f, zc + sdW * 0.5f + 0.06f), new Vector3(0.12f, sdH, 0.12f), dark);
            Block(root, "SideDoor_Head", new Vector3(x + o * 0.1f, sdH + 0.06f, zc), new Vector3(0.12f, 0.12f, sdW + 0.24f), dark);
            Block(root, "SideDoor_Canopy", new Vector3(x + o * 1.0f, sdH + 0.55f, zc), new Vector3(2.0f, 0.18f, sdW + 1.6f), white);
            Block(root, "SideDoor_Step", new Vector3(x + o * 1.0f, 0.04f, zc), new Vector3(2.0f, 0.08f, sdW + 1.6f), stone);
            // Readable from outside: facing local +X is yaw 270, local -X is yaw 90.
            Sign(root, "SideDoor_Sign", SideDoorKey, M(new Vector3(x + o * 2.11f, sdH + 0.55f, zc)), o * MX > 0f ? 270f : 90f, 0.32f,
                new Color(0.25f, 0.27f, 0.3f), sans: true);
        }

        /// <summary>第一食堂 (2食堂2): white concrete open galleries on the upper floors — slab edge, upstand,
        /// steel railing, a light strip under each slab — and a deep concrete beam grid on the roof edge.</summary>
        static void FirstCanteenGalleries(Transform root, ExteriorContext ctx, float bodyL, float bodyR, float fz, float h, float H,
            Material white, Material dark, Material stone)
        {
            var light = GreyboxKit.LoadOrCreateMaterial("M_Canteen_LightStrip", new Color(1f, 0.98f, 0.92f));
            float cx = (bodyL + bodyR) * 0.5f, len = bodyR - bodyL;
            for (int f = 1; f < Mathf.Max(2, Mathf.RoundToInt(H / h)); f++)
            {
                float y = h * f;
                Block(root, "Gallery_Slab", new Vector3(cx, y - 0.12f, fz + GalleryDepth * 0.5f), new Vector3(len, 0.32f, GalleryDepth), white);
                Block(root, "Gallery_Upstand", new Vector3(cx, y + 0.2f, fz + GalleryDepth - 0.1f), new Vector3(len, 0.4f, 0.2f), white);
                Block(root, "Gallery_Rail", new Vector3(cx, y + 1.08f, fz + GalleryDepth - 0.1f), new Vector3(len, 0.06f, 0.08f), dark);
                Block(root, "Gallery_Rail_Mid", new Vector3(cx, y + 0.7f, fz + GalleryDepth - 0.1f), new Vector3(len, 0.03f, 0.04f), dark);
                for (float x = bodyL + 0.1f; x <= bodyR; x += 0.14f)
                    Block(root, "Gallery_Baluster", new Vector3(x, y + 0.74f, fz + GalleryDepth - 0.1f), new Vector3(0.025f, 0.7f, 0.025f), dark);
                // Light strips on the slab soffit (as in the photo, a row of short tubes).
                for (float x = bodyL + 1.2f; x < bodyR - 1f; x += 2.6f)
                    Block(root, "Gallery_Light", new Vector3(x, y - 0.29f, fz + GalleryDepth * 0.6f), new Vector3(1.2f, 0.02f, 0.12f), light);
                // Cross walls every ~8 m make the bays read like the photo's deep frames.
                for (float x = bodyL + 0.15f; x < bodyR; x += Mathf.Max(6f, len / Mathf.Max(1, Mathf.RoundToInt(len / 8f))))
                    Block(root, "Gallery_Fin", new Vector3(x, y + h * 0.5f, fz + GalleryDepth * 0.5f), new Vector3(0.3f, h, GalleryDepth), white);
            }
            // Roof: deep concrete beams cantilevering past the galleries, cross beams between them.
            float roofZ = fz + GalleryDepth + 1.2f;
            Block(root, "Roof_BeamEdge", new Vector3(cx, H + 0.55f, roofZ - 0.2f), new Vector3(len, 1.1f, 0.4f), white);
            for (float x = bodyL + 0.2f; x < bodyR; x += 2.0f)
                Block(root, "Roof_Beam", new Vector3(x, H + 0.55f, (fz + roofZ) * 0.5f), new Vector3(0.3f, 1.1f, roofZ - fz), white);
            Block(root, "Roof_BeamCross", new Vector3(cx, H + 0.85f, fz + (roofZ - fz) * 0.5f), new Vector3(len, 0.5f, 0.3f), white);
            Block(root, "Ground_Plinth", new Vector3(cx, 0.08f, fz + 0.8f), new Vector3(len, 0.16f, 1.6f), stone);
        }

        /// <summary>第二食堂 (2食堂5): deep grey roof fascia carried by the columns, and an external stair with a
        /// teal canopy climbing along the front at the left end to the first-floor gallery.</summary>
        static void SecondCanteenRoofAndStair(Transform root, ExteriorContext ctx, float lx, float bodyL, float bodyR, float fz, float h, float H, float pDepth,
            Material white, Material fascia, Material dark, Material stone)
        {
            float cx = (bodyL + bodyR) * 0.5f, len = bodyR - bodyL;
            float edgeZ = fz + pDepth + 0.2f;
            // Deep fascia: front band, sloped top skin and returns at both ends.
            Block(root, "Fascia_Front", new Vector3(cx, H + 0.9f, edgeZ), new Vector3(len + 0.4f, 1.4f, 0.35f), fascia);
            var slope = Block(root, "Fascia_Slope", new Vector3(cx, H + 1.45f, (fz + edgeZ) * 0.5f), new Vector3(len + 0.4f, 0.12f, edgeZ - fz + 0.4f), fascia);
            slope.transform.localRotation = Quaternion.Euler(-6f, 0f, 0f);
            Block(root, "Fascia_End_L", new Vector3(bodyL - 0.1f, H + 0.9f, (fz + edgeZ) * 0.5f), new Vector3(0.3f, 1.4f, edgeZ - fz), fascia);
            Block(root, "Fascia_End_R", new Vector3(bodyR + 0.1f, H + 0.9f, (fz + edgeZ) * 0.5f), new Vector3(0.3f, 1.4f, edgeZ - fz), fascia);
            // Floor slab edges between floors (light ribs in the photo).
            for (int f = 1; f < Mathf.Max(2, Mathf.RoundToInt(H / h)); f++)
                Block(root, "Slab_Edge", new Vector3(cx, h * f, fz + 0.5f), new Vector3(len, 0.25f, 1.0f), white);

            // External stair inside the deep portico, against the white end wall and under the roof (2食堂5): the
            // foot at the portico's front edge (east for 第二食堂), climbing back (west) to the first-floor slab.
            var teal = GreyboxKit.LoadOrCreateMaterial("M_Canteen_StairCanopy", new Color(0.24f, 0.58f, 0.56f));
            int steps = Mathf.Max(8, Mathf.RoundToInt(h / 0.3f));
            float run = Mathf.Min(StairRun, pDepth - 1.4f), rise = h / steps, tread = run / steps;
            float xs = bodyL + 0.15f + StairWidth * 0.5f;          // just inside the end wall
            float z0 = fz + pDepth - 0.1f;                         // foot, at the portico's front edge
            float outer = xs + StairWidth * 0.5f;                  // open side, towards the entrance
            for (int i = 0; i < steps; i++)
                Block(root, "Stair_Step", new Vector3(xs, rise * (i + 0.5f), z0 - tread * (i + 0.5f)), new Vector3(StairWidth, rise * (i + 1), tread), stone, collider: true);
            float zl = z0 - run - 0.5f;
            Block(root, "Stair_Landing", new Vector3(xs, h - 0.1f, (zl + fz) * 0.5f + 0.25f), new Vector3(StairWidth, 0.2f, Mathf.Max(1f, zl - fz + 0.5f)), stone, collider: true);
            // Landing: rail on its open side, and a glass door into the first floor where it meets the facade.
            float landLen = Mathf.Max(1f, zl - fz + 0.5f), landZ = (zl + fz) * 0.5f + 0.25f;
            Block(root, "Stair_LandingRail", new Vector3(outer - 0.04f, h + 1.0f, landZ), new Vector3(0.06f, 0.06f, landLen), dark);
            Block(root, "Stair_LandingBalustrade", new Vector3(outer - 0.05f, h + 0.5f, landZ), new Vector3(0.03f, 0.9f, landLen), dark);
            Block(root, "Stair_LandingPost", new Vector3(outer - 0.04f, h + 0.5f, fz + 0.15f), new Vector3(0.06f, 1.0f, 0.06f), dark);
            Block(root, "Upper_DoorFrame", new Vector3(xs, h + 1.15f, fz + 0.06f), new Vector3(StairWidth * 0.8f, 2.3f, 0.1f), dark);
            Block(root, "Upper_DoorGlass", new Vector3(xs, h + 1.1f, fz + 0.12f), new Vector3(StairWidth * 0.8f - 0.16f, 2.14f, 0.03f),
                GreyboxKit.LoadOrCreateMaterial("M_Canteen_DoorGlass", new Color(0.32f, 0.42f, 0.46f)));
            Block(root, "Upper_DoorHandle", new Vector3(xs + 0.08f, h + 1.05f, fz + 0.16f), new Vector3(0.04f, 0.5f, 0.04f), white);
            // Railing on the open side, following the slope (Euler x > 0 lowers the +z end: the foot is at +z).
            float ang = Mathf.Atan2(h, run) * Mathf.Rad2Deg, diag = Mathf.Sqrt(h * h + run * run);
            float zm = z0 - run * 0.5f;
            var rail = Block(root, "Stair_Rail", new Vector3(outer - 0.04f, h * 0.5f + 1.0f, zm), new Vector3(0.06f, 0.06f, diag), dark);
            rail.transform.localRotation = Quaternion.Euler(ang, 0f, 0f);
            var glass = Block(root, "Stair_Balustrade", new Vector3(outer - 0.05f, h * 0.5f + 0.5f, zm), new Vector3(0.03f, 0.9f, diag), dark);
            glass.transform.localRotation = Quaternion.Euler(ang, 0f, 0f);
            // Teal canopy over the flight (it sits under the main roof, as in the photo).
            var roof = Block(root, "Stair_Canopy", new Vector3(xs, h * 0.5f + 2.5f, zm), new Vector3(StairWidth + 0.4f, 0.12f, diag + 0.4f), teal);
            roof.transform.localRotation = Quaternion.Euler(ang, 0f, 0f);
            for (int i = 0; i <= 2; i++)
            {
                float t = 0.1f + 0.4f * i;
                float pz = z0 - run * t, top = h * t + 2.4f;
                Block(root, "Stair_CanopyPost", new Vector3(outer + 0.1f, top * 0.5f, pz), new Vector3(0.1f, top, 0.1f), dark);
            }
        }

        // ------------------------------------------------------------------ helpers

        /// <summary>
        /// The layout below is written with the tower on local +X; both photos (2食堂2 / 2食堂5) show it on the right
        /// as you face the front, which is local -X, so every x is mirrored here (blocks, skins, signs, columns).
        /// </summary>
        const float MX = -1f;
        static Vector3 M(Vector3 p) => new Vector3(p.x * MX, p.y, p.z);

        static GameObject Block(Transform root, string name, Vector3 pos, Vector3 size, Material mat, bool collider = false) =>
            GreyboxKit.LocalBlock(root, name, M(pos), size, mat, collider);

        static GameObject Emit(Transform root, string name, Skin skin, Material mat, ExteriorContext ctx)
        {
            var mesh = skin.ToMesh($"Canteen_{name}_{ctx.spec.id}");
            ctx.meshes.Add(mesh);
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            go.isStatic = true;
            return go;
        }

        /// <summary>Localized 3D lettering (WorldSign). yaw 180 = readable from +Z.</summary>
        internal static GameObject Sign(Transform parent, string name, string key, Vector3 localPos, float yaw, float letterHeight, Color color, bool sans = false)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            go.AddComponent<TextMesh>();
            var ws = go.AddComponent<CampusRx.UI.WorldSign>();
            var so = new SerializedObject(ws);
            so.FindProperty("textKey").stringValue = key;
            so.FindProperty("letterHeight").floatValue = letterHeight;
            so.FindProperty("color").colorValue = color;
            so.FindProperty("shader").objectReferenceValue = Shader.Find("CampusRx/WorldText");
            if (sans)
            {
                var fonts = so.FindProperty("fontNames");
                var names = new[] { "PingFang SC", "Microsoft YaHei", "Noto Sans CJK SC", "Heiti SC", "STHeiti" };
                fonts.arraySize = names.Length;
                for (int i = 0; i < names.Length; i++) fonts.GetArrayElementAtIndex(i).stringValue = names[i];
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            return go;
        }

        /// <summary>Axis-aligned facade quads with metre UVs (u along the wall, v = height).</summary>
        sealed class Skin
        {
            readonly List<Vector3> verts = new List<Vector3>();
            readonly List<Vector3> normals = new List<Vector3>();
            readonly List<Vector2> uvs = new List<Vector2>();
            readonly List<int> tris = new List<int>();

            /// <param name="axis">2 = wall in a z plane (runs along x), 0 = wall in an x plane (runs along z).</param>
            /// <param name="sign">Which way the face points along that axis.</param>
            /// <param name="uOffset">Added to u, to line texture bays up with the door.</param>
            public void Wall(int axis, float plane, int sign, float a0, float a1, float y0, float y1, float uOffset)
            {
                if (a1 - a0 < 0.01f || y1 - y0 < 0.01f) return;
                Vector3 P(float a, float y) => axis == 2 ? new Vector3(a, y, plane) : new Vector3(plane, y, a);
                var n = axis == 2 ? new Vector3(0f, 0f, sign) : new Vector3(sign, 0f, 0f);
                // u increases to the viewer's right.
                bool flip = axis == 2 ? sign > 0 : sign < 0;
                float U(float a) => flip ? -(a + uOffset) : a + uOffset;
                Quad(P(a0, y0), P(a1, y0), P(a1, y1), P(a0, y1), n,
                    new Vector2(U(a0), y0), new Vector2(U(a1), y0), new Vector2(U(a1), y1), new Vector2(U(a0), y1));
            }

            public void Top(float x0, float x1, float z0, float z1, float y)
            {
                Quad(new Vector3(x0, y, z0), new Vector3(x1, y, z0), new Vector3(x1, y, z1), new Vector3(x0, y, z1), Vector3.up,
                    new Vector2(x0, z0), new Vector2(x1, z0), new Vector2(x1, z1), new Vector2(x0, z1));
            }

            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud)
            {
                a = M(a); b = M(b); c = M(c); d = M(d); n = M(n);   // mirrored like everything else (winding follows n below)
                int i = verts.Count;
                verts.Add(a); verts.Add(b); verts.Add(c); verts.Add(d);
                for (int k = 0; k < 4; k++) normals.Add(n);
                uvs.Add(ua); uvs.Add(ub); uvs.Add(uc); uvs.Add(ud);
                bool front = Vector3.Dot(Vector3.Cross(b - a, c - a), n) > 0f;
                if (front) tris.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
                else tris.AddRange(new[] { i, i + 2, i + 1, i, i + 3, i + 2 });
            }

            public Mesh ToMesh(string name)
            {
                var m = new Mesh { name = name };
                m.SetVertices(verts);
                m.SetNormals(normals);
                m.SetUVs(0, uvs);
                m.SetTriangles(tris, 0);
                m.RecalculateBounds();
                return m;
            }
        }
    }
}
