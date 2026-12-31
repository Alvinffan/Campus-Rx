using System.Collections.Generic;
using System.Linq;
using System.IO;
using UnityEditor;
using UnityEngine;
using CampusRx.Editor;

namespace CampusRx.Editor.Automation
{
    /// <summary>
    /// Renders review images of the open scene into Temp/EditorBridge/ (for Claude Code / quick checks):
    /// a top-down map and a few eye-level views. EditorBridge: call CampusRx.Editor.Automation.SceneShots.All
    /// </summary>
    public static class SceneShots
    {
        static string Dir => Path.Combine(Directory.GetCurrentDirectory(), "Temp/EditorBridge");

        [MenuItem("Campus Rx/Checks/Render Scene Shots")]
        public static void All()
        {
            TopDown();
            Views();
        }

        /// <summary>EditorBridge: call CampusRx.Editor.Automation.SceneShots.Aerial → aerial_*.png: drone-style oblique views of
        /// the main quarters (positions from the OSM centroids × positionScale) plus a fog-free north-up map_top.png.</summary>
        public static void Aerial()
        {
            // name, look-at (x, z), camera bearing from the target (0 = camera north of it, 180 = south), distance, height
            var views = new (string name, Vector2 at, float bearing, float dist, float height)[]
            {
                ("south_gate_library", new Vector2(-130f, -60f), 210f, 170f, 95f),   // 南门, 镜湖, 图书馆, 本草馆
                ("teaching", new Vector2(-75f, -90f), 140f, 150f, 85f),              // 教学楼 A–E
                ("teach_B", new Vector2(-95f, -117f), 243f, 34f, 7f),              // letter panels (longest side, outward)
                ("teach_D", new Vector2(-51f, -54f), 24f, 34f, 7f),
                ("teach_E", new Vector2(-36f, -28f), 33f, 34f, 7f),
                ("canteens", new Vector2(50f, -55f), 200f, 130f, 75f),               // 一食堂, 二食堂
                ("g_cluster_parcel", new Vector2(100f, 60f), 255f, 120f, 70f),       // G组团 (文思苑), 驿站, 河
                ("sports", new Vector2(10f, -265f), 330f, 170f, 95f),                // 田径场, 体育馆
                ("north_lakes", new Vector2(0f, 160f), 180f, 210f, 120f),            // 明湖, 实训楼, 药学院实验楼, 植物园
                ("panorama", new Vector2(0f, 0f), 200f, 430f, 230f),                 // whole campus from the south-west
            };
            var go = new GameObject("_ShotCam");
            try
            {
                var cam = go.AddComponent<Camera>();
                UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(cam).renderPostProcessing = true;
                cam.fieldOfView = 55f; cam.nearClipPlane = 0.5f; cam.farClipPlane = 2000f;
                PreviewKit.InitSigns();
                float fogWas = RenderSettings.fogDensity;
                foreach (var v in views)
                {
                    RenderSettings.fogDensity = fogWas * (v.name == "panorama" ? 0.25f : 0.6f);
                    var at = new Vector3(v.at.x, 0f, v.at.y);
                    float b = v.bearing * Mathf.Deg2Rad;
                    var from = at + new Vector3(Mathf.Sin(b), 0f, Mathf.Cos(b)) * v.dist + Vector3.up * v.height;
                    Shoot(cam, from, at, "aerial_" + v.name + ".png");
                }
                RenderSettings.fogDensity = fogWas;
            }
            finally { Object.DestroyImmediate(go); }
            TopDown();
        }

        /// <summary>EditorBridge: call CampusRx.Editor.Automation.SceneShots.Venues → venue_pool / venue_tennis / venue_fence.png.</summary>
        public static void Venues()
        {
            var go = new GameObject("_ShotCam");
            try
            {
                var cam = go.AddComponent<Camera>();
                UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(cam).renderPostProcessing = true;
                cam.fieldOfView = 60f; cam.nearClipPlane = 0.1f; cam.farClipPlane = 1500f;
                PreviewKit.InitSigns();
                var pool = GameObject.Find("Natatorium");
                if (pool != null)
                {
                    var t = pool.transform;
                    Shoot(cam, t.position - t.right * 34f + t.forward * 10f + Vector3.up * 6f, t.position + Vector3.up * 5f, "venue_pool.png");
                    Shoot(cam, t.position - t.right * 45f - t.forward * 30f + Vector3.up * 30f, t.position, "venue_pool_high.png");
                }
                var tennis = GameObject.Find("Tennis_Courts");
                if (tennis != null && tennis.TryGetComponent<MeshRenderer>(out var tr))
                {
                    var c = tr.bounds.center;
                    Shoot(cam, c + new Vector3(-18f, 9f, 16f), c, "venue_tennis.png");
                }
                // 教学楼 B–E: from in front of each letter panel.
                foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
                {
                    if (!t.name.EndsWith("_Teach")) continue;
                    var letter = t.Find("Letter");
                    string bodyName = t.name.Substring(0, t.name.Length - "_Teach".Length);
                    Transform body = null;
                    if (t.parent != null) foreach (Transform sib in t.parent) if (sib.name == bodyName) { body = sib; break; }
                    if (letter == null || body == null || !letter.TryGetComponent<MeshRenderer>(out var lr) || !body.TryGetComponent<MeshRenderer>(out var br)) continue;
                    var c = lr.bounds.center;
                    var n = c - br.bounds.center; n.y = 0f; n.Normalize();
                    char ch = t.name.Length > 0 ? t.name[t.name.Length - "_Teach".Length - 1] : '?';
                    Shoot(cam, c + n * 28f + Vector3.Cross(Vector3.up, n) * 10f + Vector3.up * -4f, c + Vector3.down * 6f, $"venue_teach_{ch}.png");
                }
                var fence = GameObject.Find("TrackFence_Mesh");
                if (fence != null && fence.TryGetComponent<MeshRenderer>(out var fr))
                {
                    var c = fr.bounds.center;
                    Shoot(cam, c + new Vector3(0f, 2.2f, fr.bounds.extents.z + 10f), c + new Vector3(0f, 1f, fr.bounds.extents.z * 0.6f), "venue_fence.png");
                    Shoot(cam, c + new Vector3(-fr.bounds.extents.x - 25f, 22f, 0f), c, "venue_fence_high.png");
                }
            }
            finally { Object.DestroyImmediate(go); }
        }

        public static void TopDown()
        {
            var bounds = WorldBounds();
            var go = new GameObject("_ShotCam");
            try
            {
                var cam = go.AddComponent<Camera>();
                cam.orthographic = true;
                cam.orthographicSize = Mathf.Max(bounds.extents.z, bounds.extents.x) * 1.02f;
                cam.transform.SetPositionAndRotation(new Vector3(bounds.center.x, 300f, bounds.center.z), Quaternion.Euler(90f, 0f, 0f));
                cam.nearClipPlane = 1f; cam.farClipPlane = 600f;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = Color.black;
                bool fogWas = RenderSettings.fog;
                RenderSettings.fog = false; // exponential fog would wash out a view from this high up
                Render(cam, 2048, 2048, "map_top.png");
                RenderSettings.fog = fogWas;
            }
            finally { Object.DestroyImmediate(go); }
        }

        /// <summary>North quarter, exact mapping for measuring: 1200 px = 240 m, centre (-30, 220) → north_plan.png.
        /// World x = -30 + (px / 5 - 120), z = 220 - (py / 5 - 120).</summary>
        public static void NorthPlan() => PlanAt(-30f, 220f, "north_plan.png");
        /// <summary>Same scale around the NE roundabout / cherry grove: centre (110, 180).</summary>
        public static void EastPlan() => PlanAt(110f, 180f, "east_plan.png");

        static void PlanAt(float cx, float cz, string file)
        {
            var go = new GameObject("_ShotCam");
            try
            {
                var cam = go.AddComponent<Camera>();
                cam.orthographic = true; cam.orthographicSize = 120f; cam.aspect = 1f;
                cam.transform.SetPositionAndRotation(new Vector3(cx, 300f, cz), Quaternion.Euler(90f, 0f, 0f));
                cam.nearClipPlane = 1f; cam.farClipPlane = 600f;
                bool fogWas = RenderSettings.fog;
                RenderSettings.fog = false;
                Render(cam, 1200, 1200, file);
                RenderSettings.fog = fogWas;
            }
            finally { Object.DestroyImmediate(go); }
        }

        /// <summary>Any OSM building by its collider name (here 体育馆): two eye-level views and one from above → bldg_*.png.</summary>
        public static void Gym()
        {
            BuildingViews("体育馆_Gymnasium", "gym");
            // Entrance: stand 16 m out in front of the sign, eye height.
            var sign = GameObject.Find("体育馆_Gymnasium/Sign");
            if (sign == null) return;
            var go = new GameObject("_ShotCam");
            try
            {
                var cam = go.AddComponent<Camera>();
                cam.fieldOfView = 60f; cam.nearClipPlane = 0.1f; cam.farClipPlane = 2500f;
                PreviewKit.InitSigns();
                var p = sign.transform.position;
                var outward = -sign.transform.forward; outward.y = 0f; outward.Normalize();
                Shoot(cam, new Vector3(p.x, 1.7f, p.z) + outward * 18f, new Vector3(p.x, 4.5f, p.z), "bldg_gym_entrance.png");
            }
            finally { Object.DestroyImmediate(go); }
        }

