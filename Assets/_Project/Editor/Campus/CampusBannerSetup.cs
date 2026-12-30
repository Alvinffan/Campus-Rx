using System.Collections.Generic;
using System.Linq;
using CampusRx.Core;
using CampusRx.Events;
using UnityEditor;
using UnityEngine;

namespace CampusRx.Editor.Campus
{
    /// <summary>
    /// 红色横幅: for each banner entry and place, a red cloth on two poles across the door path (built inactive),
    /// and the CampusBanners calendar switch on Game Systems.
    /// </summary>
    internal static class CampusBannerSetup
    {
        const string ConfigPath = GreyboxKit.Root + "/Data/Events/CampusBannerConfig.asset";

        public static void Build(Transform env, CampusGameplayBuilder.Result systems)
        {
            var config = GreyboxKit.LoadOrCreate<CampusBannerConfig>(ConfigPath);
            var places = Object.FindObjectsByType<CampusPlace>(FindObjectsSortMode.None);
            var root = new GameObject("Campus_Banners").transform;
            root.SetParent(env, false);
            var cloth = GreyboxKit.LoadOrCreateMaterial("M_Banner_Cloth", config.cloth);
            cloth.SetColor("_BaseColor", config.cloth);
            var pole = GreyboxKit.LoadOrCreateMaterial("M_Banner_Pole", new Color(0.42f, 0.43f, 0.45f));
            var list = new List<CampusBanners.Banner>();
            foreach (var e in config.entries)
            {
                if (e == null || e.placeIds == null) continue;
                foreach (var id in e.placeIds)
                {
                    var place = places.FirstOrDefault(p => p.PlaceId == id);
                    if (place == null) { Debug.LogWarning($"[Campus Rx] Banner '{e.id}': no place '{id}'."); continue; }
                    Vector3 outDir = place.Entrance - place.transform.position;
                    outDir.y = 0f;
                    if (outDir.sqrMagnitude < 0.01f) outDir = place.transform.forward;
                    outDir.Normalize();
                    // Nearest-to-distanceFromDoor spot where nothing stands between the poles (walls, low roofs, kiosks).
                    var rot = Quaternion.LookRotation(outDir, Vector3.up); // +z towards whoever walks up to the door
                    float half = config.width * 0.5f, top = config.bottom + config.height;
                    Vector3? spot = null;
                    for (float d = config.distanceFromDoor; d >= 3f && spot == null; d -= 1f)
                    {
                        var c = place.Entrance + outDir * d;
                        if (!Physics.CheckBox(c + Vector3.up * (0.3f + top) * 0.5f + Vector3.up * 0.15f, new Vector3(half + 0.3f, (top - 0.3f) * 0.5f, 0.3f), rot, ~0, QueryTriggerInteraction.Ignore)
                            && OnGround(c) && OnGround(c + rot * Vector3.right * half) && OnGround(c - rot * Vector3.right * half))
                            spot = c; // CheckBox alone misses a box sitting inside a hollow building collider
                    }
                    if (spot == null) { Debug.LogWarning($"[Campus Rx] Banner '{e.id}' at '{id}': no clear spot in front of the door."); continue; }
                    var b = new GameObject($"Banner_{e.id}_{id}").transform;
                    b.SetParent(root, false);
                    b.SetPositionAndRotation(new Vector3(spot.Value.x, place.Entrance.y, spot.Value.z), rot);
                    Part(b, "Cloth", new Vector3(0f, config.bottom + config.height * 0.5f, 0f), new Vector3(config.width, config.height, 0.03f), cloth, false);
                    Part(b, "Pole_L", new Vector3(-half - 0.06f, (top + 0.15f) * 0.5f, 0f), new Vector3(0.08f, top + 0.15f, 0.08f), pole, true);
                    Part(b, "Pole_R", new Vector3(half + 0.06f, (top + 0.15f) * 0.5f, 0f), new Vector3(0.08f, top + 0.15f, 0.08f), pole, true);
                    float y = config.bottom + config.height * 0.5f - config.letterHeight * 0.5f;
                    CanteenExterior.Sign(b, "Text_Front", e.textKey, new Vector3(0f, y, 0.03f), 180f, config.letterHeight, config.text, true);
                    CanteenExterior.Sign(b, "Text_Back", e.textKey, new Vector3(0f, y, -0.03f), 0f, config.letterHeight, config.text, true);
                    b.gameObject.SetActive(false);
                    list.Add(new CampusBanners.Banner { root = b.gameObject, when = e.when, placeId = id });
                }
            }
            var go = systems.systems;
            var banners = go.GetComponent<CampusBanners>() ?? go.AddComponent<CampusBanners>();
            banners.Configure(systems.session, go.GetComponent<CampusRx.Exams.FinalExamService>(),
                GreyboxKit.LoadOrCreate<SportsMeetConfig>(GreyboxKit.Root + "/Data/Events/SportsMeetConfig.asset"),
                GreyboxKit.LoadOrCreate<CampusRx.Exams.GraduationConfig>(GreyboxKit.Root + "/Data/Exams/GraduationConfig.asset"),
                list.ToArray());
            EditorUtility.SetDirty(banners);
            Debug.Log($"[Campus Rx] Campus banners: {list.Count}.");
        }

        static bool OnGround(Vector3 p) =>
            Physics.Raycast(p + Vector3.up * 60f, Vector3.down, out var hit, 80f, ~0, QueryTriggerInteraction.Ignore) && hit.point.y < 0.5f;

        static void Part(Transform parent, string name, Vector3 pos, Vector3 size, Material mat, bool collider)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = size;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        }
    }
}
