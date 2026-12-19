using System.Collections.Generic;
using CampusRx.Core;
using CampusRx.Events;
using UnityEditor;
using UnityEngine;

namespace CampusRx.Editor.Campus
{
    /// <summary>
    /// 周末活动: config (defaults appended by id), the service on Game Systems, and two spots — 二手市集 in front of
    /// the first canteen (Saturday morning) and 露天电影 on the sports pitch (Sunday evening), each with props that
    /// only appear while the activity is on. Text: weekend.csv.
    /// </summary>
    internal static class WeekendEventsSetup
    {
        const string ConfigPath = GreyboxKit.Root + "/Data/Events/WeekendEventsConfig.asset";

        public static void Build(Transform env, CampusGameplayBuilder.Result systems)
        {
            var config = GreyboxKit.LoadOrCreate<WeekendEventsConfig>(ConfigPath);
            Seed(config);
            var service = systems.systems.GetComponent<WeekendEvents>() ?? systems.systems.AddComponent<WeekendEvents>();
            service.Configure(systems.session, config, Object.FindAnyObjectByType<CampusRx.Phone.PhoneService>(), Object.FindAnyObjectByType<CampusRx.Exams.WeeklyTest>());
            EditorUtility.SetDirty(service);
            var broadcast = Object.FindAnyObjectByType<CampusRx.UI.CampusBroadcast>();
            if (broadcast != null) { GreyboxKit.SetRef(broadcast, "weekend", service); EditorUtility.SetDirty(broadcast); }
            var balance = GreyboxKit.LoadOrCreate<CampusRx.Interactions.InteractionBalance>(GreyboxKit.Root + "/Data/Interactions/InteractionBalance.asset");

            var root = new GameObject("WeekendEvents").transform;
            root.SetParent(env, false);

            // 露天电影: screen at one end of the pitch, stools facing it, join in the middle.
            var track = env.Find("SportsGround/Track");
            if (track != null && track.TryGetComponent<Renderer>(out var tr))
            {
                var b = tr.bounds;
                var centre = Ground(new Vector3(b.center.x, 0f, b.center.z));
                var along = b.extents.x >= b.extents.z ? Vector3.right : Vector3.forward;
                float half = Mathf.Max(b.extents.x, b.extents.z);
                var screenPos = centre + along * half * 0.32f;
                var props = new GameObject("Movie_Props").transform;
                props.SetParent(root, false);
                var face = Quaternion.LookRotation(-along); // screen faces the centre
                var white = Mat("M_Weekend_Screen", new Color(0.86f, 0.90f, 0.98f));
                var unlit = Shader.Find("Universal Render Pipeline/Unlit");
                if (unlit != null && white.shader != unlit) { white.shader = unlit; white.SetColor("_BaseColor", new Color(0.86f, 0.90f, 0.98f)); EditorUtility.SetDirty(white); }
                var dark = Mat("M_Weekend_Frame", new Color(0.12f, 0.12f, 0.13f));
                var stool = Mat("M_Weekend_Stool", new Color(0.20f, 0.45f, 0.75f));
                Box(props, "Screen", screenPos + Vector3.up * 3.6f, new Vector3(8f, 4.5f, 0.06f), face, white);
                Box(props, "Screen_Frame", screenPos + Vector3.up * 3.6f - along * -0.05f, new Vector3(8.3f, 4.8f, 0.04f), face, dark);
                for (int s = -1; s <= 1; s += 2)
                    Box(props, "Screen_Pole", screenPos + face * new Vector3(s * 4.2f, 3f, -0.1f), new Vector3(0.12f, 6f, 0.12f), face, dark);
                // Light spilling from the screen onto the front rows (only exists while the props are shown).
                var glow = new GameObject("Screen_Light").AddComponent<Light>();
                glow.transform.SetParent(props, false);
                glow.transform.position = screenPos - along * 3f + Vector3.up * 3f;
                glow.type = LightType.Point;
                glow.range = 14f;
                glow.intensity = 4f;
                glow.color = new Color(0.80f, 0.86f, 1f);
                glow.shadows = LightShadows.None;
                var projector = centre - along * 6f;
                Box(props, "Projector_Table", projector + Vector3.up * 0.4f, new Vector3(0.9f, 0.8f, 0.6f), face, dark);
                Box(props, "Projector", projector + Vector3.up * 0.95f, new Vector3(0.4f, 0.25f, 0.35f), face, Mat("M_Weekend_Projector", new Color(0.85f, 0.85f, 0.88f)));
                var side = Vector3.Cross(Vector3.up, along);
                for (int row = 0; row < 3; row++)
                    for (int i = 0; i < 7; i++)
                        Box(props, "Stool", centre + along * (2f + row * 1.6f) + side * ((i - 3) * 1.2f) + Vector3.up * 0.22f, new Vector3(0.38f, 0.44f, 0.38f), face, stool);
                props.gameObject.SetActive(false);
                Spot(root, service, "movie", centre + along * 1.0f, props.gameObject, systems, balance);
            }
            else Debug.LogWarning("[Campus Rx] Weekend events: no sports ground track; 露天电影 not placed.");

            // 二手市集: a row of stalls a few metres out from the first canteen's door.
            CampusPlace canteen = null;
            foreach (var p in Object.FindObjectsByType<CampusPlace>(FindObjectsInactive.Include)) if (p.PlaceId == "canteen_1") canteen = p;
            if (canteen != null)
            {
                var outDir = canteen.Entrance - canteen.Inside; outDir.y = 0f;
                outDir = outDir.sqrMagnitude > 0.01f ? outDir.normalized : Vector3.forward;
                var side = Vector3.Cross(Vector3.up, outDir);
                var centre = Ground(canteen.Entrance + outDir * 9f);
                var props = new GameObject("Market_Props").transform;
                props.SetParent(root, false);
                var rot = Quaternion.LookRotation(outDir);
                var table = Mat("M_Weekend_Table", new Color(0.82f, 0.80f, 0.76f));
                var pole = Mat("M_Weekend_Frame", new Color(0.12f, 0.12f, 0.13f));
                var tarps = new[] { Mat("M_Weekend_TarpRed", new Color(0.80f, 0.25f, 0.22f)), Mat("M_Weekend_TarpBlue", new Color(0.22f, 0.42f, 0.75f)),
                                    Mat("M_Weekend_TarpGreen", new Color(0.30f, 0.62f, 0.36f)), Mat("M_Weekend_TarpYellow", new Color(0.92f, 0.76f, 0.25f)) };
                var goods = new[] { Mat("M_Weekend_Books", new Color(0.55f, 0.40f, 0.28f)), Mat("M_Weekend_Goods", new Color(0.88f, 0.88f, 0.90f)) };
                for (int i = 0; i < 4; i++)
                {
                    var c = centre + side * ((i - 1.5f) * 3.2f);
                    Box(props, "Stall_Table", c + Vector3.up * 0.38f, new Vector3(2.0f, 0.76f, 0.9f), rot, table);
                    Box(props, "Stall_Tarp", c + Vector3.up * 2.3f, new Vector3(2.4f, 0.06f, 1.6f), rot, tarps[i]);
                    for (int k = 0; k < 4; k++)
                        Box(props, "Stall_Pole", c + rot * new Vector3(k % 2 == 0 ? -1.15f : 1.15f, 1.15f, k < 2 ? -0.75f : 0.75f), new Vector3(0.05f, 2.3f, 0.05f), rot, pole);
                    for (int k = 0; k < 3; k++)
                        Box(props, "Stall_Goods", c + rot * new Vector3(-0.6f + k * 0.6f, 0.86f, 0f), new Vector3(0.4f, 0.2f + (k + i) % 3 * 0.08f, 0.3f), rot, goods[(i + k) % 2]);
                }
                props.gameObject.SetActive(false);
                Spot(root, service, "market", centre + outDir * 1.3f, props.gameObject, systems, balance);
                var mapPoint = new GameObject("MapPlace_FleaMarket").transform;
                mapPoint.SetParent(root, false);
                mapPoint.position = centre;
                MapPlaces.Add(systems, "flea_market", mapPoint);
            }
            else Debug.LogWarning("[Campus Rx] Weekend events: no canteen_1; 二手市集 not placed.");
        }

