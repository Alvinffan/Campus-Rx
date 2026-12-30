using CampusRx.Core;
using CampusRx.Events;
using UnityEditor;
using UnityEngine;

namespace CampusRx.Editor.Campus
{
    /// <summary>
    /// 楼下表白: on clear ground beside the player's dorm door, a heart of candles (with one warm light), a student in
    /// date clothes holding roses facing the dorm, a half-ring of onlookers (some in pyjamas) and the cheer spot.
    /// All of it is inactive until DormConfession switches it on.
    /// </summary>
    internal static class DormConfessionSetup
    {
        const string ConfigPath = GreyboxKit.Root + "/Data/Events/DormConfessionConfig.asset";

        public static void Build(Transform env, CampusGameplayBuilder.Result systems)
        {
            var config = GreyboxKit.LoadOrCreate<DormConfessionConfig>(ConfigPath);
            CampusPlace dorm = null;
            foreach (var p in Object.FindObjectsByType<CampusPlace>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (p.PlaceId == "dorm_a") dorm = p;
            if (dorm == null) { Debug.LogWarning("[Campus Rx] Confession: no dorm_a."); return; }
            var outDir = dorm.Entrance - dorm.Inside; outDir.y = 0f;
            outDir = outDir.sqrMagnitude > 0.01f ? outDir.normalized : Vector3.forward;
            var side = Vector3.Cross(Vector3.up, outDir);
            var look = Quaternion.LookRotation(-outDir); // local +Z towards the dorm
            Vector3? centre = null;
            // Nearest open ground to the door (outside it, not under a roof, nothing standing in a 6.6 m square).
            for (float r = 7f; r <= 26f && centre == null; r += 1.5f)
                for (float a = -100f; a <= 100f && centre == null; a += 20f)
                {
                    var dir = Quaternion.Euler(0f, a, 0f) * outDir;
                    var c = dorm.Entrance + dir * r;
                    if (Physics.CheckBox(c + Vector3.up * 1.1f, new Vector3(3.3f, 1f, 3.3f), look, ~0, QueryTriggerInteraction.Ignore)) continue;
                    if (!OpenSky(c, look)) continue; // a box inside a hollow building collider overlaps nothing
                    centre = c;
                }
            if (centre == null) { Debug.LogWarning("[Campus Rx] Confession: no clear ground near dorm_a."); return; }

            var root = new GameObject("DormConfession").transform;
            root.SetParent(env, false);
            root.SetPositionAndRotation(new Vector3(centre.Value.x, dorm.Entrance.y, centre.Value.z), look);
            var props = new GameObject("DormConfession_Props").transform;
            props.SetParent(root, false);

            var candle = GreyboxKit.LoadOrCreateMaterial("M_Confess_Candle", new Color(1f, 0.82f, 0.5f));
            candle.EnableKeyword("_EMISSION");
            candle.SetColor("_EmissionColor", new Color(1f, 0.7f, 0.35f) * 2.2f);
            EditorUtility.SetDirty(candle);
            var roses = GreyboxKit.LoadOrCreateMaterial("M_Confess_Roses", new Color(0.78f, 0.08f, 0.14f));
            var wrap = GreyboxKit.LoadOrCreateMaterial("M_Confess_Wrap", new Color(0.95f, 0.9f, 0.86f));

            // Heart of candles on the ground (point of the heart towards the dorm).
            const int candles = 34;
            for (int i = 0; i < candles; i++)
            {
                float t = i * Mathf.PI * 2f / candles;
                float x = 16f * Mathf.Pow(Mathf.Sin(t), 3f);
                float y = 13f * Mathf.Cos(t) - 5f * Mathf.Cos(2f * t) - 2f * Mathf.Cos(3f * t) - Mathf.Cos(4f * t);
                GreyboxKit.LocalBlock(props, "Candle", new Vector3(x * 0.1f, 0.06f, -y * 0.1f), new Vector3(0.08f, 0.12f, 0.08f), candle, collider: false);
            }
            var lightGo = new GameObject("CandleGlow");
            lightGo.transform.SetParent(props, false);
            lightGo.transform.localPosition = new Vector3(0f, 0.5f, 0f);
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Point; light.range = 6f; light.intensity = 2.5f; light.color = new Color(1f, 0.72f, 0.42f); light.shadows = LightShadows.None;

            // The one confessing: at the heart's point, facing the dorm, roses in hand.
            var who = GreyboxKit.PlaceCharacter(props, "Confessor", new Vector3(0f, 0f, 2.3f), 0f, Random.value < 0.5f ? "date_shirt" : "date_dress");
            GreyboxKit.LocalBlock(who.transform, "Roses", new Vector3(0f, 0.78f, 0.32f), new Vector3(0.34f, 0.26f, 0.22f), roses, collider: false);
            GreyboxKit.LocalBlock(who.transform, "Wrap", new Vector3(0f, 0.6f, 0.3f), new Vector3(0.22f, 0.22f, 0.16f), wrap, collider: false);

            // Onlookers: a half ring behind the heart, facing it.
            string[] crowd = { "pajamas", "campus", "street", "pajamas", "student_sample", "sports", "pajamas" };
            for (int i = 0; i < crowd.Length; i++)
            {
                float a = Mathf.Lerp(-75f, 75f, i / (float)(crowd.Length - 1)) * Mathf.Deg2Rad;
                var pos = new Vector3(Mathf.Sin(a) * 3.0f, 0f, -Mathf.Cos(a) * 3.0f);
                float yaw = Mathf.Atan2(-pos.x, -pos.z) * Mathf.Rad2Deg;
                GreyboxKit.PlaceCharacter(props, "Onlooker_" + i, pos, yaw, crowd[i]);
            }

            var service = systems.systems.GetComponent<DormConfession>() ?? systems.systems.AddComponent<DormConfession>();
            service.Configure(systems.session, config, Object.FindAnyObjectByType<CampusRx.Phone.PhoneService>(), systems.systems.GetComponent<SaveService>(), props.gameObject);
            EditorUtility.SetDirty(service);

            var spotGo = new GameObject("ConfessionSpot");
            spotGo.transform.SetParent(props, false);
            spotGo.transform.localPosition = new Vector3(0.75f, 0.05f, -2.4f);
            var spot = spotGo.AddComponent<ConfessionSpot>();
            spot.Configure(service);
            var point = new GameObject("Point").transform;
            point.SetParent(spotGo.transform, false);
            point.localPosition = new Vector3(0f, 0f, -0.6f);
            GreyboxKit.SetRef(spot, "interactionPoint", point);
            EditorUtility.SetDirty(spot);
            props.gameObject.SetActive(false);
            Debug.Log($"[Campus Rx] Dorm confession placed at {root.position}.");
        }

        /// <summary>Straight down from above, the centre and four corners land on the ground (not on a roof).</summary>
        static bool OpenSky(Vector3 c, Quaternion rot)
        {
            foreach (var o in new[] { Vector3.zero, new Vector3(3.3f, 0f, 3.3f), new Vector3(-3.3f, 0f, 3.3f), new Vector3(3.3f, 0f, -3.3f), new Vector3(-3.3f, 0f, -3.3f) })
            {
                var p = c + rot * o;
                if (!Physics.Raycast(p + Vector3.up * 60f, Vector3.down, out var hit, 80f, ~0, QueryTriggerInteraction.Ignore) || hit.point.y > 0.5f) return false;
            }
            return true;
        }
    }
}
