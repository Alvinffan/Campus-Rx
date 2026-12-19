using System.IO;
using CampusRx.Core;
using CampusRx.Interactions;
using CampusRx.Phone;
using CampusRx.Player;
using CampusRx.UI;
using UnityEditor;
using UnityEngine;

namespace CampusRx.Editor.Campus
{
    /// <summary>Adds the phone (service + view), roll call, and renders the campus map image the phone's map app shows.</summary>
    internal static class PhoneSetup
    {
        const string DataDir = GreyboxKit.Root + "/Data";
        const string MapPath = GreyboxKit.Root + "/Art/UI/CampusMap.png";
        const int MapResolution = 2048;

        public static void Build(CampusGameplayBuilder.Context ctx, CampusGameplayBuilder.Result systems)
        {
            var phoneConfig = GreyboxKit.LoadOrCreate<PhoneConfig>($"{DataDir}/Phone/PhoneConfig.asset");
            var rollCallConfig = GreyboxKit.LoadOrCreate<RollCallConfig>($"{DataDir}/Interactions/RollCallConfig.asset");
            var hudStyle = GreyboxKit.LoadOrCreate<HudStyle>($"{DataDir}/UI/HudStyle.asset");
            var save = systems.systems.GetComponent<SaveService>();

            RenderMap(ctx, phoneConfig);

            var service = systems.systems.AddComponent<PhoneService>();
            GreyboxKit.SetRef(service, "session", systems.session);
            GreyboxKit.SetRef(service, "config", phoneConfig);
            GreyboxKit.SetRef(service, "saveService", save);

            var rollCall = systems.systems.AddComponent<RollCallService>();
            rollCall.Configure(systems.session, save, service, rollCallConfig);
            EditorUtility.SetDirty(rollCall);

            var viewGo = new GameObject("Phone");
            var view = viewGo.AddComponent<PhoneView>();
            view.Configure(systems.session, service, phoneConfig, hudStyle, save, ctx.inputActions);
            // Full-screen campus map (M / Enter on the phone's map app): pick a place or a point to navigate to.
            var bigMap = systems.systems.AddComponent<CampusRx.UI.MapView>();
            bigMap.Configure(systems.session, phoneConfig, GreyboxKit.LoadOrCreate<CampusRx.UI.MapViewConfig>(GreyboxKit.Root + "/Data/UI/MapViewConfig.asset"));
            EditorUtility.SetDirty(bigMap);
            view.SetBigMap(bigMap);
            EditorUtility.SetDirty(view);

            var camInput = Object.FindAnyObjectByType<ThirdPersonCameraInput>();
            if (camInput != null)
                GreyboxKit.SetRef(camInput, "session", systems.session);
            AssetDatabase.SaveAssets();
        }

        /// <summary>Top-down orthographic render of the campus (no player) into Art/UI/CampusMap.png.</summary>
        static void RenderMap(CampusGameplayBuilder.Context ctx, PhoneConfig config)
        {
            var ground = ctx.campusRoot.Find("Ground");
            if (ground == null || !ground.TryGetComponent<Renderer>(out var groundRenderer))
                return;
            var b = groundRenderer.bounds;
            float half = Mathf.Max(b.extents.x, b.extents.z) - 25f; // trim the empty margin around the walls
            var centre = new Vector2(b.center.x, b.center.z);

            // Painted campus map (roads, water, buildings) when the OSM builder left a sketch; else a photo from above.
            if (MapPainter.Pending != null)
            {
                var painted = MapPainter.Paint(MapPainter.Pending, centre - Vector2.one * half, centre + Vector2.one * half, MapResolution);
                MapPainter.Pending = null;
                GreyboxKit.EnsureFolder(Path.GetDirectoryName(MapPath).Replace('\\', '/'));
                File.WriteAllBytes(MapPath, painted.EncodeToPNG());
                Object.DestroyImmediate(painted);
                ImportMap(config, centre, half);
                return;
            }
            bool playerWasActive = ctx.player != null && ctx.player.activeSelf;
            if (ctx.player != null) ctx.player.SetActive(false);
            var camGo = new GameObject("_MapCam");
            var rt = new RenderTexture(MapResolution, MapResolution, 24);
            var prev = RenderTexture.active;
            try
            {
                var cam = camGo.AddComponent<Camera>();
                cam.orthographic = true;
                cam.orthographicSize = half;
                cam.transform.SetPositionAndRotation(new Vector3(centre.x, 300f, centre.y), Quaternion.Euler(90f, 0f, 0f));
                cam.nearClipPlane = 1f;
                cam.farClipPlane = 600f;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.82f, 0.84f, 0.80f);
                cam.targetTexture = rt;
                bool fogWas = RenderSettings.fog;
                RenderSettings.fog = false; // exponential fog would wash out a view from this high up
                cam.Render();
                RenderSettings.fog = fogWas;
                RenderTexture.active = rt;
                var tex = new Texture2D(MapResolution, MapResolution, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, MapResolution, MapResolution), 0, 0);
                tex.Apply();
                GreyboxKit.EnsureFolder(Path.GetDirectoryName(MapPath).Replace('\\', '/'));
                File.WriteAllBytes(MapPath, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
            }
            finally
            {
                RenderTexture.active = prev;
                Object.DestroyImmediate(camGo);
                Object.DestroyImmediate(rt);
                if (ctx.player != null) ctx.player.SetActive(playerWasActive);
            }

            ImportMap(config, centre, half);
        }

        static void ImportMap(PhoneConfig config, Vector2 centre, float half)
        {
            AssetDatabase.ImportAsset(MapPath, ImportAssetOptions.ForceUpdate);
            if (AssetImporter.GetAtPath(MapPath) is TextureImporter importer)
            {
                importer.textureType = TextureImporterType.Default;
                importer.mipmapEnabled = false;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.maxTextureSize = MapResolution;
                importer.SaveAndReimport();
            }
            config.mapTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(MapPath);
            config.mapWorldMin = centre - Vector2.one * half;
            config.mapWorldMax = centre + Vector2.one * half;
            EditorUtility.SetDirty(config);
        }
    }
}