        static void Spot(Transform root, WeekendEvents service, string id, Vector3 pos, GameObject props, CampusGameplayBuilder.Result systems, CampusRx.Interactions.InteractionBalance balance)
        {
            var go = new GameObject("WeekendSpot_" + id);
            go.transform.SetParent(root, false);
            go.transform.position = pos;
            var spot = go.AddComponent<WeekendEventSpot>();
            spot.Configure(service, id, props, systems.session);
            GreyboxKit.SetRef(spot, "balance", balance);
            EditorUtility.SetDirty(spot);
        }

        static Vector3 Ground(Vector3 p)
        {
            if (Physics.Raycast(new Vector3(p.x, 60f, p.z), Vector3.down, out var hit, 120f)) return new Vector3(p.x, hit.point.y, p.z);
            return new Vector3(p.x, 0f, p.z);
        }

        static Material Mat(string name, Color c) => GreyboxKit.LoadOrCreateMaterial(name, c);

        static void Box(Transform parent, string name, Vector3 pos, Vector3 size, Quaternion rot, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(pos, rot);
            go.transform.localScale = size;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        }

        static void Seed(WeekendEventsConfig config)
        {
            var events = new List<WeekendEvent>(config.events ?? new WeekendEvent[0]);
            void E(WeekendEvent e) { if (events.TrueForAll(x => x == null || x.id != e.id)) events.Add(e); }
            E(new WeekendEvent
            {
                id = "market", nameKey = "weekend.market.name", day = Weekday.Saturday, start = new ClockTime(9, 0), end = new ClockTime(12, 0),
                minutes = 40, moneyCost = 15, mood = 3f, energy = -2f, eventId = "weekend.market", marketFinds = true, doneKey = "weekend.market.done",
            });
            E(new WeekendEvent
            {
                id = "movie", nameKey = "weekend.movie.name", day = Weekday.Sunday, start = new ClockTime(19, 0), end = new ClockTime(21, 30),
                minutes = 100, moneyCost = 0, mood = 10f, energy = -3f, eventId = "weekend.movie", doneKey = "weekend.movie.done",
            });
            var finds = new List<MarketFind>(config.finds ?? new MarketFind[0]);
            void F(MarketFind f) { if (finds.TrueForAll(x => x == null || x.id != f.id)) finds.Add(f); }
            F(new MarketFind { id = "old_notes", textKey = "weekend.find.old_notes", weight = 3f, mood = 1f, testHints = 1 });
            F(new MarketFind { id = "succulent", textKey = "weekend.find.succulent", weight = 3f, mood = 5f });
            F(new MarketFind { id = "comics", textKey = "weekend.find.comics", weight = 3f, mood = 4f });
            F(new MarketFind { id = "bargain", textKey = "weekend.find.bargain", weight = 2f, mood = 2f, money = 10 });
            F(new MarketFind { id = "herb_book", textKey = "weekend.find.herb_book", weight = 2f, mood = 3f, testHints = 1 });
            if (config.events == null || events.Count != config.events.Length || config.finds == null || finds.Count != config.finds.Length)
            {
                config.events = events.ToArray();
                config.finds = finds.ToArray();
                EditorUtility.SetDirty(config);
                AssetDatabase.SaveAssets();
            }
        }
    }
}
