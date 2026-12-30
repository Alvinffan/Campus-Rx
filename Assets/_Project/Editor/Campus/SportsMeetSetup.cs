using CampusRx.Events;
using UnityEditor;
using UnityEngine;

namespace CampusRx.Editor.Campus
{
    /// <summary>
    /// 校运会: the service, the race overlay and the meet-day dressing of the sports ground — a red finish arch, six
    /// runners warming up at the start of the home straight, a crowd in the stand — plus two spots: the start line
    /// (百米赛跑) and the stand (看台加油). The dressing only shows on meet day. Text: sports.csv.
    /// </summary>
    internal static class SportsMeetSetup
    {
        const string ConfigPath = GreyboxKit.Root + "/Data/Events/SportsMeetConfig.asset";

        public static void Build(Transform env, CampusGameplayBuilder.Result systems, UnityEngine.InputSystem.InputActionAsset inputActions)
        {
            var config = GreyboxKit.LoadOrCreate<SportsMeetConfig>(ConfigPath);
            var sign = env.Find("SportsGround/Stand_Sign");
            if (sign == null) { Debug.LogWarning("[Campus Rx] Sports meet: no stand sign; 校运会 not placed."); return; }
            // Stand_Sign's +Z points into the stand (away from the track); its right runs along the straight.
            Vector3 fwd = sign.forward; fwd.y = 0f; fwd.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, fwd);
            Vector3 ground = sign.position - Vector3.up * 0.66f;

            var root = new GameObject("SportsMeet").transform;
            root.SetParent(env, false);
            root.position = ground;
            root.rotation = Quaternion.LookRotation(-fwd); // local +Z towards the track
            var props = new GameObject("SportsMeet_Props").transform;
            props.SetParent(root, false);

            // Local frame: +Z = towards the track, +X = along the straight (towards the finish).
            Vector3 L(float x, float y, float z) => new Vector3(x, y, z);
            var red = GreyboxKit.LoadOrCreateMaterial("M_Sports_Arch", new Color(0.82f, 0.16f, 0.15f));
            var white = GreyboxKit.LoadOrCreateMaterial("M_Sports_White", new Color(0.95f, 0.95f, 0.93f));
            // Finish arch across the home straight.
            float archX = 14f, laneFrom = 1.5f, laneTo = 6.5f; // lanes: rOut + 1.5 m in front of the stand wall, 8 × 0.62 m
            GreyboxKit.LocalBlock(props, "Arch_L", L(archX, 1.7f, laneFrom - 0.4f), new Vector3(0.5f, 3.4f, 0.5f), red);
            GreyboxKit.LocalBlock(props, "Arch_R", L(archX, 1.7f, laneTo + 0.4f), new Vector3(0.5f, 3.4f, 0.5f), red);
            GreyboxKit.LocalBlock(props, "Arch_Top", L(archX, 3.55f, (laneFrom + laneTo) * 0.5f), new Vector3(0.6f, 0.7f, laneTo - laneFrom + 1.4f), red, collider: false);
            CanteenExterior.Sign(props, "Arch_Sign", "sports.arch", L(archX - 0.32f, 3.55f, (laneFrom + laneTo) * 0.5f), -90f, 0.42f, Color.white, sans: true);
            GreyboxKit.LocalBlock(props, "Finish_Line", L(archX, 0.03f, (laneFrom + laneTo) * 0.5f), new Vector3(0.12f, 0.02f, laneTo - laneFrom), white, collider: false);
            // Bunting along the front of the stand.
            Color[] flags = { new Color(0.9f, 0.2f, 0.2f), new Color(0.95f, 0.8f, 0.2f), new Color(0.25f, 0.5f, 0.9f), new Color(0.3f, 0.7f, 0.35f) };
            for (int i = 0; i < 24; i++)
                GreyboxKit.LocalBlock(props, "Flag", L(-18f + i * 1.5f, 2.6f, -0.4f), new Vector3(0.5f, 0.42f, 0.02f),
                    GreyboxKit.LoadOrCreateMaterial("M_Sports_Flag_" + (i % flags.Length), flags[i % flags.Length]), collider: false);
            // Runners warming up at the start of the straight (lanes 1-3, 5-7), facing the finish.
            var rng = new System.Random(57);
            for (int lane = 0; lane < 7; lane++)
            {
                if (lane == 3) continue; // the player's lane
                GreyboxKit.PlaceCharacter(props, "Runner_" + lane, L(-14f + (float)rng.NextDouble() * 0.6f, 0f, laneFrom + 0.31f + lane * 0.62f), 90f, "sports");
            }
            // A crowd in the stand: rows step back (+fwd) and up.
            string[] crowd = { "visitor_a", "visitor_b", "student_sample", "visitor_c", "visitor_d", "campus" };
            for (int row = 0; row < 3; row++)
                for (int k = 0; k < 9; k++)
                {
                    if (rng.NextDouble() < 0.25) continue;
                    float x = -12f + k * 3f + (float)(rng.NextDouble() - 0.5) * 0.8f;
                    float back = 0.3f + (row * 2 + 0.5f) * 0.85f + 0.03f;
                    GreyboxKit.PlaceCharacter(props, "Fan_" + row + "_" + k, L(x, 1.2f + row * 2 * 0.42f, -back), (float)(rng.NextDouble() - 0.5) * 20f, crowd[(row * 9 + k) % crowd.Length]);
                }

