using System.Collections.Generic;
using UnityEngine;

namespace CampusRx.Editor.Campus
{
    /// <summary>
    /// 体育馆 (OSM "体育馆", south of the teaching quarter): instead of the generic office extrusion, a sports hall —
    /// stone plinth, tall pale metal-panel walls, a ribbon of high clerestory glazing under the fascia, a shallow
    /// barrel roof across the short span with ribs, and a glazed entrance with a canopy and 「体育馆」 on the side
    /// facing the campus.
    /// </summary>
    internal static class GymnasiumBuilder
    {
        const float H = 11f, Rise = 3.2f;

        public static bool Build(Transform parent, string name, List<Vector2> fp, Vector2 faceToward, List<List<Vector2>> footprints)
        {
            if (fp == null || fp.Count < 3) return false;
            PolygonUtil.OrientedBox(fp, out var cen, out var axis, out var size);
            if (size.y > size.x) { axis = new Vector2(-axis.y, axis.x); size = new Vector2(size.y, size.x); }
            if (size.y < 12f) return false;
            float D = size.x * 0.94f, W = size.y * 0.94f; // local Z = long axis, X = short span
            var hall = new GameObject(name + "_Gymnasium").transform;
            hall.SetParent(parent, false);
            hall.position = new Vector3(cen.x, 0f, cen.y);
            hall.rotation = Quaternion.LookRotation(new Vector3(axis.x, 0f, axis.y));
            var wall = GreyboxKit.LoadOrCreateMaterial("M_Gym_Wall", new Color(0.84f, 0.85f, 0.86f));
            var panel = GreyboxKit.LoadOrCreateMaterial("M_Gym_Panel", new Color(0.72f, 0.74f, 0.77f));
            var stone = GreyboxKit.LoadOrCreateMaterial("M_Gym_Plinth", new Color(0.55f, 0.54f, 0.52f));
            var glass = GreyboxKit.LoadOrCreateMaterial("M_Shop_Glass", new Color(0.62f, 0.76f, 0.82f));
            var frame = GreyboxKit.LoadOrCreateMaterial("M_Gym_Frame", new Color(0.25f, 0.28f, 0.32f));
            var roof = GreyboxKit.LoadOrCreateMaterial("M_Gym_Roof", new Color(0.62f, 0.66f, 0.70f));
            var accent = GreyboxKit.LoadOrCreateMaterial("M_Gym_Accent", new Color(0.72f, 0.16f, 0.14f));
            float hx = W * 0.5f, hz = D * 0.5f, t = 0.35f;

            // Which side faces the campus: the entrance goes there.
            var toCampus = faceToward - cen;
            var right2 = new Vector2(axis.y, -axis.x);
            float dx = Vector2.Dot(toCampus, right2), dz = Vector2.Dot(toCampus, axis);
            bool onLongSide = Mathf.Abs(dx) * D >= Mathf.Abs(dz) * W * 0.6f;
            float sideSign = onLongSide ? Mathf.Sign(dx) : Mathf.Sign(dz);

            void Side(Vector3 centre, Vector3 along, float length, Vector3 outward)
            {
                var rot = Quaternion.LookRotation(along);
                GameObject B(string n, Vector3 c, Vector3 s, Material m, bool col = true)
                {
                    var g = GreyboxKit.LocalBlock(hall, n, c, s, m, col);
                    g.transform.localRotation = rot;
                    return g;
                }
                B("Plinth", centre + Vector3.up * 0.6f + outward * 0.05f, new Vector3(t + 0.1f, 1.2f, length), stone);
                B("Wall", centre + Vector3.up * 4.4f, new Vector3(t, 6.4f, length), wall);
                // Vertical panel joints every 3 m.
                for (float s = -length * 0.5f + 1.5f; s < length * 0.5f; s += 3f)
                    B("Panel_Joint", centre + along * s + Vector3.up * 4.4f + outward * (t * 0.5f + 0.02f), new Vector3(0.04f, 6.4f, 0.08f), panel, false);
                // Clerestory: glazing band with mullions.
                B("Clerestory", centre + Vector3.up * 8.6f, new Vector3(0.1f, 2.0f, length - 0.4f), glass);
                for (float s = -length * 0.5f + 1f; s < length * 0.5f; s += 2f)
                    B("Clerestory_Mullion", centre + along * s + Vector3.up * 8.6f + outward * 0.07f, new Vector3(0.1f, 2.0f, 0.12f), frame, false);
                B("Fascia", centre + Vector3.up * 10.3f + outward * 0.05f, new Vector3(t + 0.2f, 1.4f, length + 0.3f), wall);
                B("Fascia_Stripe", centre + Vector3.up * 9.8f + outward * (t * 0.5f + 0.16f), new Vector3(0.05f, 0.25f, length + 0.3f), accent, false);
            }
            Side(new Vector3(-hx, 0f, 0f), Vector3.forward, D, Vector3.left);
            Side(new Vector3(hx, 0f, 0f), Vector3.forward, D, Vector3.right);
            Side(new Vector3(0f, 0f, -hz), Vector3.right, W, Vector3.back);
            Side(new Vector3(0f, 0f, hz), Vector3.right, W, Vector3.forward);

            // Barrel roof across the short span (X), ribs every 4 m along Z, gable infill at both ends.
            const int Seg = 10;
            for (int i = 0; i < Seg; i++)
            {
                float a0 = Mathf.Lerp(-1f, 1f, i / (float)Seg), a1 = Mathf.Lerp(-1f, 1f, (i + 1) / (float)Seg);
                Vector2 p0 = new Vector2(a0 * (hx + 0.5f), H + Rise * (1f - a0 * a0)), p1 = new Vector2(a1 * (hx + 0.5f), H + Rise * (1f - a1 * a1));
                var mid = (p0 + p1) * 0.5f;
                float ang = Mathf.Atan2(p1.y - p0.y, p1.x - p0.x) * Mathf.Rad2Deg, len = Vector2.Distance(p0, p1) + 0.05f;
                GreyboxKit.LocalBlock(hall, "Roof", new Vector3(mid.x, mid.y, 0f), new Vector3(len, 0.22f, D + 0.8f), roof).transform.localRotation = Quaternion.Euler(0f, 0f, ang);
                for (float z = -hz + 2f; z < hz; z += 4f)
                    GreyboxKit.LocalBlock(hall, "Roof_Rib", new Vector3(mid.x, mid.y + 0.16f, z), new Vector3(len, 0.12f, 0.16f), frame, false).transform.localRotation = Quaternion.Euler(0f, 0f, ang);
                for (int s = -1; s <= 1; s += 2)
                    GreyboxKit.LocalBlock(hall, "Gable", new Vector3(mid.x, H + (mid.y - H) * 0.5f, s * hz), new Vector3(len, Mathf.Max(0.05f, mid.y - H), t), wall, false);
            }

            // Entrance: tall glass front between two red piers, canopy, doors, sign above, apron.
            Vector3 n3, a3; float halfSpan, faceDist;
            if (onLongSide) { n3 = Vector3.right * sideSign; a3 = Vector3.forward; halfSpan = hz; faceDist = hx; }
            else { n3 = Vector3.forward * sideSign; a3 = Vector3.right; halfSpan = hx; faceDist = hz; }
            var face = n3 * faceDist;
            var erot = Quaternion.LookRotation(a3);
            GameObject E(string n, Vector3 c, Vector3 s, Material m, bool col = true)
            {
                var g = GreyboxKit.LocalBlock(hall, n, c, s, m, col);
                g.transform.localRotation = erot;
                return g;
            }
            float ew = Mathf.Min(14f, halfSpan);
            E("Entrance_Glass", face + n3 * 0.22f + Vector3.up * 3.6f, new Vector3(0.1f, 5.6f, ew), glass, false);
            for (float s = -ew * 0.5f; s <= ew * 0.5f + 0.01f; s += ew / 7f)
                E("Entrance_Mullion", face + n3 * 0.28f + a3 * s + Vector3.up * 3.6f, new Vector3(0.1f, 5.6f, 0.14f), frame, false);
            foreach (float s in new[] { -1f, 1f })
                E("Entrance_Pier", face + n3 * 0.5f + a3 * (s * (ew * 0.5f + 0.5f)) + Vector3.up * 4.2f, new Vector3(1f, 8.4f, 1f), accent);
            E("Entrance_Canopy", face + n3 * 2.4f + Vector3.up * 4.2f, new Vector3(4.6f, 0.3f, ew + 2f), wall, false);
            E("Entrance_Doors", face + n3 * 0.3f + Vector3.up * 1.4f, new Vector3(0.08f, 2.8f, 6f), frame, false);
            E("Entrance_Steps", face + n3 * 2.2f + Vector3.up * 0.08f, new Vector3(4.4f, 0.16f, ew + 2f), stone, false);
            // Paved apron in front of the doors; its outline keeps lamps, trees and grass tufts off it.
            float apronDepth = 9f, apronHalf = ew * 0.5f + 2f;
            E("Entrance_Apron", face + n3 * (apronDepth * 0.5f) + Vector3.up * 0.02f, new Vector3(apronDepth, 0.04f, apronHalf * 2f),
                GreyboxKit.LoadOrCreateMaterial("M_Clinic_Path", new Color(0.62f, 0.61f, 0.58f))); // collider: grass raycasts only seed on "Ground"
            if (footprints != null)
            {
                var apron = new List<Vector2>();
                foreach (var (u, v) in new[] { (0f, -1f), (1f, -1f), (1f, 1f), (0f, 1f) })
                {
                    var w = hall.TransformPoint(face + n3 * (u * apronDepth) + a3 * (v * apronHalf));
                    apron.Add(new Vector2(w.x, w.z));
                }
                footprints.Add(apron);
            }
            float signYaw = Mathf.Atan2(n3.x, n3.z) * Mathf.Rad2Deg + 180f;
            CanteenExterior.Sign(hall, "Sign", "sports.gym.sign", face + n3 * 0.45f + Vector3.up * 7.4f, signYaw, 1.3f, new Color(0.72f, 0.16f, 0.14f), sans: true);
            Debug.Log($"[Campus Rx] Gymnasium {W:0} x {D:0} m at {cen}, entrance {(onLongSide ? "long" : "short")} side.");
            return true;
        }
    }
}
