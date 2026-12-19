using CampusRx.Weather;
using UnityEditor;
using UnityEngine;

namespace CampusRx.Editor.Campus
{
    /// <summary>
    /// 天气: rain particles (stretched streaks in a box over the player), the rain audio source, an umbrella over the
    /// player's head, and the <see cref="WeatherService"/> on Game Systems. Config in Data/Core/WeatherConfig.asset.
    /// </summary>
    internal static class WeatherSetup
    {
        const string ConfigPath = GreyboxKit.Root + "/Data/Core/WeatherConfig.asset";
        const string RainMaterialPath = GreyboxKit.Root + "/Art/Materials/M_Rain.mat";

        public static void Build(CampusGameplayBuilder.Result systems)
        {
            var config = GreyboxKit.LoadOrCreate<WeatherConfig>(ConfigPath);
            var host = systems.systems;

            var rainGo = new GameObject("Rain");
            rainGo.transform.SetParent(host.transform, false);
            var ps = rainGo.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = true;
            main.duration = 5f;
            main.startLifetime = 1.1f;
            main.startSpeed = 14f;
            main.startSize = 0.03f;
            main.startColor = new Color(0.80f, 0.85f, 0.92f, 0.45f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 4000;
            main.gravityModifier = 0.3f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(36f, 0.5f, 36f);
            shape.rotation = new Vector3(90f, 0f, 0f); // emit downwards
            var emission = ps.emission;
            emission.rateOverTime = 0f;
            var r = rainGo.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.lengthScale = 6f;
            r.velocityScale = 0.03f;
            r.sharedMaterial = RainMaterial();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;

            var audioGo = new GameObject("Rain Audio");
            audioGo.transform.SetParent(host.transform, false);
            var audio = audioGo.AddComponent<AudioSource>();
            audio.playOnAwake = false;
            audio.loop = true;
            audio.spatialBlend = 0f;
            audio.volume = 0f;

            var umbrella = BuildUmbrella(systems);
            var weather = host.AddComponent<WeatherService>();
            weather.Configure(systems.session, config, Object.FindAnyObjectByType<CampusRx.Core.DayLighting>(),
                host.GetComponent<CampusRx.Shop.ShopService>(), ps, audio, umbrella);
            EditorUtility.SetDirty(weather);

            // Wet paving in the rain (darker, glossier); grass barely.
            var wet = host.AddComponent<WetSurfaces>();
            var entries = new System.Collections.Generic.List<WetSurfaces.Entry>();
            void Wet(string name, float smooth, float darken)
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>($"{GreyboxKit.Root}/Art/Materials/{name}.mat");
                if (m != null) entries.Add(new WetSurfaces.Entry { material = m, wetSmoothness = smooth, wetDarken = darken });
                else Debug.LogWarning($"[Campus Rx] Wet surfaces: {name} not found.");
            }
            Wet("M_Road_Asphalt", 0.6f, 0.62f);
            Wet("M_Grey_Path", 0.55f, 0.72f);
            Wet("M_Grey_Area_parking", 0.58f, 0.68f);
            Wet("M_Grey_Area_stadium", 0.5f, 0.75f);
            Wet("M_Grey_Ground", 0.15f, 0.88f);
            wet.Configure(entries.ToArray());
            EditorUtility.SetDirty(wet);

            // NPC umbrellas: an inactive template under the spawner, copied onto NPCs at runtime.
            var spawner = Object.FindAnyObjectByType<CampusRx.NPC.NpcSpawner>();
            if (spawner != null)
            {
                var template = BuildUmbrellaModel(spawner.transform, "Umbrella_Template");
                template.transform.localPosition = new Vector3(0.18f, 0f, 0.05f);
                template.transform.localRotation = Quaternion.Euler(0f, 0f, -6f);
                GreyboxKit.SetRef(spawner, "umbrellaTemplate", template);
                GreyboxKit.SetRef(spawner, "weatherConfig", config);
                EditorUtility.SetDirty(spawner);
            }
            var radio = Object.FindAnyObjectByType<CampusRx.UI.CampusBroadcast>();
            if (radio != null) { GreyboxKit.SetRef(radio, "weather", weather); EditorUtility.SetDirty(radio); }
        }

        static Material RainMaterial()
        {
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(RainMaterialPath);
            if (mat == null)
            {
                mat = new Material(shader) { name = "M_Rain" };
                AssetDatabase.CreateAsset(mat, RainMaterialPath);
            }
            mat.shader = shader;
            // Transparent, alpha blended, no depth write.
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 0f);
            mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_ZWrite", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            mat.SetColor("_BaseColor", new Color(0.85f, 0.9f, 1f, 0.5f));
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>A navy folding umbrella held over the player's head (hidden until it rains).</summary>
        static GameObject BuildUmbrella(CampusGameplayBuilder.Result systems)
        {
            var player = systems.session != null ? systems.session.Player : null;
            if (player == null) return null;
            var root = BuildUmbrellaModel(player, "Umbrella").transform;
            root.localPosition = new Vector3(0.18f, 0f, 0.05f);
            root.localRotation = Quaternion.Euler(0f, 0f, -6f);
            return root.gameObject;
        }

        static GameObject BuildUmbrellaModel(Transform parent, string name)
        {
            var canopy = GreyboxKit.LoadOrCreateMaterial("M_Umbrella_Canopy", new Color(0.22f, 0.30f, 0.52f));
            var shaft = GreyboxKit.LoadOrCreateMaterial("M_Prop_Metal", new Color(0.25f, 0.27f, 0.28f));
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);
            // Sized for the Q-style characters (head top about 1.4 m): hand at ~0.55 m, canopy just above the hair.
            GreyboxKit.LocalBlock(root, "Shaft", new Vector3(0f, 1.1f, 0f), new Vector3(0.022f, 1.1f, 0.022f), shaft, collider: false);
            // Canopy: a shallow dome of twelve overlapping panels sloping down from the tip.
            const int panels = 12;
            for (int i = 0; i < panels; i++)
            {
                float yaw = i * 360f / panels;
                var panel = GreyboxKit.LocalBlock(root, "Panel_" + i, Vector3.zero, new Vector3(0.34f, 0.015f, 0.56f), canopy, collider: false).transform;
                panel.localRotation = Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(22f, 0f, 0f);
                panel.localPosition = Quaternion.Euler(0f, yaw, 0f) * new Vector3(0f, 1.62f - 0.28f * Mathf.Sin(22f * Mathf.Deg2Rad), 0.28f * Mathf.Cos(22f * Mathf.Deg2Rad));
            }
            GreyboxKit.LocalBlock(root, "Tip", new Vector3(0f, 1.67f, 0f), new Vector3(0.03f, 0.07f, 0.03f), shaft, collider: false);
            GreyboxKit.LocalBlock(root, "Handle", new Vector3(0f, 0.56f, 0f), new Vector3(0.035f, 0.1f, 0.035f), shaft, collider: false);
            root.gameObject.SetActive(false);
            return root.gameObject;
        }
    }
}