            var view = systems.systems.GetComponent<SprintRaceView>() ?? systems.systems.AddComponent<SprintRaceView>();
            view.Configure(systems.session, GreyboxKit.LoadOrCreate<CampusRx.UI.HudStyle>(GreyboxKit.Root + "/Data/UI/HudStyle.asset"), inputActions);
            EditorUtility.SetDirty(view);
            var service = systems.systems.GetComponent<SportsMeet>() ?? systems.systems.AddComponent<SportsMeet>();
            service.Configure(systems.session, config, Object.FindAnyObjectByType<CampusRx.Phone.PhoneService>(),
                systems.systems.GetComponent<CampusRx.Core.SaveService>(), Object.FindAnyObjectByType<CampusRx.Exams.FinalExamService>(), props.gameObject);
            EditorUtility.SetDirty(service);

            var balance = GreyboxKit.LoadOrCreate<CampusRx.Interactions.InteractionBalance>(GreyboxKit.Root + "/Data/Interactions/InteractionBalance.asset");
            Spot(root, "SportsMeet_Start", L(-14f, 0f, laneFrom + 0.31f + 3 * 0.62f), -90f, service, view, SportsMeetSpot.Kind.Race, balance);
            Spot(root, "SportsMeet_Stand", L(2f, 0f, 1.0f), 0f, service, view, SportsMeetSpot.Kind.Cheer, balance);
            props.gameObject.SetActive(false);
            MapPlaces.Add(systems, "sports_meet", root);
            Debug.Log($"[Campus Rx] Sports meet placed at {root.position}.");
        }

        static void Spot(Transform root, string name, Vector3 local, float pointYaw, SportsMeet service, SprintRaceView view, SportsMeetSpot.Kind kind,
            CampusRx.Interactions.InteractionBalance balance)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.transform.localPosition = local + Vector3.up * 0.05f;
            var spot = go.AddComponent<SportsMeetSpot>();
            spot.Configure(service, view, kind);
            GreyboxKit.SetRef(spot, "balance", balance);
            var point = new GameObject("Point").transform;
            point.SetParent(go.transform, false);
            point.localPosition = Quaternion.Euler(0f, pointYaw, 0f) * Vector3.forward * 1.2f;
            GreyboxKit.SetRef(spot, "interactionPoint", point);
            EditorUtility.SetDirty(spot);
        }
    }
}
