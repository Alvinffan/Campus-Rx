using System.Collections.Generic;
using System.Linq;
using CampusRx.Health;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CampusRx.Editor.Campus
{
    /// <summary>
    /// 校医院: an entrance on the south face of the real 综合门诊楼 (east of the second canteen, north-east of the dorm) —
    /// glass doors, canopy, red-cross sign, a 挂号 window with a <see cref="ClinicDesk"/> — plus the
    /// <see cref="SicknessService"/> and the bill view on Game Systems. Illnesses and bills are seeded into
    /// Data/Health/SicknessConfig.asset once (then edited in the Inspector).
    /// </summary>
    internal static class ClinicSetup
    {
        const string OsmName = "综合门诊楼";
        const string ConfigPath = GreyboxKit.Root + "/Data/Health/SicknessConfig.asset";

        /// <summary>The entrance geometry, built before the grass so no tufts grow through the step and path.</summary>
        public static Transform BuildEntrance(Transform env, OsmCampusData data, OsmCampusConfig config)
        {
            var b = data.buildings.FirstOrDefault(x => x.name == OsmName);
            if (b == null) { Debug.LogWarning($"[Campus Rx] Clinic: OSM building '{OsmName}' not found."); return null; }
            var fp = OsmCampusBuilder.ScaledFootprint(b, config);
            if (fp.Count < 3) return null;
            var (mid, normal, length) = SouthFace(fp);
            var root = new GameObject("Clinic_Entrance").transform;
            root.SetParent(env, false);
            var n3 = new Vector3(normal.x, 0f, normal.y);
            float ground = 0f;
            if (Physics.Raycast(new Vector3(mid.x, 0f, mid.y) + n3 * 3f + Vector3.up * 5f, Vector3.down, out var hit, 20f)) ground = hit.point.y;
            root.position = new Vector3(mid.x, ground, mid.y) + n3 * 0.02f;
            root.rotation = Quaternion.LookRotation(n3, Vector3.up);
            Geometry(root, Mathf.Min(length - 1f, 6f));
            Physics.SyncTransforms(); // the grass pass raycasts right after this: its rays must hit the step and path
            Debug.Log($"[Campus Rx] Clinic entrance on the south face of {OsmName} at {root.position} (facing {n3}).");
            return root;
        }

        public static void Build(Transform root, CampusGameplayBuilder.Result systems, InputActionAsset inputActions)
        {
            var sick = GreyboxKit.LoadOrCreate<SicknessConfig>(ConfigPath);
            Seed(sick);
            var hud = GreyboxKit.LoadOrCreate<CampusRx.UI.HudStyle>(GreyboxKit.Root + "/Data/UI/HudStyle.asset");
            var host = systems.systems;
            var service = host.GetComponent<SicknessService>() ?? host.AddComponent<SicknessService>();
            service.Configure(systems.session, sick, host.GetComponent<CampusRx.Core.SaveService>(),
                Object.FindAnyObjectByType<CampusRx.Weather.WeatherService>(), Object.FindAnyObjectByType<CampusRx.Phone.PhoneService>());
            EditorUtility.SetDirty(service);
            var leave = host.GetComponent<SickLeave>() ?? host.AddComponent<SickLeave>();
            leave.Configure(systems.session, Object.FindAnyObjectByType<CampusRx.Phone.PhoneService>(), host.GetComponent<CampusRx.Core.SaveService>());
            EditorUtility.SetDirty(leave);
            foreach (var target in new Object[] { Object.FindAnyObjectByType<CampusRx.Interactions.RollCallService>(),
                Object.FindAnyObjectByType<CampusRx.Exams.WeeklyTest>(), Object.FindAnyObjectByType<CampusRx.Events.MilitaryTraining>() })
                if (target != null) { GreyboxKit.SetRef(target, "sickLeave", leave); EditorUtility.SetDirty(target); }
            var view = host.GetComponent<ClinicBillView>() ?? host.AddComponent<ClinicBillView>();
            view.Configure(systems.session, hud, inputActions);
            EditorUtility.SetDirty(view);
            if (root == null) return;

            var desk = root.gameObject.AddComponent<ClinicDesk>();
            GreyboxKit.SetRef(desk, "balance", GreyboxKit.LoadOrCreate<CampusRx.Interactions.InteractionBalance>(GreyboxKit.Root + "/Data/Interactions/InteractionBalance.asset"));
            var point = new GameObject("Point").transform;
            point.SetParent(root, false);
            point.localPosition = new Vector3(1.55f, 0f, 1.1f);
            GreyboxKit.SetRef(desk, "interactionPoint", point);
            desk.ConfigureClinic(service, sick, view);
            GreyboxKit.SetRef(desk, "sickLeave", leave);
            EditorUtility.SetDirty(desk);
            MapPlaces.Add(systems, "clinic", root);
        }

        /// <summary>The footprint edge whose outward normal points most to the south (−Y), weighted by length.</summary>
        static (Vector2 mid, Vector2 normal, float length) SouthFace(List<Vector2> fp)
        {
            var c = Vector2.zero;
            foreach (var p in fp) c += p;
            c /= fp.Count;
            float best = -1f;
            (Vector2, Vector2, float) result = (fp[0], Vector2.down, 1f);
            for (int i = 0; i < fp.Count; i++)
            {
                Vector2 a = fp[i], e = fp[(i + 1) % fp.Count], m = (a + e) * 0.5f, d = e - a;
                float len = d.magnitude;
                if (len < 0.5f) continue;
                var n = new Vector2(d.y, -d.x) / len;
                if (Vector2.Dot(n, m - c) < 0f) n = -n;
                float score = len * Mathf.Max(0f, -n.y);
                if (score > best) { best = score; result = (m, n, len); }
            }
            return result;
        }

        static void Geometry(Transform root, float width)
        {
            var glass = GreyboxKit.LoadOrCreateMaterial("M_Clinic_Glass", new Color(0.22f, 0.36f, 0.45f));
            var frame = GreyboxKit.LoadOrCreateMaterial("M_Clinic_Frame", new Color(0.78f, 0.8f, 0.82f));
            var white = GreyboxKit.LoadOrCreateMaterial("M_Clinic_SignBoard", new Color(0.96f, 0.96f, 0.95f));
            var red = GreyboxKit.LoadOrCreateMaterial("M_Clinic_Red", new Color(0.82f, 0.12f, 0.14f));
            var stone = GreyboxKit.LoadOrCreateMaterial("M_Clinic_Step", new Color(0.7f, 0.69f, 0.66f));
            float w = Mathf.Max(4f, width);
            // Glass double doors in a light frame, flush with the facade.
            GreyboxKit.LocalBlock(root, "Doors", new Vector3(0f, 1.25f, 0.03f), new Vector3(2.6f, 2.5f, 0.06f), glass, collider: false);
            GreyboxKit.LocalBlock(root, "Door_Split", new Vector3(0f, 1.25f, 0.07f), new Vector3(0.05f, 2.5f, 0.02f), frame, collider: false);
            GreyboxKit.LocalBlock(root, "Door_Frame_L", new Vector3(-1.35f, 1.3f, 0.06f), new Vector3(0.12f, 2.6f, 0.1f), frame, collider: false);
            GreyboxKit.LocalBlock(root, "Door_Frame_R", new Vector3(1.35f, 1.3f, 0.06f), new Vector3(0.12f, 2.6f, 0.1f), frame, collider: false);
            GreyboxKit.LocalBlock(root, "Door_Frame_T", new Vector3(0f, 2.6f, 0.06f), new Vector3(2.82f, 0.12f, 0.1f), frame, collider: false);
            // Canopy on two posts, low step in front.
            GreyboxKit.LocalBlock(root, "Canopy", new Vector3(0f, 3.05f, 1.2f), new Vector3(w, 0.16f, 2.4f), frame);
            GreyboxKit.LocalBlock(root, "Post_L", new Vector3(-w * 0.5f + 0.25f, 1.5f, 2.2f), new Vector3(0.18f, 3.0f, 0.18f), frame);
            GreyboxKit.LocalBlock(root, "Post_R", new Vector3(w * 0.5f - 0.25f, 1.5f, 2.2f), new Vector3(0.18f, 3.0f, 0.18f), frame);
            GreyboxKit.LocalBlock(root, "Step", new Vector3(0f, 0.06f, 1.2f), new Vector3(w, 0.12f, 2.4f), stone);
            // Paved path from the step out to the road in front (the road draws over its far end).
            var paving = GreyboxKit.LoadOrCreateMaterial("M_Clinic_Path", new Color(0.62f, 0.61f, 0.58f));
            GreyboxKit.LocalBlock(root, "Path", new Vector3(0f, 0.02f, 2.4f + 6f), new Vector3(2.6f, 0.04f, 12f), paving);
            // Sign board on the canopy edge: red cross + 校医院.
            GreyboxKit.LocalBlock(root, "Sign_Board", new Vector3(0f, 3.5f, 2.38f), new Vector3(3.4f, 0.7f, 0.08f), white, collider: false);
            GreyboxKit.LocalBlock(root, "Cross_V", new Vector3(-1.25f, 3.5f, 2.43f), new Vector3(0.14f, 0.5f, 0.03f), red, collider: false);
            GreyboxKit.LocalBlock(root, "Cross_H", new Vector3(-1.25f, 3.5f, 2.43f), new Vector3(0.5f, 0.14f, 0.03f), red, collider: false);
            CanteenExterior.Sign(root, "Sign_Text", "place.clinic", new Vector3(0.25f, 3.5f, 2.45f), 180f, 0.36f, new Color(0.82f, 0.12f, 0.14f), sans: true);
            // 挂号 window board beside the door, where you press E.
            GreyboxKit.LocalBlock(root, "Window_Board", new Vector3(1.55f, 1.55f, 0.08f), new Vector3(0.9f, 0.5f, 0.05f), white, collider: false);
            CanteenExterior.Sign(root, "Window_Text", "health.sign_window", new Vector3(1.55f, 1.6f, 0.12f), 180f, 0.09f, new Color(0.15f, 0.3f, 0.4f), sans: true);
            CanteenExterior.Sign(root, "Hours_Text", "health.sign_hours", new Vector3(1.55f, 1.42f, 0.12f), 180f, 0.055f, new Color(0.3f, 0.32f, 0.35f), sans: true);
        }

        static void Seed(SicknessConfig c)
        {
            if (c.illnesses != null && c.illnesses.Length > 0)
            {
                // 病假条 (added later): a fever gets two days unless already changed in the Inspector.
                foreach (var ill in c.illnesses)
                    if (ill != null && ill.id == "fever" && ill.sickLeaveDays == 1) { ill.sickLeaveDays = 2; EditorUtility.SetDirty(c); }
                return;
            }
            ClinicBillItem I(string k, float p) => new ClinicBillItem("health.item." + k, p);
            c.illnesses = new[]
            {
                new Illness
                {
                    id = "cold", nameKey = "health.illness.cold", energyPerHour = -1.5f, moodPerHour = -0.8f, noSprint = true,
                    worsensTo = "fever", worsenAfterDays = 2, doctorKey = "health.doctor.cold",
                    bill = new[] { I("exam", 15f), I("ganmaoling", 28.6f), I("lianhua", 32.8f), I("vitc", 9.9f) },
                },
                new Illness
                {
                    id = "fever", nameKey = "health.illness.fever", energyPerHour = -3f, moodPerHour = -1.5f, noSprint = true,
                    doctorKey = "health.doctor.fever", sickLeaveDays = 2,
                    bill = new[] { I("exam", 15f), I("blood", 28f), I("crp", 35f), I("ibuprofen", 18.5f), I("cooling", 12.8f), I("infusion", 68f) },
                },
                new Illness
                {
                    id = "stomach", nameKey = "health.illness.stomach", energyPerHour = -2f, moodPerHour = -1f, noSprint = true,
                    selfHealDays = 2, doctorKey = "health.doctor.stomach",
                    bill = new[] { I("exam", 15f), I("smecta", 16.8f), I("ors", 8.5f), I("probiotic", 26f) },
                },
            };
            EditorUtility.SetDirty(c);
            AssetDatabase.SaveAssets();
        }
    }
}
