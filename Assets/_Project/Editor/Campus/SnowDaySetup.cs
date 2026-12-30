using System.IO;
using System.Linq;
using CampusRx.Core;
using CampusRx.Events;
using CampusRx.Weather;
using UnityEditor;
using UnityEngine;

namespace CampusRx.Editor.Campus
{
    /// <summary>
    /// 初雪: snowflake particles over the player, snowmen beside the main doors, the snowball-fight corner by the
    /// player's dorm (two snow walls, three classmates, a pile of snowballs, your own snowman hidden until you build it)
    /// and the <see cref="SnowDay"/> service on Game Systems. Lawns / paving get covered at runtime (materials listed here).
    /// </summary>
    internal static class SnowDaySetup
    {
        const string ConfigPath = GreyboxKit.Root + "/Data/Weather/SnowDayConfig.asset";
        const string TexFolder = GreyboxKit.Root + "/Art/Textures/Weather";
        const string SnowTexPath = TexFolder + "/T_Snow.png";
        const string FlakeTexPath = TexFolder + "/T_Snowflake.png";
        const string FlakeMatPath = GreyboxKit.Root + "/Art/Materials/M_Snowflake.mat";
        static readonly string[] SnowmanPlaces = { "dorm_a", "dorm_b", "teaching", "library", "canteen_1", "canteen_2", "lab", "museum" };

        public static void Build(Transform env, CampusGameplayBuilder.Result systems)
        {
            var host = systems.systems;
            var weather = host.GetComponent<WeatherService>();
            var view = host.GetComponent<HomeBreakView>();
            var exams = host.GetComponent<CampusRx.Exams.FinalExamService>();
            if (weather == null || view == null || exams == null) { Debug.LogWarning("[Campus Rx] Snow day: needs WeatherService, HomeBreakView and FinalExamService."); return; }
            GreyboxKit.EnsureFolder(GreyboxKit.Root + "/Data/Weather");
            var config = GreyboxKit.LoadOrCreate<SnowDayConfig>(ConfigPath);
            var snowTex = SnowTexture();
            var flakeMat = FlakeMaterial();

            var places = Object.FindObjectsByType<CampusPlace>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            var root = new GameObject("SnowDay").transform;
            root.SetParent(env, false);
            var props = new GameObject("SnowDay_Props").transform;
            props.SetParent(root, false);
            var white = GreyboxKit.LoadOrCreateMaterial("M_Snowman", new Color(0.95f, 0.96f, 0.99f));
            var confession = env.Find("DormConfession");

            int snowmen = 0;
            foreach (var id in SnowmanPlaces)
            {
                var place = places.FirstOrDefault(p => p.PlaceId == id);
                if (place == null) continue;
                var spot = OpenSpot(place, 0.9f, 5f, 18f, null);
                if (spot == null) continue;
                var p = spot.Value;
                float yaw = Quaternion.LookRotation(place.Entrance - p.pos).eulerAngles.y + Random.Range(-40f, 40f);
                Snowman(props, "Snowman_" + id, p.pos, yaw, Random.Range(0.85f, 1.15f), snowmen % 3, white);
                snowmen++;
            }

            GameObject mine = null;
            GameObject[] throwers = null;
            SnowFightSpot fightSpot = null;
            var dorm = places.FirstOrDefault(p => p.PlaceId == "dorm_a");
            var fight = dorm != null ? OpenSpot(dorm, 2.6f, 7f, 26f, confession) : null;
            if (fight != null)
            {
                var f = new GameObject("SnowFight").transform;
                f.SetParent(props, false);
                f.SetPositionAndRotation(fight.Value.pos, fight.Value.rot);
                GreyboxKit.LocalBlock(f, "Wall_A", new Vector3(-1.4f, 0.3f, 1.6f), new Vector3(1.7f, 0.6f, 0.45f), white);
                GreyboxKit.LocalBlock(f, "Wall_B", new Vector3(1.5f, 0.25f, -1.5f), new Vector3(1.5f, 0.5f, 0.45f), white);
                for (int i = 0; i < 7; i++)
                    Ball(f, "Snowball_" + i, new Vector3(-1.0f + (i % 4) * 0.22f, 0.09f + (i / 4) * 0.15f, 1.15f + (i % 2) * 0.1f), 0.18f, white);
                throwers = new[]
                {
                    GreyboxKit.PlaceCharacter(f, "Roommate_1", new Vector3(-1.3f, 0f, 2.2f), 180f, "roommate_grinder"),
                    GreyboxKit.PlaceCharacter(f, "Roommate_2", new Vector3(1.6f, 0f, -2.2f), 10f, "roommate_foodie"),
                    GreyboxKit.PlaceCharacter(f, "Roommate_3", new Vector3(2.3f, 0f, 1.0f), 240f, "roommate_slacker"),
                };
                mine = Snowman(f, "Snowman_Mine", new Vector3(-2.4f, 0f, -1.6f), 30f, 1.05f, 0, white);
                mine.SetActive(false);
                var spotGo = new GameObject("SnowFightSpot");
                spotGo.transform.SetParent(f, false);
                spotGo.transform.localPosition = new Vector3(0f, 0.05f, 0f);
                fightSpot = spotGo.AddComponent<SnowFightSpot>();
            }
            else Debug.LogWarning("[Campus Rx] Snow day: no clear ground by dorm_a for the snowball fight.");

            var flakes = Flakes(host.transform, flakeMat);
            SnowDay.Surface S(string name, bool tex, Color c, float smooth)
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>($"{GreyboxKit.Root}/Art/Materials/{name}.mat");
                if (m == null) { Debug.LogWarning($"[Campus Rx] Snow day: {name} not found."); return null; }
                return new SnowDay.Surface { material = m, snowTexture = tex, color = c, smoothness = smooth };
            }
            var snowWhite = new Color(0.97f, 0.98f, 1f);
            var covers = new[]
            {
                S("M_Grey_Ground", true, snowWhite, 0.3f),
                S("M_Grey_Area_grass", true, snowWhite, 0.3f),
                S("M_Grey_Area_scrub", true, snowWhite, 0.3f),
                S("M_Grey_Area_wood", true, snowWhite, 0.3f),
                S("M_Grey_Area_pitch", true, snowWhite, 0.3f),
                S("M_Grey_Path", false, new Color(0.9f, 0.91f, 0.93f), 0.45f),
                S("M_Road_Asphalt", false, new Color(0.72f, 0.72f, 0.74f), 0.55f),
            }.Where(x => x != null).ToArray();