        static void BuildingViews(string colliderName, string prefix)
        {
            Collider col = null;
            foreach (var c in Object.FindObjectsByType<Collider>(FindObjectsSortMode.None))
                if (c.name == colliderName) { col = c; break; }
            Bounds b;
            if (col != null) b = col.bounds;
            else
            {
                // Bespoke buildings (e.g. the gymnasium) have no single collider: use the renderers under a root of that name.
                var root = GameObject.Find(colliderName);
                // MeshMerger moves the decorative renderers out, so frame on the colliders that stay.
                var cs = root != null ? root.GetComponentsInChildren<Collider>() : new Collider[0];
                if (cs.Length == 0) { Debug.LogWarning($"[Campus Rx] No collider or root named {colliderName}."); return; }
                b = cs[0].bounds;
                foreach (var c0 in cs) b.Encapsulate(c0.bounds);
            }
            Debug.Log($"[Campus Rx] {colliderName}: centre {b.center}, size {b.size}");
            var go = new GameObject("_ShotCam");
            try
            {
                var cam = go.AddComponent<Camera>();
                cam.fieldOfView = 55f; cam.nearClipPlane = 0.1f; cam.farClipPlane = 2500f;
                PreviewKit.InitSigns();
                float r = Mathf.Max(b.extents.x, b.extents.z);
                Shoot(cam, b.center + new Vector3(r * 1.6f, -b.center.y + 1.7f, -r * 1.2f), b.center, $"bldg_{prefix}_se.png");
                Shoot(cam, b.center + new Vector3(-r * 1.6f, -b.center.y + 1.7f, r * 1.2f), b.center, $"bldg_{prefix}_nw.png");
                Shoot(cam, b.center + new Vector3(r * 1.2f, r * 1.4f, -r * 1.2f), b.center, $"bldg_{prefix}_high.png");
            }
            finally { Object.DestroyImmediate(go); }
        }

        /// <summary>Teaching quarter: top-down and the photo angle (teaching_*.png).</summary>
        public static void Teaching()
        {
            var go = new GameObject("_ShotCam");
            try
            {
                var cam = go.AddComponent<Camera>();
                UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(cam).renderPostProcessing = true;
                cam.fieldOfView = 60f; cam.nearClipPlane = 0.3f; cam.farClipPlane = 1500f;
                foreach (var place in Object.FindObjectsByType<CampusRx.Core.CampusPlace>(FindObjectsSortMode.None))
                {
                    if (place.PlaceId != "teaching") continue;
                    Vector3 c = place.transform.position, f = place.transform.forward;
                    Shoot(cam, c + Vector3.up * 220f + Vector3.forward * 0.1f, c, "teaching_top.png");
                    Shoot(cam, c + f * 120f + Vector3.up * 60f, c, "teaching_photo.png");
                    Shoot(cam, c + f * 40f + Vector3.up * 1.7f, c + Vector3.up * 8f, "teaching_front.png");
                }
            }
            finally { Object.DestroyImmediate(go); }
        }

        /// <summary>The library from the front plaza, the front corner and the far side (library_*.png).</summary>
        /// <summary>EditorBridge: call CampusRx.Editor.Automation.SceneShots.DormTrash → dorm_trash.png (all pieces shown).</summary>
        public static void DormTrash()
        {
            var pieces = Object.FindObjectsByType<CampusRx.Interactions.DormTrash>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            if (pieces.Length == 0) { Debug.LogWarning("[Campus Rx] No DormTrash in the scene."); return; }
            var go = new GameObject("_ShotCam");
            try
            {
                foreach (var p in pieces) p.gameObject.SetActive(true);
                var cam = go.AddComponent<Camera>();
                cam.fieldOfView = 70f; cam.nearClipPlane = 0.05f; cam.farClipPlane = 100f;
                Vector3 c = Vector3.zero;
                foreach (var p in pieces) c += p.transform.position;
                c /= pieces.Length;
                Transform wake = null;
                foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
                    if (t.name == "WakePoint" && (wake == null || (t.position - c).sqrMagnitude < (wake.position - c).sqrMagnitude))
                        wake = t;
                Vector3 eye = wake != null ? wake.position + Vector3.up * 1.6f + (wake.position - c).normalized * 0.8f : c + new Vector3(0f, 1.8f, -2f);
                Shoot(cam, eye, c, "dorm_trash.png");
            }
            finally
            {
                foreach (var p in pieces) p.gameObject.SetActive(false);
                Object.DestroyImmediate(go);
            }
        }

        /// <summary>EditorBridge: call CampusRx.Editor.Automation.SceneShots.DormDoor → dorm_door_*.png (player room, looking at the door).</summary>
        public static void DormDoor()
        {
            Transform wake = null;
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
                if (t.name == "WakePoint") { wake = t; break; }
            if (wake == null) { Debug.LogWarning("[Campus Rx] No WakePoint."); return; }
            var go = new GameObject("_ShotCam");
            try
            {
                var cam = go.AddComponent<Camera>();
                cam.fieldOfView = 70f; cam.nearClipPlane = 0.05f; cam.farClipPlane = 100f;
                PreviewKit.InitSigns();
                var room = wake.parent;
                Vector3 f = room.forward, r = room.right, p = wake.position;
                Shoot(cam, p + Vector3.up * 1.7f - f * 1.5f, p + f * 4f + Vector3.up * 1.1f, "dorm_door_ahead.png");
                Shoot(cam, p + Vector3.up * 1.7f - f * 1.0f - r * 0.6f, p + f * 3.5f + r * 1.0f + Vector3.up * 1.0f, "dorm_door_right.png");
                Shoot(cam, p + Vector3.up * 2.4f - f * 2.5f, p + f * 3f + Vector3.up * 0.8f, "dorm_door_follow.png");
                // From the corridor: the nearest door plate marks the player's door.
                Transform plate = null;
                foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
                    if (t.name.StartsWith("Plate_") && (plate == null || (t.position - p).sqrMagnitude < (plate.position - p).sqrMagnitude)) plate = t;
                if (plate != null)
                {
                    Vector3 q = plate.position;
                    q.y = p.y;
                    Shoot(cam, q + f * 2.0f + r * 3.5f + Vector3.up * 1.6f, q + Vector3.up * 0.9f - r * 1.0f, "dorm_door_corridor.png");
                    Shoot(cam, q + f * 1.6f - r * 4.0f + Vector3.up * 2.0f, q + Vector3.up * 0.6f + r * 3f, "dorm_door_corridor2.png");
                    Shoot(cam, q + f * 0.5f + Vector3.up * 1.6f, q + f * 2.6f + Vector3.up * 2.6f + r * 0.35f, "dorm_door_exit_sign.png");
                }
            }
            finally { Object.DestroyImmediate(go); }
        }

        /// <summary>EditorBridge: call CampusRx.Editor.Automation.SceneShots.DormStairs → dorm_stairs_*.png (player dorm, ground floor to the first landing).</summary>
        public static void DormStairs()
        {
            Transform wake = null;
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
                if (t.name == "WakePoint") { wake = t; break; }
            Transform stairs = null;
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
                if (t.name == "Dorm_Stairs" && (stairs == null || wake == null || (t.position - wake.position).sqrMagnitude < (stairs.position - wake.position).sqrMagnitude)) stairs = t;
            if (stairs == null) { Debug.LogWarning("[Campus Rx] No Dorm_Stairs."); return; }
            var p0 = stairs.Find("StairPath_0").position;
            var p1 = stairs.Find("StairPath_1").position;
            var p2 = stairs.Find("StairPath_2").position;
            var go = new GameObject("_ShotCam");
            try
            {
                var cam = go.AddComponent<Camera>();
                cam.fieldOfView = 75f; cam.nearClipPlane = 0.05f; cam.farClipPlane = 100f;
                Vector3 f = stairs.forward, r = stairs.right;
                Shoot(cam, p0 + f * 2.5f + Vector3.up * 1.6f, p1 + Vector3.up * 0.5f, "dorm_stairs_from_corridor.png");
                Shoot(cam, p0 + f * 1.0f - r * 3.0f + Vector3.up * 1.4f, (p1 + p2) * 0.5f, "dorm_stairs_side.png");
                Shoot(cam, p1 + Vector3.up * 1.6f, p0 + Vector3.up * 0.3f, "dorm_stairs_landing_down.png");
                Shoot(cam, p2 + Vector3.up * 1.6f + f * 0.5f, p1 + Vector3.up * 0.2f, "dorm_stairs_first_floor_down.png");
                var p3 = stairs.Find("StairPath_3").position;
                // third-person views while climbing: camera ~3 m behind and 2 m above the player
                Vector3 midA = Vector3.Lerp(p0, p1, 0.6f), midB = Vector3.Lerp(p2, p3, 0.5f);
                Shoot(cam, midA + f * 3f + Vector3.up * 2.2f, midA - f * 1.5f + Vector3.up * 0.8f, "dorm_stairs_climb_a.png");
                Shoot(cam, p2 - f * 0.5f + Vector3.up * 2.2f, p3 + Vector3.up * 0.8f, "dorm_stairs_turn.png");
                // Probe: what is under a few pixels of that view (temporary mesh colliders on the shell meshes).
                var shell = stairs.parent;
                var temp = new System.Collections.Generic.List<MeshCollider>();
                foreach (var mf in shell.GetComponentsInChildren<MeshFilter>())
                    if (mf.GetComponent<Collider>() == null && mf.sharedMesh != null && mf.sharedMesh.vertexCount > 0)
                        try { var mc = mf.gameObject.AddComponent<MeshCollider>(); if (mc != null) { mc.sharedMesh = mf.sharedMesh; temp.Add(mc); } }
                        catch (System.Exception e) { Debug.LogWarning("[Campus Rx] probe collider: " + e.Message); }
                Physics.SyncTransforms();
                try {
                foreach (var px in new[] { new Vector2(650f, 470f), new Vector2(650f, 490f), new Vector2(560f, 460f), new Vector2(700f, 480f) })
                {
                    var ray = cam.ScreenPointToRay(new Vector3(px.x / 1280f * cam.pixelWidth, (720f - px.y) / 720f * cam.pixelHeight, 0f));
                    var hits = Physics.RaycastAll(ray, 50f).Where(h => h.collider.TryGetComponent<MeshRenderer>(out var m) && m.enabled && h.collider is MeshCollider).OrderBy(h => h.distance).ToArray();
                    if (hits.Length > 0)
                    {
                        var hit = hits[0];
                        var lp = shell.InverseTransformPoint(hit.point);
                        string mat = "?";
                        var mr = hit.collider.GetComponent<MeshRenderer>();
                        var mesh = (hit.collider as MeshCollider)?.sharedMesh;
                        if (mr != null && mesh != null && hit.triangleIndex >= 0)
                            for (int sm = 0, tri = 0; sm < mesh.subMeshCount; sm++)
                            {
                                int n = mesh.GetSubMesh(sm).indexCount / 3;
                                if (hit.triangleIndex < tri + n) { mat = mr.sharedMaterials[Mathf.Min(sm, mr.sharedMaterials.Length - 1)].name; break; }
                                tri += n;
                            }
                        Debug.Log($"[Campus Rx] Probe px {px}: {hit.collider.name} mat {mat} local {lp.x:0.00},{lp.y:0.00},{lp.z:0.00} normal {shell.InverseTransformDirection(hit.normal)}");
                    }
                }
                } catch (System.Exception e) { Debug.LogWarning("[Campus Rx] probe: " + e); }
                foreach (var mc in temp) if (mc != null) Object.DestroyImmediate(mc);
                Debug.Log($"[Campus Rx] Probe cam local {shell.InverseTransformPoint(cam.transform.position)}");
                Shoot(cam, midB - f * 3f + Vector3.up * 2.2f, p3 + Vector3.up * 0.8f, "dorm_stairs_climb_b.png");
                Shoot(cam, p3 + f * 2f + Vector3.up * 2.0f, p3 + Vector3.up * 0.5f + r * 3f, "dorm_stairs_arrive.png");
                // like the player's screenshot: from the ground-floor flight looking up at the flight overhead
                Shoot(cam, Vector3.Lerp(p0, p1, 0.8f) + Vector3.up * 1.4f + f * 0.6f, p2 + Vector3.up * 3.2f - f * 1.0f, "dorm_stairs_overhead.png");
            }
            finally { Object.DestroyImmediate(go); }
        }

