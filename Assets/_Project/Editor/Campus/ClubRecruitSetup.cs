using CampusRx.Core;
using CampusRx.Events;
using UnityEditor;
using UnityEngine;

namespace CampusRx.Editor.Campus
{
    /// <summary>
    /// 社团招新 · 百团大战: two facing rows of club tents on the square outside 二食堂 (white canopy, a valance in the
    /// club colour with its name, a table with flyers, a recruiter), an entrance banner and a few browsing students.
    /// The dressing (booths included) only shows during the fair.
    /// </summary>
    internal static class ClubRecruitSetup
    {
        const string ConfigPath = GreyboxKit.Root + "/Data/Events/ClubRecruitConfig.asset";

        public static void Build(Transform env, CampusGameplayBuilder.Result systems)
        {
            var config = GreyboxKit.LoadOrCreate<ClubRecruitConfig>(ConfigPath);
            CampusPlace canteen = null;
            foreach (var p in Object.FindObjectsByType<CampusPlace>(FindObjectsInactive.Include)) if (p.PlaceId == "canteen_2") canteen = p;
            if (canteen == null) { Debug.LogWarning("[Campus Rx] Club recruit: no canteen_2; 百团大战 not placed."); return; }
            var outDir = canteen.Entrance - canteen.Inside; outDir.y = 0f;
            outDir = outDir.sqrMagnitude > 0.01f ? outDir.normalized : Vector3.forward;
            var centre = Ground(canteen.Entrance + outDir * 11f);

            var root = new GameObject("ClubRecruit").transform;
            root.SetParent(env, false);
            root.SetPositionAndRotation(centre, Quaternion.LookRotation(outDir)); // local +Z away from the canteen, +X along the aisle
            var props = new GameObject("ClubRecruit_Props").transform;
            props.SetParent(root, false);

            var service = systems.systems.GetComponent<ClubRecruit>() ?? systems.systems.AddComponent<ClubRecruit>();
            var balance = GreyboxKit.LoadOrCreate<CampusRx.Interactions.InteractionBalance>(GreyboxKit.Root + "/Data/Interactions/InteractionBalance.asset");
            service.Configure(systems.session, config, Object.FindAnyObjectByType<CampusRx.Phone.PhoneService>(),
                systems.systems.GetComponent<SaveService>(), Object.FindAnyObjectByType<CampusRx.Exams.FinalExamService>(), balance, props.gameObject);
            EditorUtility.SetDirty(service);

            var canopy = GreyboxKit.LoadOrCreateMaterial("M_Recruit_Canopy", new Color(0.94f, 0.94f, 0.92f));
            var pole = GreyboxKit.LoadOrCreateMaterial("M_Recruit_Pole", new Color(0.55f, 0.56f, 0.58f));
            var table = GreyboxKit.LoadOrCreateMaterial("M_Recruit_Table", new Color(0.86f, 0.84f, 0.80f));
            var paper = GreyboxKit.LoadOrCreateMaterial("M_Recruit_Flyers", new Color(0.97f, 0.96f, 0.90f));
            var clubs = config.clubs;
            int perRow = Mathf.CeilToInt(clubs.Length / 2f);
            const float spacing = 3.4f, rowOffset = 3.2f;
            for (int i = 0; i < clubs.Length; i++)
            {
                var c = clubs[i];
                int row = i < perRow ? 0 : 1, k = i < perRow ? i : i - perRow;
                float x = (k - (perRow - 1) * 0.5f) * spacing;
                // Row 0 on the canteen side faces +Z (the aisle), row 1 faces -Z.
                var booth = new GameObject("Booth_" + c.id).transform;
                booth.SetParent(props, false);
                booth.localPosition = new Vector3(x, 0f, row == 0 ? -rowOffset : rowOffset);
                booth.localRotation = Quaternion.Euler(0f, row == 0 ? 0f : 180f, 0f);
                // Booth frame: +Z = towards the aisle.
                var colour = GreyboxKit.LoadOrCreateMaterial("M_Recruit_" + c.id, c.color);
                GreyboxKit.LocalBlock(booth, "Canopy", new Vector3(0f, 2.45f, -0.4f), new Vector3(2.8f, 0.08f, 2.4f), canopy, collider: false);
                GreyboxKit.LocalBlock(booth, "Valance", new Vector3(0f, 2.22f, 0.8f), new Vector3(2.8f, 0.42f, 0.04f), colour, collider: false);
                for (int q = 0; q < 4; q++)
                    GreyboxKit.LocalBlock(booth, "Pole", new Vector3(q % 2 == 0 ? -1.35f : 1.35f, 1.2f, q < 2 ? -1.55f : 0.75f), new Vector3(0.05f, 2.4f, 0.05f), pole, collider: false);
                GreyboxKit.LocalBlock(booth, "Table", new Vector3(0f, 0.38f, 0.2f), new Vector3(1.8f, 0.76f, 0.7f), table);
                GreyboxKit.LocalBlock(booth, "Tablecloth", new Vector3(0f, 0.45f, 0.56f), new Vector3(1.82f, 0.62f, 0.02f), colour, collider: false);
                for (int f = 0; f < 3; f++)
                    GreyboxKit.LocalBlock(booth, "Flyers", new Vector3(-0.55f + f * 0.55f, 0.78f + f % 2 * 0.02f, 0.25f), new Vector3(0.3f, 0.03f + f % 2 * 0.03f, 0.42f), f == 1 ? colour : paper, collider: false);
                // Roll-up banner beside the table.
                GreyboxKit.LocalBlock(booth, "Rollup", new Vector3(1.15f, 0.95f, 0.1f), new Vector3(0.62f, 1.9f, 0.03f), colour, collider: false);
                CanteenExterior.Sign(booth, "Name", "club." + c.id + ".name", new Vector3(0f, 2.22f, 0.83f), 180f, 0.26f, Color.white, sans: true);
                CanteenExterior.Sign(booth, "Slogan", "club." + c.id + ".slogan", new Vector3(1.15f, 1.35f, 0.13f), 180f, 0.09f, Color.white, sans: true);
                GreyboxKit.PlaceCharacter(booth, "Recruiter_" + c.id, new Vector3(-0.2f, 0f, -0.55f), 0f, c.recruiterPreset);

                var spot = new GameObject("RecruitBooth_" + c.id);
                spot.transform.SetParent(booth, false);
                spot.transform.localPosition = new Vector3(0f, 0.05f, 0.9f);
                var rb = spot.AddComponent<RecruitBooth>();
                rb.Configure(service, c.id);
                var point = new GameObject("Point").transform;
                point.SetParent(spot.transform, false);
                point.localPosition = new Vector3(0f, 0f, 0.5f);
                GreyboxKit.SetRef(rb, "interactionPoint", point);
                EditorUtility.SetDirty(rb);
            }

            // Entrance banner across the aisle's west end.
            float endX = (perRow * 0.5f) * spacing + 1.2f;
            var red = GreyboxKit.LoadOrCreateMaterial("M_Recruit_Banner", new Color(0.80f, 0.15f, 0.15f));
            GreyboxKit.LocalBlock(props, "Banner_PoleA", new Vector3(-endX, 1.6f, -1.6f), new Vector3(0.12f, 3.2f, 0.12f), pole);
            GreyboxKit.LocalBlock(props, "Banner_PoleB", new Vector3(-endX, 1.6f, 1.6f), new Vector3(0.12f, 3.2f, 0.12f), pole);
            GreyboxKit.LocalBlock(props, "Banner", new Vector3(-endX, 2.8f, 0f), new Vector3(0.04f, 0.6f, 3.3f), red, collider: false);
            CanteenExterior.Sign(props, "Banner_Text", "recruit.banner", new Vector3(-endX - 0.04f, 2.8f, 0f), 90f, 0.3f, new Color(1f, 0.9f, 0.55f), sans: true);
            CanteenExterior.Sign(props, "Banner_Text_Back", "recruit.banner", new Vector3(-endX + 0.04f, 2.8f, 0f), -90f, 0.3f, new Color(1f, 0.9f, 0.55f), sans: true);

            // Browsing students in the aisle.
            string[] crowd = { "student_sample", "visitor_a", "campus", "visitor_c", "street", "visitor_b", "lab" };
            var rng = new System.Random(91);
            for (int i = 0; i < 7; i++)
            {
                float x = -endX + 2f + (float)rng.NextDouble() * (endX * 2f - 4f);
                float z = (float)(rng.NextDouble() - 0.5) * 1.6f;
                GreyboxKit.PlaceCharacter(props, "Browser_" + i, new Vector3(x, 0f, z), rng.NextDouble() < 0.5 ? 0f : 180f, crowd[i % crowd.Length]);
            }

            props.gameObject.SetActive(false);
            MapPlaces.Add(systems, "club_fair", root);
            Debug.Log($"[Campus Rx] Club recruitment fair placed at {root.position}.");
        }

        static Vector3 Ground(Vector3 p)
        {
            if (Physics.Raycast(new Vector3(p.x, 60f, p.z), Vector3.down, out var hit, 120f)) return new Vector3(p.x, hit.point.y, p.z);
            return new Vector3(p.x, 0f, p.z);
        }
    }
}
