using System.Collections.Generic;
using System.Linq;
using CampusRx.Exploration;
using Unity.Cinemachine;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CampusRx.Editor.Campus
{
    /// <summary>
    /// 无人机航拍: a small quadcopter (hidden until launched), its CinemachineCamera, the photo targets at campus
    /// landmarks, and the <see cref="DronePilot"/> on Game Systems. Run after ExplorationSetup and ShopBuilder.Wire.
    /// The "aerial" collectible set is appended to an existing CollectibleConfig asset if it is missing.
    /// </summary>
    internal static class DroneSetup
    {
        const string ConfigPath = GreyboxKit.Root + "/Data/Exploration/DroneConfig.asset";
        const string HudStylePath = GreyboxKit.Root + "/Data/UI/HudStyle.asset";

        // Photo target → (discovery spot id or place id, metres up from it).
        static readonly (string id, string spot, string place, float up)[] Targets =
        {
            ("lake", "lake_pergola", null, 0f),
            ("library", null, "library", 8f),
            ("sports", "sports_stand", null, 0f),
            ("cherry", "cherry_grove", null, 0f),
            ("gate", "south_gate", null, 2f),
            ("teaching", null, "teaching", 8f),
            ("museum", null, "museum", 4f),
        };

        public static void Build(CampusGameplayBuilder.Result systems, InputActionAsset inputActions)
        {
            var config = GreyboxKit.LoadOrCreate<DroneConfig>(ConfigPath);
            var host = systems.systems;
            var collect = host.GetComponent<CollectibleService>();
            var shop = host.GetComponent<CampusRx.Shop.ShopService>();
            if (collect == null || shop == null) { Debug.LogWarning("[Campus Rx] Drone: no CollectibleService / ShopService."); return; }
            EnsurePhotoSet(collect.Config, config.photoSetId);

            // Targets.
            var root = new GameObject("DroneTargets").transform;
            root.SetParent(host.transform.parent, false);
            var spots = Object.FindObjectsByType<DiscoverySpot>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            var ids = new List<string>();
            var points = new List<Transform>();
            foreach (var t in Targets)
            {
                Vector3? at = null;
                if (t.spot != null)
                {
                    var s = spots.FirstOrDefault(x => x.EntryId == t.spot);
                    if (s != null) at = s.transform.position;
                }
                if (at == null && t.place != null && systems.places.TryGetValue(t.place, out var place) && place != null)
                    at = place.transform.position;
                if (at == null) { Debug.LogWarning($"[Campus Rx] Drone: no anchor for photo target {t.id}."); continue; }
                var go = new GameObject("PhotoTarget_" + t.id);
                go.transform.SetParent(root, false);
                go.transform.position = new Vector3(at.Value.x, Mathf.Max(0f, at.Value.y) + t.up, at.Value.z);
                ids.Add(t.id);
                points.Add(go.transform);
            }

            // The quadcopter.
            var body = GreyboxKit.LoadOrCreateMaterial("M_Drone_Body", new Color(0.18f, 0.19f, 0.21f));
            var trim = GreyboxKit.LoadOrCreateMaterial("M_Drone_Trim", new Color(0.92f, 0.92f, 0.90f));
            var led = GreyboxKit.LoadOrCreateMaterial("M_Drone_Led", new Color(0.3f, 1f, 0.5f));
            var droneGo = new GameObject("Drone");
            droneGo.transform.SetParent(host.transform, false);
            var d = droneGo.transform;
            GreyboxKit.LocalBlock(d, "Body", Vector3.zero, new Vector3(0.22f, 0.07f, 0.30f), body, false);
            GreyboxKit.LocalBlock(d, "Top", new Vector3(0f, 0.045f, 0f), new Vector3(0.16f, 0.025f, 0.2f), trim, false);
            GreyboxKit.LocalBlock(d, "Gimbal", new Vector3(0f, -0.05f, 0.13f), new Vector3(0.07f, 0.06f, 0.06f), body, false);
            GreyboxKit.LocalBlock(d, "Led", new Vector3(0f, 0.01f, -0.155f), new Vector3(0.05f, 0.02f, 0.01f), led, false);
            var rotors = new List<Transform>();
            foreach (var (x, z) in new[] { (1f, 1f), (-1f, 1f), (1f, -1f), (-1f, -1f) })
            {
                var tip = new Vector3(x * 0.21f, 0.02f, z * 0.21f);
                var arm = GreyboxKit.LocalBlock(d, "Arm", tip * 0.5f, new Vector3(0.03f, 0.025f, 0.30f), body, false);
                arm.transform.localRotation = Quaternion.Euler(0f, x * z > 0f ? 45f : -45f, 0f);
                GreyboxKit.LocalBlock(d, "Motor", tip, new Vector3(0.045f, 0.04f, 0.045f), body, false);
                var hub = new GameObject("Rotor").transform;
                hub.SetParent(d, false);
                hub.localPosition = tip + Vector3.up * 0.03f;
                GreyboxKit.LocalBlock(hub, "Blade", Vector3.zero, new Vector3(0.26f, 0.006f, 0.03f), trim, false);
                GreyboxKit.LocalBlock(hub, "Blade", Vector3.zero, new Vector3(0.03f, 0.006f, 0.26f), trim, false);
                rotors.Add(hub);
            }
            foreach (var r in droneGo.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            droneGo.SetActive(false);

            // Its camera: outranks the follow camera while active.
            var camGo = new GameObject("CM Drone Camera");
            camGo.transform.SetParent(host.transform, false);
            var vcam = camGo.AddComponent<CinemachineCamera>();
            vcam.Priority = new PrioritySettings { Enabled = true, Value = 20 };
            vcam.Lens.FieldOfView = 68f;
            vcam.Lens.NearClipPlane = 0.2f;
            vcam.Lens.FarClipPlane = 1500f;
            camGo.SetActive(false);

            var pilot = host.GetComponent<DronePilot>() ?? host.AddComponent<DronePilot>();
            pilot.Configure(systems.session, shop, collect, config, AssetDatabase.LoadAssetAtPath<CampusRx.UI.HudStyle>(HudStylePath),
                inputActions, d, rotors.ToArray(), vcam, ids.ToArray(), points.ToArray());
            EditorUtility.SetDirty(pilot);
            Debug.Log($"[Campus Rx] Drone: {ids.Count} photo targets.");
        }

        internal static void EnsurePhotoSet(CollectibleConfig config, string setId)
        {
            if (config == null || config.Find(setId) != null) return;
            var fresh = ScriptableObject.CreateInstance<CollectibleConfig>();
            var set = fresh.Find(setId);
            Object.DestroyImmediate(fresh);
            if (set == null) return;
            config.sets = (config.sets ?? new CollectibleSet[0]).Concat(new[] { set }).ToArray();
            EditorUtility.SetDirty(config);
            AssetDatabase.SaveAssets();
        }
    }
}