        /// <summary>EditorBridge: call CampusRx.Editor.Automation.SceneShots.Clinic → clinic_*.png (校医院 entrance).</summary>
        public static void Clinic()
        {
            var e = GameObject.Find("Clinic_Entrance");
            if (e == null) { Debug.LogWarning("[Campus Rx] No Clinic_Entrance."); return; }
            var go = new GameObject("_ShotCam");
            try
            {
                var cam = go.AddComponent<Camera>();
                UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(cam).renderPostProcessing = true;
                cam.fieldOfView = 60f; cam.nearClipPlane = 0.05f; cam.farClipPlane = 1500f;
                PreviewKit.InitSigns();
                var t = e.transform;
                Shoot(cam, t.position + t.forward * 12f + Vector3.up * 2.2f, t.position + Vector3.up * 2.4f, "clinic_front.png");
                Shoot(cam, t.position + t.forward * 6f + t.right * 5f + Vector3.up * 1.7f, t.position + Vector3.up * 2f, "clinic_angle.png");
                Shoot(cam, t.position + t.forward * 35f + Vector3.up * 6f, t.position + Vector3.up * 5f, "clinic_far.png");
            }
            finally { Object.DestroyImmediate(go); }
        }

        /// <summary>EditorBridge: call CampusRx.Editor.Automation.SceneShots.Parcel → parcel_front / angle / far.png.</summary>
        public static void Parcel()
        {
            Front("ParcelBooth", "parcel", 16f, 2.2f);
            var e = GameObject.Find("ParcelBooth");
            if (e == null) return;
            var go = new GameObject("_ShotCam");
            try
            {
                var cam = go.AddComponent<Camera>();
                cam.fieldOfView = 60f; cam.nearClipPlane = 0.3f; cam.farClipPlane = 1500f;
                PreviewKit.InitSigns();
                var p = e.transform.position;
                // North-up top view (x = east): the booth, G组团 to its east, the river to its west.
                Shoot(cam, p + Vector3.up * 90f + Vector3.back * 0.01f, p, "parcel_top.png");
                // Inside, from the doorway.
                var t = e.transform;
                Shoot(cam, t.position + t.forward * 3.4f + t.right * 2.6f + Vector3.up * 1.6f, t.position - t.forward * 2f - t.right * 1f + Vector3.up * 1.0f, "parcel_inside.png");
            }
            finally { Object.DestroyImmediate(go); }
        }

        /// <summary>Front / angled / far shots of a generated object whose local +Z faces the viewer.</summary>
        static void Front(string objectName, string prefix, float distance, float lookHeight)
        {
            var e = GameObject.Find(objectName);
            if (e == null) { Debug.LogWarning($"[Campus Rx] No {objectName}."); return; }
            var go = new GameObject("_ShotCam");
            try
            {
                var cam = go.AddComponent<Camera>();
                UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(cam).renderPostProcessing = true;
                cam.fieldOfView = 60f; cam.nearClipPlane = 0.05f; cam.farClipPlane = 1500f;
                PreviewKit.InitSigns();
                var t = e.transform;
                Shoot(cam, t.position + t.forward * distance + Vector3.up * 1.8f, t.position + Vector3.up * lookHeight, prefix + "_front.png");
                Shoot(cam, t.position + t.forward * distance * 0.6f + t.right * distance * 0.5f + Vector3.up * 1.7f, t.position + Vector3.up * lookHeight, prefix + "_angle.png");
                Shoot(cam, t.position + t.forward * distance * 3f + Vector3.up * 8f, t.position + Vector3.up * lookHeight, prefix + "_far.png");
            }
            finally { Object.DestroyImmediate(go); }
        }

        /// <summary>EditorBridge: call CampusRx.Editor.Automation.SceneShots.SwanSlipways → swan_slipway_N.png.</summary>
        public static void SwanSlipways()
        {
            var flock = Object.FindAnyObjectByType<CampusRx.Wildlife.SwanFlock>();
            var so = flock != null ? new SerializedObject(flock) : null;
            var routes = so?.FindProperty("shoreRoutes");
            if (routes == null || routes.arraySize == 0) { Debug.LogWarning("[Campus Rx] No swan shore routes."); return; }
            var go = new GameObject("_ShotCam");
            try
            {
                var cam = go.AddComponent<Camera>();
                cam.fieldOfView = 55f; cam.nearClipPlane = 0.05f; cam.farClipPlane = 200f;
                for (int i = 0; i < routes.arraySize; i++)
                {
                    var pts = routes.GetArrayElementAtIndex(i).FindPropertyRelative("points");
                    if (pts.arraySize < 2) continue;
                    Vector3 a = pts.GetArrayElementAtIndex(0).vector3Value, b = pts.GetArrayElementAtIndex(1).vector3Value;
                    Vector3 mid = (a + b) * 0.5f, along = b - a; along.y = 0f;
                    Vector3 side = Vector3.Cross(Vector3.up, along.normalized);
                    Shoot(cam, mid + side * 4f - along.normalized * 2f + Vector3.up * 2.2f, mid, $"swan_slipway_{i}.png");
                }
            }
            finally { Object.DestroyImmediate(go); }
        }

        /// <summary>EditorBridge: call CampusRx.Editor.Automation.SceneShots.ClubStage → club_stage_*.png.</summary>
        public static void ClubStage()
        {
            var go = new GameObject("_ShotCam");
            try
            {
                var cam = go.AddComponent<Camera>();
                UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(cam).renderPostProcessing = true;
                cam.fieldOfView = 60f; cam.nearClipPlane = 0.1f; cam.farClipPlane = 1000f;
                var stage = GameObject.Find("ClubStage");
                if (stage == null) { Debug.LogWarning("[Campus Rx] No ClubStage in the scene."); return; }
                var t = stage.transform;
                Vector3 c = t.position, f = t.forward, r = t.right;
                Shoot(cam, c + f * 14f + Vector3.up * 1.7f, c + Vector3.up * 2.5f, "club_stage_front.png");
                Shoot(cam, c + f * 10f + r * 10f + Vector3.up * 4f, c + Vector3.up * 2f, "club_stage_corner.png");
                Shoot(cam, c + f * 40f + Vector3.up * 30f, c, "club_stage_aerial.png");
            }
            finally { Object.DestroyImmediate(go); }
        }

        /// <summary>操场: aerial and ground views of the track (Track mesh bounds) and the grandstand.</summary>
        /// <summary>EditorBridge: call CampusRx.Editor.Automation.SceneShots.ShopArea → shop_top.png / shop_front.png</summary>
        /// <summary>EditorBridge: call CampusRx.Editor.Automation.SceneShots.DormEntrance → dorm_entry_*.png (lit, as in game).</summary>
        public static void DormEntrance()
        {
            var go = new GameObject("_ShotCam");
            try
            {
                var cam = go.AddComponent<Camera>();
                UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(cam).renderPostProcessing = true;
                cam.fieldOfView = 60f; cam.nearClipPlane = 0.05f; cam.farClipPlane = 1500f;
                PreviewKit.InitSigns();
                foreach (var p in Object.FindObjectsByType<CampusRx.Core.CampusPlace>(FindObjectsSortMode.None))
                {
                    if (p.PlaceId == "gate" || !p.Enterable) continue;
                    var t = p.transform;
                    float hd = 0f;
                    var spec = System.Array.Find(UnityEditor.AssetDatabase.LoadAssetAtPath<CampusRx.Editor.Campus.CampusLayout>(CampusRx.Editor.Campus.OsmCampusBuilder.LayoutPath).buildings, b => b.id == p.PlaceId);
                    if (spec != null) hd = spec.size.y * 0.5f;
                    Vector3 W(float x, float y, float z) => t.TransformPoint(new Vector3(x, y, z));
                    Shoot(cam, W(0f, 1.6f, hd + 5f), W(0f, 1.2f, 0f), $"dorm_entry_{p.PlaceId}_outside.png");
                    Shoot(cam, W(0f, 1.6f, hd - 0.6f), W(spec != null ? spec.size.x * 0.25f : 4f, 1.2f, hd - 3f), $"dorm_entry_{p.PlaceId}_door_right.png");
                    Shoot(cam, W(0f, 1.6f, hd - 0.6f), W(spec != null ? -spec.size.x * 0.25f : -4f, 1.2f, hd - 3f), $"dorm_entry_{p.PlaceId}_door_left.png");
                    Shoot(cam, W(0f, 1.6f, hd - 0.6f), W(0f, 1.2f, -hd), $"dorm_entry_{p.PlaceId}_door_ahead.png");
                    // Third-person view as the player walks in: camera ~4 m behind, 2 m up.
                    Shoot(cam, W(0f, 2.2f, hd + 3.5f), W(0f, 1.0f, hd - 1.5f), $"dorm_entry_{p.PlaceId}_follow_in.png");
                    Shoot(cam, W(0f, 2.2f, hd + 0.5f), W(0f, 1.0f, hd - 4.5f), $"dorm_entry_{p.PlaceId}_follow_lobby.png");
                }
            }
            finally { Object.DestroyImmediate(go); }
        }

