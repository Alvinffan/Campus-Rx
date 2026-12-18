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
            var canopy = GreyboxKit.LoadOrCreateMaterial("M_Umbrella_Canopy", new Color(0.22f, 0.30f, 0.52f));
            var shaft = GreyboxKit.LoadOrCreateMaterial("M_Prop_Metal", new Color(0.25f, 0.27f, 0.28f));
            var root = new GameObject("Umbrella").transform;
            root.SetParent(player, false);
            root.localPosition = new Vector3(0.18f, 0f, 0.05f);
            root.localRotation = Quaternion.Euler(0f, 0f, -6f);
            GreyboxKit.LocalBlock(root, "Shaft", new Vector3(0f, 1.25f, 0f), new Vector3(0.025f, 1.3f, 0.025f), shaft, collider: false);
            // Canopy: a shallow dome of eight panels.
            for (int i = 0; i < 8; i++)
            {
                var panel = GreyboxKit.LocalBlock(root, "Panel_" + i, Vector3.zero, new Vector3(0.62f, 0.02f, 0.5f), canopy, collider: false).transform;
                float yaw = i * 45f;
                panel.localRotation = Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(0f, 0f, 0f) * Quaternion.Euler(-14f, 0f, 0f);
                panel.localPosition = Quaternion.Euler(0f, yaw, 0f) * new Vector3(0f, 1.86f, 0.36f);
            }
            GreyboxKit.LocalBlock(root, "Tip", new Vector3(0f, 1.95f, 0f), new Vector3(0.04f, 0.08f, 0.04f), shaft, collider: false);
            root.gameObject.SetActive(false);
            return root.gameObject;
        }
    }
}