            var snow = host.GetComponent<SnowDay>() ?? host.AddComponent<SnowDay>();
            snow.Configure(systems.session, config, exams, Object.FindAnyObjectByType<CampusRx.Phone.PhoneService>(), host.GetComponent<SaveService>(),
                weather, view, flakes, props.gameObject, mine, env.Find("Grass")?.gameObject, snowTex, covers);
            EditorUtility.SetDirty(snow);
            if (throwers != null)
            {
                var cat = GreyboxKit.OutfitCatalog();
                snow.SetRoommates(throwers.Select(t => t.GetComponentInChildren<CampusRx.Characters.CharacterRig>(true)).ToArray(),
                    new[] { cat.Preset("roommate_grinder"), cat.Preset("roommate_foodie"), cat.Preset("roommate_slacker") },
                    new[] { cat.Preset("roommate_f_grinder"), cat.Preset("roommate_f_foodie"), cat.Preset("roommate_f_slacker") });
            }
            weather.SetSnow(snow);
            EditorUtility.SetDirty(weather);
            if (fightSpot != null)
            {
                fightSpot.Configure(snow);
                var point = new GameObject("Point").transform;
                point.SetParent(fightSpot.transform, false);
                point.localPosition = new Vector3(0f, 0f, -0.8f);
                GreyboxKit.SetRef(fightSpot, "interactionPoint", point);
                EditorUtility.SetDirty(fightSpot);
            }
            props.gameObject.SetActive(false);
            Debug.Log($"[Campus Rx] Snow day: {snowmen} snowmen, fight corner {(fight != null ? fight.Value.pos.ToString() : "none")}, {covers.Length} covered materials.");
        }

        /// <summary>Clear lawn near a place's door: nothing within <paramref name="half"/>, open sky above, away from <paramref name="avoid"/>.</summary>
        static (Vector3 pos, Quaternion rot)? OpenSpot(CampusPlace place, float half, float rMin, float rMax, Transform avoid)
        {
            var outDir = place.Entrance - place.Inside; outDir.y = 0f;
            outDir = outDir.sqrMagnitude > 0.01f ? outDir.normalized : Vector3.forward;
            float[] angles = { 40f, -40f, 60f, -60f, 80f, -80f, 25f, -25f, 100f, -100f, 120f, -120f };
            for (float r = rMin; r <= rMax; r += 1.5f)
                foreach (var a in angles)
                {
                    var dir = Quaternion.Euler(0f, a, 0f) * outDir;
                    var c = place.Entrance + dir * r;
                    c.y = place.Entrance.y;
                    var rot = Quaternion.LookRotation(-dir);
                    if (avoid != null && (avoid.position - c).sqrMagnitude < 10f * 10f) continue;
                    if (Physics.CheckBox(c + Vector3.up * 1.1f, new Vector3(half, 1f, half), rot, ~0, QueryTriggerInteraction.Ignore)) continue;
                    bool open = true;
                    foreach (var o in new[] { Vector3.zero, new Vector3(half, 0f, half), new Vector3(-half, 0f, half), new Vector3(half, 0f, -half), new Vector3(-half, 0f, -half) })
                        if (!Physics.Raycast(c + rot * o + Vector3.up * 60f, Vector3.down, out var hit, 80f, ~0, QueryTriggerInteraction.Ignore) || hit.point.y > 0.5f) { open = false; break; }
                    if (!open) continue;
                    if (Physics.Raycast(c + Vector3.up * 60f, Vector3.down, out var g, 80f, ~0, QueryTriggerInteraction.Ignore)) c.y = g.point.y;
                    return (c, rot);
                }
            return null;
        }

