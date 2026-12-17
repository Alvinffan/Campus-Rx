using System.IO;
using UnityEditor;
using UnityEngine;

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
                Render(cam, 2048, 2048, "map_top.png");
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
                cam.fieldOfView = 60f; cam.nearClipPlane = 0.1f; cam.farClipPlane = 1000f;
                var player = GameObject.FindWithTag("Player");
                int i = 0;
                if (player != null)
                {
                    var t = player.transform;
                    Shoot(cam, t.position - t.forward * 6f + Vector3.up * 3f, t.position + t.forward * 10f + Vector3.up * 1.5f, $"view_{i++}_player.png");
                    Shoot(cam, t.position + Vector3.up * 60f - t.forward * 60f, t.position + t.forward * 40f, $"view_{i++}_player_high.png");
                }
                var room = GameObject.Find("DormRoom_404");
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

        static void Shoot(Camera cam, Vector3 from, Vector3 lookAt, string file)
        {
            cam.transform.SetPositionAndRotation(from, Quaternion.LookRotation(lookAt - from));
            Render(cam, 1280, 720, file);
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