        /// <summary>Debug: logs the renderers a ray from the dorm_a door hits (fan of directions), nearest first.</summary>
        public static void ProbeDormDoor()
        {
            CampusRx.Core.CampusPlace dorm = null;
            foreach (var p in Object.FindObjectsByType<CampusRx.Core.CampusPlace>(FindObjectsSortMode.None)) if (p.PlaceId == "dorm_a") dorm = p;
            if (dorm == null) return;
            var spec = System.Array.Find(UnityEditor.AssetDatabase.LoadAssetAtPath<CampusRx.Editor.Campus.CampusLayout>(CampusRx.Editor.Campus.OsmCampusBuilder.LayoutPath).buildings, b => b.id == "dorm_a");
            var t = dorm.transform; float hd = spec.size.y * 0.5f;
            var sb = new System.Text.StringBuilder();
            sb.AppendLine($"root {t.position} spec h-d {hd}");
            foreach (var z in new[] { hd - 1f, hd - 3f, 0f })
            {
                var o = t.TransformPoint(new Vector3(0f, 3f, z));
                foreach (var h in Physics.RaycastAll(o, Vector3.down, 6f).OrderBy(h => h.distance))
                    sb.AppendLine($"  down z{z:0.0}: y {h.point.y:0.000} {h.collider.name} ({h.collider.GetType().Name})");
            }
            var rs = Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None);
            var lobbyPt = t.TransformPoint(new Vector3(0f, 0.04f, hd - 3f));
            foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                if (r.bounds.Contains(lobbyPt) || (r.bounds.min.y < 0.2f && r.bounds.max.y > -0.05f && r.bounds.Contains(new Vector3(lobbyPt.x, r.bounds.center.y, lobbyPt.z)) && r.bounds.size.y < 1f))
                    sb.AppendLine($"  at lobby: {UnityEditor.AnimationUtility.CalculateTransformPath(r.transform, null)} mat {r.sharedMaterial?.name} y {r.bounds.min.y:0.000}..{r.bounds.max.y:0.000}");
            foreach (var mr in t.GetComponentsInChildren<MeshRenderer>(true))
                if (mr.name.Contains("Floor"))
                {
                    var mf = mr.GetComponent<MeshFilter>();
                    sb.AppendLine($"  renderer {mr.name} enabled {mr.enabled} active {mr.gameObject.activeInHierarchy} mat {mr.sharedMaterial?.name} shader {mr.sharedMaterial?.shader.name} mesh {(mf != null && mf.sharedMesh != null ? mf.sharedMesh.vertexCount.ToString() : "null")} bounds {mr.bounds.min.y:0.000}..{mr.bounds.max.y:0.000}");
                }
            foreach (var (label, from, dir) in new[] {
                ("outside->door", new Vector3(0f, 1.2f, hd + 5f), new Vector3(0f, 0f, -1f)),
                ("door->right", new Vector3(0f, 1.6f, hd - 0.6f), new Vector3(spec.size.x * 0.25f, -0.4f, -2.4f)),
                ("door->left", new Vector3(0f, 1.6f, hd - 0.6f), new Vector3(-spec.size.x * 0.25f, -0.4f, -2.4f)),
                ("door->down", new Vector3(0f, 1.6f, hd - 1.5f), new Vector3(0f, -1f, 0f)) })
            {
                var ray = new Ray(t.TransformPoint(from), t.TransformDirection(dir).normalized);
                var hits = new System.Collections.Generic.List<(float, string)>();
                foreach (var r in rs)
                    if (r.enabled && r.gameObject.activeInHierarchy && r.bounds.IntersectRay(ray, out float dist) && dist < 12f)
                        hits.Add((dist, $"{UnityEditor.AnimationUtility.CalculateTransformPath(r.transform, null)} [{r.sharedMaterial?.name}] b={r.bounds.size}"));
                hits.Sort((a, b) => a.Item1.CompareTo(b.Item1));
                sb.AppendLine(label);
                foreach (var h in hits.Take(8)) sb.AppendLine($"  {h.Item1:0.0} {h.Item2}");
            }
            Debug.Log("[Probe]\n" + sb);
        }

        /// <summary>Debug: dorm_a lobby shot with ground / areas / roads hidden.</summary>
        public static void DormLobbyNoGround()
        {
            var hidden = new System.Collections.Generic.List<Renderer>();
            foreach (var n in new[] { "Campus/Ground", "Campus/Areas", "Campus/Roads" })
            {
                var g = GameObject.Find(n);
                if (g == null) continue;
                foreach (var r in g.GetComponentsInChildren<Renderer>()) if (r.enabled) { r.enabled = false; hidden.Add(r); }
            }
            foreach (var r in hidden)
                Debug.Log($"[Probe] {r.name}: {string.Join(", ", System.Array.ConvertAll(r.sharedMaterials, m => m == null ? "null" : $"{m.name} {m.shader.name} q{m.renderQueue} ztest {(m.HasProperty("_ZTest") ? m.GetFloat("_ZTest") : -1)} zwrite {(m.HasProperty("_ZWrite") ? m.GetFloat("_ZWrite") : -1)}"))} layer {r.gameObject.layer} prio {r.rendererPriority} sort {r.sortingOrder}");
            try { DormEntrance(); }
            finally { foreach (var r in hidden) r.enabled = true; }
        }

        /// <summary>Debug: dorm_a lobby shot with the corridor floor mesh lifted 0.3 m.</summary>
        public static void DormLobbyLiftFloor()
        {
            var f = GameObject.Find("Campus/Buildings/文轩苑7号楼/Dorm_Shell/Dorm_dorm_a_M_Dorm_CorridorFloor");
            if (f == null) { Debug.Log("[Probe] no floor"); return; }
            var mesh = f.GetComponent<MeshFilter>().sharedMesh;
            float lo = float.MaxValue; int near0 = 0;
            foreach (var v in mesh.vertices) { lo = Mathf.Min(lo, v.y); if (Mathf.Abs(v.y - 0.075f) < 0.001f) near0++; }
            Debug.Log($"[Probe] floor local {f.transform.localPosition} world {f.transform.position} scale {f.transform.lossyScale} minY {lo} vertsAt0.075 {near0}");
            var p0 = f.transform.position;
            f.transform.position = p0 + Vector3.up * 0.3f;
            try { DormEntrance(); }
            finally { f.transform.position = p0; }
        }

        public static void ShopArea()
        {
            var go = new GameObject("_ShotCam");
            try
            {
                var cam = go.AddComponent<Camera>();
                UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(cam).renderPostProcessing = true;
                cam.fieldOfView = 60f; cam.nearClipPlane = 0.1f; cam.farClipPlane = 1500f;
                PreviewKit.InitSigns();
                var shop = GameObject.Find("CampusShop");
                var track = GameObject.Find("SportsGround/Track");
                CampusRx.Core.CampusPlace dorm = null;
                foreach (var p in Object.FindObjectsByType<CampusRx.Core.CampusPlace>(FindObjectsSortMode.None))
                    if (p.PlaceId == "dorm_a") dorm = p;
                if (shop == null || dorm == null) { Debug.LogWarning("[Campus Rx] ShopArea: no shop / dorm."); return; }
                Vector3 a = dorm.Entrance, s = shop.transform.position;
                Vector3 t = track != null ? track.GetComponent<Renderer>().bounds.center : s;
                Vector3 mid = (a + s + t) / 3f;
                float span = Mathf.Max(Vector3.Distance(a, t), Vector3.Distance(a, s)) * 1.1f + 30f;
                Shoot(cam, mid + Vector3.up * span + Vector3.back * 0.01f, mid, "shop_top.png");
                Shoot(cam, s + shop.transform.forward * 14f + Vector3.up * 4f, s + Vector3.up * 1.5f, "shop_front.png");
            }
            finally { Object.DestroyImmediate(go); }
        }

        public static void SportsGround()
        {
            var go = new GameObject("_ShotCam");
            try
            {
                var cam = go.AddComponent<Camera>();
                UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(cam).renderPostProcessing = true;
                cam.fieldOfView = 60f; cam.nearClipPlane = 0.1f; cam.farClipPlane = 1500f;
                PreviewKit.InitSigns();
                var track = GameObject.Find("SportsGround/Track");
                if (track == null) { Debug.LogWarning("[Campus Rx] No SportsGround/Track in the scene."); return; }
                var b = track.GetComponent<Renderer>().bounds;
                Vector3 c = b.center;
                float size = Mathf.Max(b.size.x, b.size.z);
                Shoot(cam, c + Vector3.up * size * 1.1f + Vector3.back * 0.01f, c, "sports_top.png");
                Shoot(cam, c + new Vector3(size * 0.6f, size * 0.45f, -size * 0.6f), c, "sports_aerial.png");
                var stand = GameObject.Find("SportsGround/Stand");
                if (stand != null)
                {
                    Vector3 s = stand.GetComponent<Renderer>().bounds.center;
                    Vector3 toField = c - s; toField.y = 0f;
                    Vector3 d = toField.normalized;
                    Shoot(cam, s + d * (toField.magnitude * 0.9f) + Vector3.up * 1.7f, s + Vector3.up * 4f, "sports_stand.png");
                    Shoot(cam, s + Vector3.up * 6f, c, "sports_from_stand.png");
                }
                Shoot(cam, c + Vector3.up * 1.7f + Vector3.right * (b.extents.x * 0.85f), c + Vector3.up * 1.2f, "sports_track_level.png");
                var sign = GameObject.Find("SportsGround/Stand_Sign");
                if (sign != null)
                {
                    var tm = sign.GetComponent<TextMesh>();
                    var mr = sign.GetComponent<MeshRenderer>();
                    Debug.Log($"[Campus Rx] Stand sign: text='{tm.text}' size={tm.characterSize} enabled={mr.enabled} mat={(mr.sharedMaterial != null ? mr.sharedMaterial.name : "null")} bounds={mr.bounds} fwd={sign.transform.forward}");
                    Shoot(cam, sign.transform.position - sign.transform.forward * 8f + Vector3.up * 0.5f, sign.transform.position, "sports_sign.png");
                }
            }
            finally { Object.DestroyImmediate(go); }
        }