        static GameObject Snowman(Transform parent, string name, Vector3 pos, float yaw, float scale, int style, Material white)
        {
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);
            root.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
            root.localScale = Vector3.one * scale;
            var coal = GreyboxKit.LoadOrCreateMaterial("M_Snowman_Coal", new Color(0.08f, 0.08f, 0.09f));
            var carrot = GreyboxKit.LoadOrCreateMaterial("M_Snowman_Carrot", new Color(0.93f, 0.45f, 0.1f));
            var twig = GreyboxKit.LoadOrCreateMaterial("M_Snowman_Twig", new Color(0.33f, 0.22f, 0.13f));
            Material[] scarves =
            {
                GreyboxKit.LoadOrCreateMaterial("M_Snowman_ScarfRed", new Color(0.78f, 0.12f, 0.14f)),
                GreyboxKit.LoadOrCreateMaterial("M_Snowman_ScarfBlue", new Color(0.18f, 0.36f, 0.68f)),
                GreyboxKit.LoadOrCreateMaterial("M_Snowman_ScarfGreen", new Color(0.16f, 0.52f, 0.32f)),
            };
            Ball(root, "Base", new Vector3(0f, 0.4f, 0f), 0.86f, white);
            Ball(root, "Body", new Vector3(0f, 0.98f, 0f), 0.62f, white);
            Ball(root, "Head", new Vector3(0f, 1.42f, 0f), 0.42f, white);
            Ball(root, "EyeL", new Vector3(-0.08f, 1.47f, 0.18f), 0.055f, coal);
            Ball(root, "EyeR", new Vector3(0.08f, 1.47f, 0.18f), 0.055f, coal);
            for (int i = 0; i < 3; i++) Ball(root, "Button_" + i, new Vector3(0f, 0.86f + i * 0.13f, 0.3f - Mathf.Abs(i - 1) * 0.02f), 0.06f, coal);
            var nose = GreyboxKit.LocalBlock(root, "Nose", new Vector3(0f, 1.41f, 0.27f), new Vector3(0.05f, 0.05f, 0.2f), carrot, collider: false).transform;
            nose.localRotation = Quaternion.Euler(-6f, 0f, 0f);
            var scarf = GreyboxKit.LocalBlock(root, "Scarf", new Vector3(0f, 1.24f, 0f), new Vector3(0.46f, 0.08f, 0.46f), scarves[style % scarves.Length], collider: false).transform;
            scarf.localRotation = Quaternion.Euler(0f, 45f, 0f);
            var tail = GreyboxKit.LocalBlock(root, "ScarfTail", new Vector3(0.14f, 1.1f, 0.2f), new Vector3(0.09f, 0.26f, 0.03f), scarves[style % scarves.Length], collider: false).transform;
            tail.localRotation = Quaternion.Euler(0f, 0f, 12f);
            for (int s = -1; s <= 1; s += 2)
            {
                var arm = GreyboxKit.LocalBlock(root, s < 0 ? "ArmL" : "ArmR", new Vector3(s * 0.48f, 1.1f, 0f), new Vector3(0.5f, 0.035f, 0.035f), twig, collider: false).transform;
                arm.localRotation = Quaternion.Euler(0f, 0f, s * 28f);
            }
            if (style == 1)
            {
                var hat = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                Object.DestroyImmediate(hat.GetComponent<Collider>());
                hat.name = "Bucket";
                hat.transform.SetParent(root, false);
                hat.transform.localPosition = new Vector3(0f, 1.68f, 0f);
                hat.transform.localScale = new Vector3(0.3f, 0.09f, 0.3f);
                hat.GetComponent<MeshRenderer>().sharedMaterial = scarves[1];
            }
            var col = root.gameObject.AddComponent<CapsuleCollider>();
            col.center = new Vector3(0f, 0.8f, 0f);
            col.radius = 0.42f;
            col.height = 1.6f;
            return root.gameObject;
        }

        static void Ball(Transform parent, string name, Vector3 localPos, float diameter, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = Vector3.one * diameter;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        }

        static ParticleSystem Flakes(Transform host, Material mat)
        {
            var go = new GameObject("Snowfall");
            go.transform.SetParent(host, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = true;
            main.duration = 5f;
            main.startLifetime = 9f;
            main.startSpeed = 1.3f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.12f);
            main.startColor = new Color(1f, 1f, 1f, 0.9f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 9000;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(40f, 0.5f, 40f);
            shape.rotation = new Vector3(90f, 0f, 0f);
            var emission = ps.emission;
            emission.rateOverTime = 0f;
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.5f;
            noise.frequency = 0.25f;
            noise.scrollSpeed = 0.2f;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return ps;
        }

        static Material FlakeMaterial()
        {
            var tex = FlakeTexture();
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(FlakeMatPath);
            if (mat == null) { mat = new Material(shader) { name = "M_Snowflake" }; AssetDatabase.CreateAsset(mat, FlakeMatPath); }
            mat.shader = shader;
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 0f);
            mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_ZWrite", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            mat.SetTexture("_BaseMap", tex);
            mat.SetColor("_BaseColor", Color.white);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Texture2D FlakeTexture()
        {
            if (!File.Exists(FlakeTexPath))
            {
                GreyboxKit.EnsureFolder(TexFolder);
                const int N = 32;
                var t = new Texture2D(N, N, TextureFormat.RGBA32, false);
                for (int y = 0; y < N; y++)
                    for (int x = 0; x < N; x++)
                    {
                        float d = new Vector2(x + 0.5f - N / 2f, y + 0.5f - N / 2f).magnitude / (N / 2f);
                        float a = Mathf.Clamp01(1f - d);
                        t.SetPixel(x, y, new Color(1f, 1f, 1f, a * a * (3f - 2f * a)));
                    }
                File.WriteAllBytes(FlakeTexPath, t.EncodeToPNG());
                Object.DestroyImmediate(t);
                AssetDatabase.ImportAsset(FlakeTexPath);
                var imp = (TextureImporter)AssetImporter.GetAtPath(FlakeTexPath);
                imp.alphaIsTransparency = true;
                imp.wrapMode = TextureWrapMode.Clamp;
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(FlakeTexPath);
        }

        /// <summary>Tiling snow: near-white with soft blue-grey hollows and a few glints.</summary>
        static Texture2D SnowTexture()
        {
            if (!File.Exists(SnowTexPath))
            {
                GreyboxKit.EnsureFolder(TexFolder);
                const int N = 256;
                var t = new Texture2D(N, N, TextureFormat.RGB24, true);
                var rng = new System.Random(1230);
                for (int y = 0; y < N; y++)
                    for (int x = 0; x < N; x++)
                    {
                        float n = 0f, amp = 0.5f, f = 4f;
                        for (int o = 0; o < 4; o++, amp *= 0.5f, f *= 2f)
                            n += amp * Periodic(x / (float)N, y / (float)N, f);
                        float k = 0.9f + 0.1f * n;
                        var c = new Color(0.9f * k, 0.93f * k, 0.98f * k);
                        if (rng.NextDouble() < 0.004) c = new Color(1f, 1f, 1f);
                        t.SetPixel(x, y, c);
                    }
                t.Apply();
                File.WriteAllBytes(SnowTexPath, t.EncodeToPNG());
                Object.DestroyImmediate(t);
                AssetDatabase.ImportAsset(SnowTexPath);
                var imp = (TextureImporter)AssetImporter.GetAtPath(SnowTexPath);
                imp.wrapMode = TextureWrapMode.Repeat;
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(SnowTexPath);
        }

        /// <summary>Tileable value noise in [0,1] (frequency f cells across the tile).</summary>
        static float Periodic(float u, float v, float f)
        {
            int fi = Mathf.RoundToInt(f);
            float x = u * fi, y = v * fi;
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float tx = x - x0, ty = y - y0;
            tx = tx * tx * (3f - 2f * tx); ty = ty * ty * (3f - 2f * ty);
            float H(int a, int b) { a = ((a % fi) + fi) % fi; b = ((b % fi) + fi) % fi; uint h = (uint)(a * 73856093 ^ b * 19349663 ^ fi * 83492791); h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15; return (h & 0xffff) / 65535f; }
            return Mathf.Lerp(Mathf.Lerp(H(x0, y0), H(x0 + 1, y0), tx), Mathf.Lerp(H(x0, y0 + 1), H(x0 + 1, y0 + 1), tx), ty);
        }
    }
}