        /// <summary>Library front with the glass emission forced on (checks the night glow path).</summary>
        public static void LibraryGlowProbe()
        {
            var mats = new[] { "M_Lib_GlassDark", "M_Lib_GlassLight" };
            var saved = new Color[mats.Length];
            var loaded = new Material[mats.Length];
            for (int i = 0; i < mats.Length; i++)
            {
                loaded[i] = AssetDatabase.LoadAssetAtPath<Material>($"Assets/_Project/Art/Materials/{mats[i]}.mat");
                saved[i] = loaded[i].GetColor("_EmissionColor");
                loaded[i].SetColor("_EmissionColor", new Color(3f, 0f, 0f)); loaded[i].EnableKeyword("_EMISSION");
                Debug.Log($"[GlowProbe] {mats[i]} shader={loaded[i].shader.name} emissionKw={loaded[i].IsKeywordEnabled("_EMISSION")}");
            }
            var go = new GameObject("_ShotCam");
            try
            {
                var cam = go.AddComponent<Camera>();
                UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(cam).renderPostProcessing = true;
                cam.fieldOfView = 60f; cam.nearClipPlane = 0.1f; cam.farClipPlane = 1000f;
                foreach (var place in Object.FindObjectsByType<CampusRx.Core.CampusPlace>(FindObjectsSortMode.None))
                {
                    if (place.PlaceId != "library") continue;
                    var t = place.transform;
                    Shoot(cam, t.position + t.forward * 55f + Vector3.up * 1.7f, t.position + Vector3.up * 12f, "library_glowprobe.png");
                    int n = 0;
                    foreach (var r in place.GetComponentsInChildren<Renderer>(true))
                        foreach (var m in r.sharedMaterials)
                            if (m != null && System.Array.IndexOf(loaded, m) >= 0) { n++; Debug.Log($"[GlowProbe] uses: {r.name}"); }
                    Debug.Log($"[GlowProbe] renderers using glass under library: {n}");
                }
            }
            finally
            {
                Object.DestroyImmediate(go);
                for (int i = 0; i < mats.Length; i++) loaded[i].SetColor("_EmissionColor", saved[i]);
            }
        }

        public static void Library()
        {
            var go = new GameObject("_ShotCam");
            try
            {
                var cam = go.AddComponent<Camera>();
                UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(cam).renderPostProcessing = true;
                cam.fieldOfView = 60f; cam.nearClipPlane = 0.1f; cam.farClipPlane = 1000f;
                foreach (var place in Object.FindObjectsByType<CampusRx.Core.CampusPlace>(FindObjectsSortMode.None))
                {
                    if (place.PlaceId != "library") continue;
                    var t = place.transform;
                    Vector3 c = t.position, f = t.forward, r = t.right;
                    Shoot(cam, c + f * 55f + Vector3.up * 1.7f, c + Vector3.up * 12f, "library_front.png");
                    Shoot(cam, c + f * 45f + r * 35f + Vector3.up * 3f, c + Vector3.up * 10f, "library_corner.png");
                    Shoot(cam, c - f * 80f - r * 40f + Vector3.up * 6f, c + Vector3.up * 10f, "library_back.png");
                    Shoot(cam, c + f * 70f + Vector3.up * 40f, c, "library_aerial.png");
                    for (int k = 0; k < 8; k++) // ring from 140 m away: find the across-the-lake view of the photos
                    {
                        var d = Quaternion.Euler(0f, k * 45f, 0f) * f;
                        Shoot(cam, c + d * 140f + Vector3.up * 6f, c + Vector3.up * 10f, $"library_ring_{k}.png");
                    }
                    Shoot(cam, c + Vector3.up * 260f + f * 1f, c, "library_top.png");
                    var hall = GameObject.Find("Reading_Hall");
                    if (hall != null)
                    {
                        var ht = hall.transform; // building-local frame (Props under the library root)
                        var hb = hall.GetComponent<Renderer>().bounds;
                        float floorY = hb.min.y + 0.1f;
                        Vector3 door = ht.TransformPoint(new Vector3(0f, 0f, 0f));
                        Vector3 inDoor = new Vector3(c.x, floorY + 1.4f, c.z) + f * (hb.extents.magnitude * 0.05f);
                        var studyT = ht.parent.Find("StudySeat");
                        var cartT = ht.parent.Find("ReturnCart");
                        Shoot(cam, hb.center + f * (hb.extents.z * 0.0f) + Vector3.up * 0.5f - f * 2f, hb.center - f * 8f, "library_hall_center.png");
                        if (cartT != null) Shoot(cam, cartT.position + cartT.forward * 3.5f + Vector3.up * 1.6f, cartT.position + Vector3.up * 0.6f, "library_hall_cart.png");
                        if (studyT != null) Shoot(cam, studyT.position + studyT.forward * -3f + studyT.right * 2f + Vector3.up * 1.8f, studyT.position + studyT.forward * 2f, "library_hall_study.png");
                        // From just inside the doorway, looking in.
                        var lib = ht.parent.parent;
                        Shoot(cam, lib.TransformPoint(new Vector3(0f, 6.2f, (hb.max - hb.min).z * 0f)) , lib.TransformPoint(new Vector3(-6f, 5.2f, -10f)), "library_hall_entry.png");
                    }
                    var exhibit = GameObject.Find("Exhibition_Hall");
                    if (exhibit != null)
                    {
                        var eb = exhibit.GetComponent<Renderer>().bounds;
                        var mus = exhibit.transform.parent.parent;
                        Shoot(cam, mus.TransformPoint(new Vector3(0f, 2f, mus.GetComponent<CampusRx.Core.CampusPlace>() != null ? 4f : 4f)), mus.TransformPoint(new Vector3(0f, 1.2f, -6f)), "museum_hall.png");
                    }
                    var museum = GameObject.Find("Museum_Exterior");
                    if (museum != null)
                    {
                        var b = museum.GetComponent<Renderer>().bounds;
                        var mf = museum.transform.parent != null ? museum.transform.parent.forward : Vector3.forward;
                        Shoot(cam, b.center + mf * 32f + Vector3.up * 2f + museum.transform.right * 8f, b.center, "library_museum.png");
                    }
                    var pergola = GameObject.Find("Lake_Pergola");
                    if (pergola != null)
                    {
                        var b = pergola.transform.Find("Frames").GetComponent<Renderer>().bounds;
                        Shoot(cam, b.center + new Vector3(14f, 4f, 10f), b.center, "library_pergola.png");
                        Shoot(cam, b.center + Vector3.up * 45f + Vector3.forward * 0.1f, b.center, "library_pergola_top.png");
                        Shoot(cam, b.center + (c - b.center).normalized * -25f + Vector3.up * 8f, c + Vector3.up * 8f, "library_from_pergola.png");
                    }
                }
            }
            finally { Object.DestroyImmediate(go); }
        }

        /// <summary>Bridges from the side and the bank, plus a lake view (water_*.png).</summary>
        public static void Water()
        {
            var go = new GameObject("_ShotCam");
            try
            {
                var cam = go.AddComponent<Camera>();
                UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(cam).renderPostProcessing = true;
                cam.fieldOfView = 55f; cam.nearClipPlane = 0.1f; cam.farClipPlane = 800f;
                var bridges = GameObject.Find("Bridges");
                if (bridges != null)
                    for (int i = 0; i < Mathf.Min(3, bridges.transform.childCount); i++)
                    {
                        var deck = bridges.transform.GetChild(i).Find("Deck");
                        if (deck == null) continue;
                        var b = deck.GetComponent<Renderer>().bounds;
                        var along = b.size.x > b.size.z ? Vector3.right : Vector3.forward;
                        var across = Vector3.Cross(Vector3.up, along);
                        Vector3 c = b.center;
                        Shoot(cam, c + across * (b.size.magnitude * 0.9f + 6f) + along * 3f + Vector3.up * 1.2f, c + Vector3.down * 0.5f, $"water_bridge_{i}.png");
                        Shoot(cam, c + along * (b.extents.magnitude + 5f) + Vector3.up * 1.7f, c + Vector3.up * 1f, $"water_bridge_{i}_deck.png");
                        // Low view along the water towards the arch (the river runs across the deck).
                        Shoot(cam, c + across * 11f + Vector3.up * 0.1f, c + Vector3.down * 0.6f, $"water_bridge_{i}_arch.png");
                    }
                var lake = GameObject.Find("Water_Surface");
                if (lake != null)
                {
                    var b = lake.GetComponent<Renderer>().bounds;
                    // Swan lake from its shore: swans are placed on it.
                    var swans = Object.FindFirstObjectByType<CampusRx.Wildlife.SwanFlock>();
                    if (swans != null && swans.transform.childCount > 0)
                    {
                        var p = swans.transform.GetChild(0).position;
                        Shoot(cam, p + new Vector3(-14f, 2.2f, -10f), p, "water_lake.png");
                    }
                }
            }
            finally { Object.DestroyImmediate(go); }
        }

        /// <summary>Close-ups of one tree of each kind (tree_*.png) to check bark and leaf cards.</summary>
        public static void Trees()
        {
            var go = new GameObject("_ShotCam");
            try
            {
                var cam = go.AddComponent<Camera>();
                UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(cam).renderPostProcessing = true;
                cam.fieldOfView = 55f; cam.nearClipPlane = 0.1f; cam.farClipPlane = 600f;
                foreach (string kind in new[] { "Canopies_", "Cherry_Canopies_", "Cedar_Canopies_", "Osmanthus_Canopies_", "Willow_Canopies_" })
                {
                    MeshFilter best = null;
                    foreach (var mf in Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None))
                        if (mf.name.StartsWith(kind) && mf.sharedMesh != null && mf.sharedMesh.vertexCount > 0 && (best == null || mf.sharedMesh.vertexCount > best.sharedMesh.vertexCount))
                            best = mf;
                    if (best == null) continue;
                    // First card's position ≈ one tree; look at it from 9 m away at eye height.
                    Vector3 p = best.transform.TransformPoint(best.sharedMesh.vertices[0]);
                    Vector3 foot = new Vector3(p.x, 0f, p.z);
                    Shoot(cam, foot + new Vector3(7f, 1.7f, -6f), foot + Vector3.up * 3f, $"tree_{kind.TrimEnd('_').ToLowerInvariant()}.png");
                }
            }
            finally { Object.DestroyImmediate(go); }
        }

        /// <summary>Eye-level views from the player and around a few named places.</summary>
        public static void Views()
        {
            var go = new GameObject("_ShotCam");
            try
            {
                var cam = go.AddComponent<Camera>();
                // Same post-processing as the game camera, so the shots match what the player sees.
                UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(cam).renderPostProcessing = true;
                cam.fieldOfView = 60f; cam.nearClipPlane = 0.1f; cam.farClipPlane = 1000f;
                var player = GameObject.FindWithTag("Player");
                int i = 0;
                if (player != null)
                {
                    var t = player.transform;
                    Shoot(cam, t.position - t.forward * 6f + Vector3.up * 3f, t.position + t.forward * 10f + Vector3.up * 1.5f, $"view_{i++}_player.png");
                    Shoot(cam, t.position + Vector3.up * 60f - t.forward * 60f, t.position + t.forward * 40f, $"view_{i++}_player_high.png");
                }
                var room = GameObject.Find("DormRoom_309");
                var wake = room != null ? room.transform.Find("WakePoint") : null;
                if (wake != null)
                {
                    Vector3 fwd = room.transform.forward; // building door direction
                    Vector3 eye = wake.position + fwd * 1.6f + Vector3.up * 1.55f;
                    Shoot(cam, eye, eye - fwd * 5f + Vector3.down * 0.25f, $"view_{i++}_dorm_room.png");
                    Shoot(cam, wake.position + Vector3.up * 1.5f - fwd * 1.5f, wake.position + Vector3.up * 1.3f + fwd * 3f, $"view_{i++}_dorm_room_door.png");
                }
                // 樱花大道 grove.
                var cherryBounds = new Bounds();
                bool anyCherry = false;
                foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
                    if (r.name.StartsWith("Cherry_Canopies_") && r.GetComponent<MeshFilter>().sharedMesh.vertexCount > 0)
                    {
                        if (!anyCherry) { cherryBounds = r.bounds; anyCherry = true; } else cherryBounds.Encapsulate(r.bounds);
                    }
                if (anyCherry)
                {
                    var c = cherryBounds.center;
                    Shoot(cam, c + new Vector3(-cherryBounds.extents.x * 1.4f, 18f, -cherryBounds.extents.z * 1.4f), c, $"view_{i++}_cherry_grove.png");
                    Shoot(cam, c + new Vector3(-cherryBounds.extents.x * 0.3f, 1.6f, -cherryBounds.extents.z * 1.1f), c + Vector3.up * 2f, $"view_{i++}_cherry_ground.png");
                }
                // Street props and the classroom (scene-sheet restyle checks).
                var props = GameObject.Find("Prop_Colliders");
                if (props != null)
                    foreach (string kind in new[] { "Bench", "Vending", "Bikes" })
                        for (int k = 0; k < props.transform.childCount; k++)
                        {
                            var t = props.transform.GetChild(k);
                            if (t.name != kind) continue;
                            Vector3 basePos = t.position - Vector3.up * t.position.y;
                            Shoot(cam, basePos + t.forward * 4.5f + t.right * 2.5f + Vector3.up * 2.2f, basePos + Vector3.up * 0.7f, $"props_{kind.ToLowerInvariant()}.png");
                            break;
                        }
                // Main gate with the localized school name (signs need Loc, which edit mode has not loaded).
                if (!CampusRx.Core.Loc.IsReady)
                    CampusRx.Core.Loc.Init(AssetDatabase.LoadAssetAtPath<CampusRx.Core.LocalizationConfig>("Assets/_Project/Data/Core/LocalizationConfig.asset"));
                foreach (var sign in Object.FindObjectsByType<CampusRx.UI.WorldSign>(FindObjectsSortMode.None))
                {
                    sign.enabled = false;
                    sign.enabled = true;
                }
                var nameOut = GameObject.Find("SchoolName_Out");
                if (nameOut != null)
                {
                    var g = nameOut.transform.parent;
                    Shoot(cam, g.position - g.forward * 24f + Vector3.up * 1.8f, g.position + g.forward * 8f + Vector3.up * 4f, "props_gate.png");
                }
                var desk = GameObject.Find("Desk_1_1");
                if (desk != null)
                {
                    var t = desk.transform;
                    Vector3 fwd = t.parent != null ? t.parent.forward : Vector3.forward;
                    Shoot(cam, t.position + fwd * 3f + Vector3.up * 1.6f + t.right * 1.5f, t.position - fwd * 6f + Vector3.up * 0.6f, "props_classroom.png");
                }
                foreach (var place in Object.FindObjectsByType<CampusRx.Core.CampusPlace>(FindObjectsSortMode.None))
                {
                    if (i > 10) break;
                    var p = place.Entrance;
                    var away = (p - place.transform.position); away.y = 0f;
                    Shoot(cam, p + away.normalized * 22f + Vector3.up * 9f, place.transform.position + Vector3.up * 4f, $"view_{i++}_{place.PlaceId}.png");
                }
            }
            finally { Object.DestroyImmediate(go); }
        }

        /// <summary>
        /// Every character preset side by side in a scratch scene (front and three-quarter views) →
        /// Temp/EditorBridge/characters_front.png / characters_34.png. Opens a new empty scene.
        /// </summary>
        [MenuItem("Campus Rx/Checks/Render Character Lineup")]
        public static void CharacterLineup()
        {
            UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.DefaultGameObjects,
                UnityEditor.SceneManagement.NewSceneMode.Single);
            var catalog = GreyboxKit.OutfitCatalog();
            var mat = GreyboxKit.CharacterMaterial();
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.transform.localScale = new Vector3(4f, 1f, 2f);
            ground.GetComponent<Renderer>().sharedMaterial = GreyboxKit.LoadOrCreateMaterial("M_Lineup_Ground", new Color(0.93f, 0.89f, 0.82f));
            var sun = Object.FindFirstObjectByType<Light>();
            if (sun != null) sun.transform.rotation = Quaternion.Euler(40f, -30f, 0f);
            int n = catalog.presets.Length;
            float spacing = 1.05f;
            for (int i = 0; i < n; i++)
            {
                var go = new GameObject(catalog.presets[i].id);
                go.transform.position = new Vector3((i - (n - 1) * 0.5f) * spacing, 0f, 0f);
                var rig = go.AddComponent<CampusRx.Characters.CharacterRig>();
                rig.Setup(catalog, mat, catalog.Preset(catalog.presets[i].id), true);
                rig.Build();
            }
            var camGo = new GameObject("_ShotCam");
            try
            {
                var cam = camGo.AddComponent<Camera>();
                cam.fieldOfView = 30f; cam.nearClipPlane = 0.1f; cam.farClipPlane = 100f;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(1f, 0.965f, 0.918f);
                float width = n * spacing;
                float dist = width * 0.5f / Mathf.Tan(15f * Mathf.Deg2Rad) / 2.7f;
                cam.transform.SetPositionAndRotation(new Vector3(0f, 0.75f, dist), Quaternion.LookRotation(new Vector3(0f, 0.62f, 0f) - new Vector3(0f, 0.75f, dist)));
                Render(cam, 2400, 700, "characters_front.png");
                var from = new Vector3(-2.2f, 1.4f, 3.2f);
                var at = new Vector3((0 - (n - 1) * 0.5f) * spacing + 1.6f, 0.65f, 0f);
                cam.fieldOfView = 34f;
                cam.transform.SetPositionAndRotation(at + new Vector3(1.4f, 0.55f, 3.3f), Quaternion.LookRotation(-new Vector3(1.4f, 0.55f, 3.3f)));
                Render(cam, 1600, 900, "characters_34.png");
            }
            finally { Object.DestroyImmediate(camGo); }
            OutfitSetLineup(catalog, mat);
        }

        /// <summary>The two shop sets (小黄龙 / 背带裤) on both leads, front / side / back → Temp/EditorBridge/outfit_new_*.png. Opens a new scene.</summary>
        public static void NewOutfits()
        {
            UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.DefaultGameObjects,
                UnityEditor.SceneManagement.NewSceneMode.Single);
            var catalog = GreyboxKit.OutfitCatalog();
            var mat = GreyboxKit.CharacterMaterial();
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.GetComponent<Renderer>().sharedMaterial = GreyboxKit.LoadOrCreateMaterial("M_Lineup_Ground", new Color(0.93f, 0.89f, 0.82f));
            var sun = Object.FindFirstObjectByType<Light>();
            if (sun != null) sun.transform.rotation = Quaternion.Euler(40f, -30f, 0f);
            var rigs = new List<Transform>();
            var looks = new[] { ("dragon", "player_m", ""), ("dragon", "player_f", ""), ("overalls", "player_m", "hair_middle_part"), ("overalls", "player_f", "hair_middle_part") };
            for (int i = 0; i < looks.Length; i++)
            {
                var (set, preset, hair) = looks[i];
                var look = catalog.Preset(preset);
                System.Array.Find(catalog.sets, x => x.id == set).ApplyTo(look);
                if (hair != "") look.hair = hair;
                var go = new GameObject(set + "_" + preset);
                go.transform.position = new Vector3((i - 1.5f) * 1.1f, 0f, 0f);
                var r = go.AddComponent<CampusRx.Characters.CharacterRig>();
                r.Setup(catalog, mat, look, true);
                r.Build();
                rigs.Add(go.transform);
            }
            var camGo = new GameObject("_ShotCam");
            try
            {
                var cam = camGo.AddComponent<Camera>();
                cam.fieldOfView = 30f; cam.nearClipPlane = 0.1f; cam.farClipPlane = 100f;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(1f, 0.965f, 0.918f);
                cam.transform.SetPositionAndRotation(new Vector3(0f, 0.8f, 5.2f), Quaternion.LookRotation(new Vector3(0f, 0.6f, 0f) - new Vector3(0f, 0.8f, 5.2f)));
                foreach (var (yaw, file) in new[] { (0f, "outfit_new_front.png"), (-70f, "outfit_new_side.png"), (180f, "outfit_new_back.png") })
                {
                    foreach (var t in rigs) t.rotation = Quaternion.Euler(0f, yaw, 0f);
                    Render(cam, 1800, 900, file);
                }
            }
            finally { Object.DestroyImmediate(camGo); }
        }

        /// <summary>Every wardrobe set on the male and female leads → Temp/EditorBridge/characters_sets.png.</summary>
        static void OutfitSetLineup(CampusRx.Characters.OutfitCatalog catalog, Material mat)
        {
            foreach (var rig in Object.FindObjectsByType<CampusRx.Characters.CharacterRig>(FindObjectsSortMode.None))
                Object.DestroyImmediate(rig.gameObject);
            int n = catalog.sets.Length;
            float spacing = 1.05f;
            for (int i = 0; i < n; i++)
                for (int row = 0; row < 2; row++)
                {
                    var look = catalog.Preset(row == 0 ? "player_m" : "player_f");
                    catalog.sets[i].ApplyTo(look);
                    if (row == 1 && (catalog.sets[i].id == "street" || catalog.sets[i].id == "sports")) look.hair = "hair_ponytail_brown";
                    var go = new GameObject(catalog.sets[i].id + "_" + row);
                    go.transform.position = new Vector3((i - (n - 1) * 0.5f) * spacing, 0f, -row * 1.6f);
                    var r = go.AddComponent<CampusRx.Characters.CharacterRig>();
                    r.Setup(catalog, mat, look, true);
                    r.Build();
                }
            var camGo = new GameObject("_ShotCam");
            try
            {
                var cam = camGo.AddComponent<Camera>();
                cam.fieldOfView = 30f; cam.nearClipPlane = 0.1f; cam.farClipPlane = 100f;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(1f, 0.965f, 0.918f);
                float dist = n * spacing * 0.5f / Mathf.Tan(15f * Mathf.Deg2Rad) / 1.9f;
                var from = new Vector3(0f, 2.2f, dist);
                cam.transform.SetPositionAndRotation(from, Quaternion.LookRotation(new Vector3(0f, 0.4f, -0.8f) - from));
                Render(cam, 2400, 1000, "characters_sets.png");
            }
            finally { Object.DestroyImmediate(camGo); }
        }

        /// <summary>Three-quarter aerial of every gameplay building (place_&lt;id&gt;.png), to compare with Reference/ photos.</summary>
        public static void Places()
        {
            var go = new GameObject("_ShotCam");
            try
            {
                var cam = go.AddComponent<Camera>();
                UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(cam).renderPostProcessing = true;
                cam.fieldOfView = 55f; cam.nearClipPlane = 0.1f; cam.farClipPlane = 1500f;
                PreviewKit.InitSigns();
                foreach (var p in Object.FindObjectsByType<CampusRx.Core.CampusPlace>(FindObjectsSortMode.None))
                {
                    var b = new Bounds(p.transform.position, Vector3.one);
                    foreach (var r in p.GetComponentsInChildren<Renderer>()) b.Encapsulate(r.bounds);
                    var out_ = p.Entrance - b.center; out_.y = 0f;
                    if (out_.sqrMagnitude < 0.01f) out_ = Vector3.back;
                    out_.Normalize();
                    float size = Mathf.Max(b.extents.x, b.extents.z, 8f);
                    var side = Vector3.Cross(Vector3.up, out_);
                    Shoot(cam, b.center + (out_ * 1.6f + side * 0.9f) * size + Vector3.up * size * 1.1f, b.center, $"place_{p.PlaceId}.png");
                    // Stand back up to 14 m, but stay in front of whatever is facing the door (hollow OSM shells hide a camera inside them).
                    float back = 14f;
                    if (Physics.Raycast(p.Entrance + out_ * 1.5f + Vector3.up * 2f, out_, out var faceHit, 16f))
                    {
                        back = Mathf.Clamp(faceHit.distance, 4f, 14f);
                        Debug.Log($"[Campus Rx] place {p.PlaceId}: {faceHit.collider.name} ({faceHit.collider.transform.parent?.name}) {faceHit.distance + 1.5f:0.0} m in front of the door");
                    }
                    Shoot(cam, p.Entrance + out_ * back + side * Mathf.Min(4f, back * 0.3f) + Vector3.up * 2f, p.Entrance + Vector3.up * 3f, $"place_{p.PlaceId}_door.png");
                    cam.orthographic = true; cam.orthographicSize = 32f;
                    Shoot(cam, p.Entrance + Vector3.up * 150f + Vector3.back * 0.01f, p.Entrance, $"place_{p.PlaceId}_plan.png");
                    cam.orthographic = false;
                    Shoot(cam, p.Entrance + out_ * 10f + Vector3.up * 26f, p.Entrance + out_ * 6f, $"place_{p.PlaceId}_top.png");
                }
            }
            finally { Object.DestroyImmediate(go); }
        }

        /// <summary>Street-level views of both canteen fronts (canteen_&lt;id&gt;_a/_b.png), using the place's local +Z as the front.</summary>
        public static void Canteens()
        {
            var go = new GameObject("_ShotCam");
            try
            {
                var cam = go.AddComponent<Camera>();
                UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(cam).renderPostProcessing = true;
                cam.fieldOfView = 55f; cam.nearClipPlane = 0.1f; cam.farClipPlane = 1500f;
                PreviewKit.InitSigns();
                int n = 0;
                var all = Object.FindObjectsByType<Transform>(FindObjectsSortMode.None);
                // Both canteens and the walk between them, from above (north up).
                var roots = all.Where(x => x.name == "Stair_Tower" && x.parent != null).Select(x => x.parent.position).ToList();
                if (roots.Count == 2)
                {
                    cam.orthographic = true; cam.orthographicSize = 42f;
                    var mid = (roots[0] + roots[1]) * 0.5f;
                    var rot = Quaternion.LookRotation(Vector3.down, Vector3.forward);
                    cam.transform.SetPositionAndRotation(mid + Vector3.up * 150f, rot);
                    if (!Application.isPlaying) MorningAmbient();
                    Render(cam, 1280, 1280, "canteen_both_plan.png");
                    cam.orthographicSize = 70f;
                    cam.transform.position = mid + Vector3.up * 150f + Vector3.forward * 20f;
                    Render(cam, 1280, 1280, "canteen_area_plan.png");
                    cam.transform.position = mid + Vector3.up * 150f + Vector3.back * 55f;
                    Render(cam, 1280, 1280, "canteen_south_plan.png");
                    cam.orthographic = false;
                    // Due east, so the fronts read square-on.
                    Shoot(cam, mid + new Vector3(95f, 40f, 0f), mid + Vector3.up * 4f, "canteen_far_due_east.png");
                    // Far oblique views from the east (both fronts and the road between).
                    Shoot(cam, mid + new Vector3(85f, 48f, -25f), mid + Vector3.up * 4f, "canteen_far_east.png");
                    Shoot(cam, mid + new Vector3(60f, 32f, 45f), mid + Vector3.up * 4f, "canteen_far_northeast.png");
                    cam.orthographic = false;
                }
                // 第一食堂's east door (side door), straight on.
                foreach (var lintel in all.Where(x => x.name == "SideDoor_Lintel"))
                {
                    var b = lintel.parent;
                    var outward = b.right * Mathf.Sign(lintel.localPosition.x);
                    outward.y = 0f; outward.Normalize();
                    var door = lintel.position; door.y = 0f;
                    var side = Vector3.Cross(Vector3.up, outward);
                    // The east door faces a neighbour a few metres away: look along the walk between them.
                    foreach (float sgn in new[] { 1f, -1f })
                        Shoot(cam, door + outward * 2.6f + side * sgn * 14f + Vector3.up * 1.7f, door + Vector3.up * 2.2f,
                            sgn > 0f ? "canteen_side_door.png" : "canteen_side_door_b.png");
                }
                foreach (var tower in all)
                {
                    if (tower.name != "Stair_Tower" || tower.parent == null) continue;
                    var t = tower.parent;   // the canteen exterior root: local +Z is the front
                    var fwd = t.forward; fwd.y = 0f; fwd.Normalize();
                    var right = Vector3.Cross(Vector3.up, fwd);
                    // The facade: nearest hit on this building's own colliders along a ray from far out in front.
                    Physics.SyncTransforms();
                    var o = t.position + fwd * 80f + Vector3.up * 1.5f;
                    var front = t.position;
                    float best = float.MaxValue;
                    foreach (var h in Physics.RaycastAll(o, -fwd, 80f))
                        if (h.transform.IsChildOf(t) && h.distance < best) { best = h.distance; front = h.point; }
                    front.y = 0f;
                    // Stand back as far as the open ground in front allows (max 22 m).
                    float room = 22f;
                    if (Physics.Raycast(front + fwd * 0.5f + Vector3.up * 1.7f, fwd, out var block, 24f)) room = Mathf.Max(6f, block.distance - 1f);
                    string id = t.name.Replace("/", "_").Replace(" ", "");
                    Debug.Log($"[Campus Rx] canteen root {t.name} front {fwd} face at {front}, room {room:0.0} m");
                    n++;
                    if (t.Find("Wall_Front_L") is Transform wf)
                    {
                        var face = t.TransformPoint(new Vector3(0f, 0f, wf.localPosition.z)); face.y = 0f;
                        float clear = 26f;
                        if (Physics.Raycast(face + fwd * 4f + Vector3.up * 1.7f, fwd, out var hit2, 30f)) clear = Mathf.Max(8f, hit2.distance + 3f);
                        Shoot(cam, face + fwd * clear + right * 3f + Vector3.up * 1.7f, face + Vector3.up * 5.5f, $"canteen_{t.name}_front.png");
                    }
                    // 第二食堂 stair landing and the first-floor door at its top.
                    foreach (var tr in t.GetComponentsInChildren<Transform>(true))
                        if (tr.name == "Stair_Landing")
                        {
                            var lp = tr.position;
                            var inward = Vector3.ProjectOnPlane(t.position - lp, fwd); inward.y = 0f; inward.Normalize();
                            var ground = new Vector3(lp.x, 0f, lp.z);
                            // From the portico floor, beside the flight, looking across at it and up to the landing.
                            Shoot(cam, ground + inward * 6f + fwd * 6f + Vector3.up * 1.6f, ground + fwd * 2.5f + Vector3.up * 2.2f, $"canteen_{t.name}_stair.png");
                            // Standing on the landing, facing the first-floor door.
                            Shoot(cam, lp + Vector3.up * 1.6f + fwd * 1.0f, lp + Vector3.up * 1.4f - fwd * 3f, $"canteen_{t.name}_landing.png");
                            break;
                        }
                    // Oblique views along the street in front, from either side.
                    float back = Mathf.Max(4f, room - 1.5f);
                    Shoot(cam, front + fwd * back - right * 24f + Vector3.up * 1.7f, front + fwd * 12f + Vector3.up * 6f + right * 2f, $"canteen_{n}_a.png");
                    Shoot(cam, front + fwd * back + right * 26f + Vector3.up * 1.7f, front + fwd * 12f + Vector3.up * 6f - right * 2f, $"canteen_{n}_b.png");
                    cam.orthographic = true; cam.orthographicSize = 45f;
                    Shoot(cam, t.position + Vector3.up * 150f + Vector3.back * 0.01f, t.position, $"canteen_{n}_plan.png");
                    cam.orthographic = false;
                }
            }
            finally { Object.DestroyImmediate(go); }
        }

        /// <summary>Close-ups of the dorm facade clutter (AC units, laundry, solar heaters) → clutter_*.png.</summary>
        public static void Clutter()
        {
            var go = new GameObject("_ShotCam");
            try
            {
                var cam = go.AddComponent<Camera>();
                UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(cam).renderPostProcessing = true;
                cam.fieldOfView = 55f; cam.nearClipPlane = 0.1f; cam.farClipPlane = 1500f;
                var other = GameObject.Find("Other_Buildings");
                var player = GameObject.FindWithTag("Player");
                if (other == null || player == null) return;
                var dorms = other.GetComponentsInChildren<MeshRenderer>().Where(r => r.sharedMaterials.Length > 0 && r.sharedMaterials[0] != null && r.sharedMaterials[0].name == "M_Facade_Dorm")
                    .OrderBy(r => (r.bounds.center - player.transform.position).sqrMagnitude).Take(3).ToArray();
                int i = 0;
                foreach (var r in dorms)
                {
                    var b = r.bounds;
                    Vector3 south = new Vector3(b.center.x, 0f, b.min.z);
                    Shoot(cam, south + new Vector3(6f, 7f, -16f), south + Vector3.up * 9f, $"clutter_{i}_facade.png");
                    Shoot(cam, new Vector3(b.center.x - 6f, b.max.y + 9f, b.min.z - 8f), new Vector3(b.center.x, b.max.y, b.center.z), $"clutter_{i}_roof.png");
                    i++;
                }
            }
            finally { Object.DestroyImmediate(go); }
        }

        /// <summary>Every campus banner, switched on for the shot → banner_&lt;name&gt;.png.</summary>
        public static void Banners()
        {
            var root = GameObject.Find("Campus_Banners");
            if (root == null) { Debug.LogWarning("[Campus Rx] No Campus_Banners."); return; }
            var go = new GameObject("_ShotCam");
            try
            {
                var cam = go.AddComponent<Camera>();
                UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(cam).renderPostProcessing = true;
                cam.fieldOfView = 55f; cam.nearClipPlane = 0.1f; cam.farClipPlane = 1500f;
                PreviewKit.InitSigns();
                foreach (Transform b in root.transform)
                {
                    b.gameObject.SetActive(true);
                    Shoot(cam, b.position + b.forward * 11f + Vector3.up * 1.7f, b.position + Vector3.up * 3f, $"banner_{b.name}.png");
                    Shoot(cam, b.position + Vector3.up * 22f + b.forward * 0.5f, b.position, $"banner_{b.name}_top.png");
                    b.gameObject.SetActive(false);
                }
            }
            finally { Object.DestroyImmediate(go); }
        }

        /// <summary>The city outside the wall: metro station with the train in, the viaduct, a high view → outer_*.png.</summary>
        public static void OuterCity()
        {
            var st = GameObject.Find("MetroStation");
            if (st == null) { Debug.LogWarning("[Campus Rx] No MetroStation."); return; }
            var train = Object.FindAnyObjectByType<CampusRx.Core.MetroTrain>(FindObjectsInactive.Include);
            if (train != null) train.DebugArrive();
            var go = new GameObject("_ShotCam");
            try
            {
                var cam = go.AddComponent<Camera>();
                UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(cam).renderPostProcessing = true;
                cam.fieldOfView = 55f; cam.nearClipPlane = 0.1f; cam.farClipPlane = 2500f;
                PreviewKit.InitSigns();
                var p = st.transform.position;
                var toCampus = new Vector3(-p.x, 0f, -p.z).normalized;
                Shoot(cam, p + toCampus * 45f + Vector3.up * 6f, p + Vector3.up * 8f, "outer_station.png");
                Shoot(cam, p + toCampus * 45f + st.transform.forward * 50f + Vector3.up * 2f, p + st.transform.forward * -20f + Vector3.up * 9f, "outer_viaduct.png");
                Shoot(cam, toCampus * -10f + Vector3.up * 60f, p + Vector3.up * 5f, "outer_from_campus.png");
                Shoot(cam, Vector3.up * 1100f + Vector3.back * 1f, Vector3.zero, "outer_top.png");
                var traffic = Object.FindAnyObjectByType<CampusRx.Core.OuterTraffic>(FindObjectsInactive.Include);
                if (traffic != null && traffic.transform.childCount > 3)
                {
                    traffic.DebugPlace();
                    var car = traffic.transform.GetChild(3);
                    Shoot(cam, car.position + car.right * 9f + car.forward * 10f + Vector3.up * 4f, car.position, "outer_cars.png");
                }
            }
            finally { Object.DestroyImmediate(go); }
        }

        /// <summary>解溪河 outside the west wall: three views from inside the campus towards the river → river_&lt;n&gt;.png.</summary>
        public static void River()
        {
            var banks = GameObject.Find("Banks_解溪河");
            if (banks == null || banks.transform.childCount == 0) { Debug.LogWarning("[Campus Rx] No Banks_解溪河."); return; }
            var go = new GameObject("_ShotCam");
            try
            {
                var cam = go.AddComponent<Camera>();
                UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(cam).renderPostProcessing = true;
                cam.fieldOfView = 55f; cam.nearClipPlane = 0.1f; cam.farClipPlane = 1500f;
                int n = banks.transform.childCount;
                for (int i = 1; i <= 3; i++)
                {
                    var p = banks.transform.GetChild(n * i / 8).position; p.y = 0f; // bank walls have no renderer
                    var inward = new Vector3(-p.x, 0f, -p.z).normalized;
                    Shoot(cam, p + inward * 26f + Vector3.up * 12f, p, $"river_{i}.png");
                }
                var mid = banks.transform.GetChild(n / 4);
                var c = mid.position; c.y = 0f;
                Shoot(cam, c + Vector3.up * 90f + new Vector3(-c.x, 0f, -c.z).normalized * 1f, c, "river_top.png");
            }
            finally { Object.DestroyImmediate(go); }
        }

        /// <summary>楼下表白 props switched on → confession_front / high.png.</summary>
        public static void Confession()
        {
            var root = GameObject.Find("DormConfession");
            var props = root != null ? root.transform.Find("DormConfession_Props") : null;
            if (props == null) { Debug.LogWarning("[Campus Rx] No DormConfession."); return; }
            var go = new GameObject("_ShotCam");
            props.gameObject.SetActive(true);
            try
            {
                var cam = go.AddComponent<Camera>();
                UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(cam).renderPostProcessing = true;
                cam.fieldOfView = 50f; cam.nearClipPlane = 0.1f; cam.farClipPlane = 800f;
                var t = root.transform;
                Shoot(cam, t.position + t.forward * 6.5f + Vector3.up * 2.4f, t.position + Vector3.up * 0.6f, "confession_front.png");
                Shoot(cam, t.position + Vector3.up * 16f - t.forward * 0.5f, t.position, "confession_high.png");
            }
            finally { props.gameObject.SetActive(false); Object.DestroyImmediate(go); }
        }

        internal static void Shoot(Camera cam, Vector3 from, Vector3 lookAt, string file)
        {
            cam.transform.SetPositionAndRotation(from, Quaternion.LookRotation(lookAt - from));
            if (!Application.isPlaying) MorningAmbient();
            Render(cam, 1280, 720, file);
        }

        /// <summary>Edit mode has no DayLighting running: give the shot the game's 10:00 ambient probe.</summary>
        static void MorningAmbient()
        {
            var day = AssetDatabase.LoadAssetAtPath<CampusRx.Core.DayLightingConfig>("Assets/_Project/Data/Core/DayLightingConfig.asset");
            if (day == null) return;
            const float t = 10f / 24f;
            CampusRx.Core.TrilightProbe.Apply(day.ambientSky.Evaluate(t), day.ambientEquator.Evaluate(t), day.ambientGround.Evaluate(t));
        }

        static Bounds WorldBounds()
        {
            var ground = GameObject.Find("Campus/Ground");
            if (ground != null && ground.TryGetComponent<Renderer>(out var r))
                return r.bounds;
            return new Bounds(Vector3.zero, new Vector3(400f, 10f, 400f));
        }

        static void Render(Camera cam, int w, int h, string file)
        {
            var rt = new RenderTexture(w, h, 24);
            var prev = RenderTexture.active;
            try
            {
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                tex.Apply();
                Directory.CreateDirectory(Dir);
                File.WriteAllBytes(Path.Combine(Dir, file), tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                Debug.Log($"[Campus Rx] Shot: Temp/EditorBridge/{file}");
            }
            finally
            {
                cam.targetTexture = null;
                RenderTexture.active = prev;
                Object.DestroyImmediate(rt);
            }
        }
    }
}
