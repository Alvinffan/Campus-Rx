using System.Collections.Generic;
using System.IO;
using System.Linq;
using CampusRx.Events;
using CampusRx.Exploration;
using UnityEditor;
using UnityEngine;

namespace CampusRx.Editor.Campus
{
    /// <summary>
    /// 樱花季: the <see cref="CherrySeason"/> service, the cherry crowns it re-dresses (blossom ↔ leaves), falling petals,
    /// four photo spots (<see cref="CherryPhotoSpot"/>: 樱花大道 sign, a bench, a pink photo frame, a petal carpet) and
    /// visitors with cameras in the grove. Run after ExplorationSetup (the "cherry" photo set is appended to an older
    /// CollectibleConfig if missing). Text: cherry.csv.
    /// </summary>
    internal static class CherrySeasonSetup
    {
        const string ConfigPath = GreyboxKit.Root + "/Data/Events/CherrySeasonConfig.asset";
        const string PetalTexturePath = GreyboxKit.Root + "/Art/Textures/T_CherryPetal.png";
        const string PetalMaterialPath = GreyboxKit.Root + "/Art/Materials/M_CherryPetal.mat";

        static readonly string[] VisitorPresets =
        {
            "visitor_a", "visitor_b", "visitor_d", "visitor_c", // weekdays: the first four
            "visitor_b", "visitor_a", "student_sample", "visitor_d", "lab_partner", "visitor_a", "visitor_c", "senpai_piano",
        };

        public static void Build(Transform env, CampusGameplayBuilder.Result systems, Vector2 centre2, float radius)
        {
            var config = GreyboxKit.LoadOrCreate<CherrySeasonConfig>(ConfigPath);
            var host = systems.systems;
            var collect = host.GetComponent<CollectibleService>();
            if (collect == null) { Debug.LogWarning("[Campus Rx] Cherry season: no CollectibleService."); return; }
            DroneSetup.EnsurePhotoSet(collect.Config, config.photoSetId);

            var trees = env.Find("Trees");
            var crowns = trees != null
                ? trees.GetComponentsInChildren<Renderer>(true).Where(r => r.name.StartsWith("Cherry_Canopies_")).ToArray()
                : new Renderer[0];
            var tm = TreeKit.LoadMaterials();
            Physics.SyncTransforms();

            var root = new GameObject("CherrySeason").transform;
            root.SetParent(env, false);
            var centre = Ground(new Vector3(centre2.x, 0f, centre2.y));
            root.position = centre;
            var props = new GameObject("Cherry_SeasonProps").transform;
            props.SetParent(root, false);

            BuildPetals(props, radius);

            // Photo spots: one per entry, spread round the grove on free ground.
            var set = collect.Config.Find(config.photoSetId);
            var ids = set != null ? set.entries.Select(e => e.id).ToArray() : new string[0];
            var used = new List<Vector3>();
            var wood = GreyboxKit.LoadOrCreateMaterial("M_Cherry_Wood", new Color(0.45f, 0.30f, 0.20f));
            var pink = GreyboxKit.LoadOrCreateMaterial("M_Cherry_Frame", new Color(0.95f, 0.55f, 0.68f));
            var white = GreyboxKit.LoadOrCreateMaterial("M_Cherry_Plate", new Color(0.97f, 0.95f, 0.92f));
            var carpet = GreyboxKit.LoadOrCreateMaterial("M_Cherry_Carpet", new Color(0.98f, 0.78f, 0.84f));
            for (int i = 0; i < ids.Length; i++)
            {
                float angle = 30f + i * 360f / ids.Length;
                var at = FreeSpot(centre, angle, radius * 0.55f, used);
                used.Add(at);
                var spot = new GameObject("CherryPhoto_" + ids[i]).transform;
                spot.SetParent(props, false);
                spot.position = at;
                spot.rotation = Quaternion.LookRotation(Flat(centre - at));
                switch (ids[i])
                {
                    case "avenue":
                        GreyboxKit.LocalBlock(spot, "Post", new Vector3(0.9f, 0.8f, 0f), new Vector3(0.1f, 1.6f, 0.1f), wood, collider: false);
                        GreyboxKit.LocalBlock(spot, "Board", new Vector3(0.9f, 1.55f, 0f), new Vector3(1.3f, 0.42f, 0.06f), white, collider: false);
                        CanteenExterior.Sign(spot, "Board_Text", "cherry.sign.avenue", new Vector3(0.9f, 1.55f, -0.04f), 0f, 0.22f, new Color(0.75f, 0.25f, 0.4f), sans: true);
                        break;
                    case "bench":
                        GreyboxKit.LocalBlock(spot, "Seat", new Vector3(0f, 0.45f, 1.1f), new Vector3(1.6f, 0.07f, 0.45f), wood, collider: true);
                        GreyboxKit.LocalBlock(spot, "Back", new Vector3(0f, 0.8f, 1.32f), new Vector3(1.6f, 0.4f, 0.05f), wood, collider: false);
                        GreyboxKit.LocalBlock(spot, "LegL", new Vector3(-0.7f, 0.22f, 1.1f), new Vector3(0.07f, 0.44f, 0.4f), white, collider: false);
                        GreyboxKit.LocalBlock(spot, "LegR", new Vector3(0.7f, 0.22f, 1.1f), new Vector3(0.07f, 0.44f, 0.4f), white, collider: false);
                        break;
                    case "frame":
                    {
                        // A big pink 打卡 frame to stand in, facing out of the grove.
                        float w = 2.2f, h = 2.4f, t = 0.14f;
                        GreyboxKit.LocalBlock(spot, "FrameL", new Vector3(-w * 0.5f, h * 0.5f, 1.2f), new Vector3(t, h, t), pink, collider: false);
                        GreyboxKit.LocalBlock(spot, "FrameR", new Vector3(w * 0.5f, h * 0.5f, 1.2f), new Vector3(t, h, t), pink, collider: false);
                        GreyboxKit.LocalBlock(spot, "FrameTop", new Vector3(0f, h, 1.2f), new Vector3(w + t, t * 2.5f, t), pink, collider: false);
                        GreyboxKit.LocalBlock(spot, "FrameBottom", new Vector3(0f, 0.05f, 1.2f), new Vector3(w + t, 0.1f, t), pink, collider: false);
                        CanteenExterior.Sign(spot, "Frame_Text", "cherry.sign.frame", new Vector3(0f, h, 1.2f - t * 0.6f), 0f, 0.24f, Color.white, sans: true);
                        break;
                    }
                    case "petals":
                    {
                        var go = GreyboxKit.LocalBlock(spot, "PetalCarpet", new Vector3(0f, 0.012f, 1.4f), new Vector3(3.2f, 0.01f, 3.2f), carpet, collider: false);
                        go.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                        break;
                    }
                }
                // Every spot: a little 拍照打卡 plate on a post.
                GreyboxKit.LocalBlock(spot, "SpotPost", new Vector3(-0.9f, 0.5f, 0f), new Vector3(0.06f, 1f, 0.06f), wood, collider: false);
                GreyboxKit.LocalBlock(spot, "SpotPlate", new Vector3(-0.9f, 1.05f, 0f), new Vector3(0.55f, 0.3f, 0.04f), pink, collider: false);
                CanteenExterior.Sign(spot, "SpotPlate_Text", "cherry.sign.spot", new Vector3(-0.9f, 1.05f, -0.03f), 0f, 0.11f, Color.white, sans: true);
                var ps = spot.gameObject.AddComponent<CherryPhotoSpot>();
                photoSpots.Add((ps, ids[i]));
            }

            // Visitors, always parented outside the season props (they are switched on their own).
            var crowd = new GameObject("Cherry_Visitors").transform;
            crowd.SetParent(root, false);
            var rng = new System.Random(417);
            var visitors = new List<GameObject>();
            for (int i = 0; i < VisitorPresets.Length; i++)
            {
                float angle = i * 137.5f + (float)rng.NextDouble() * 20f;
                float r = radius * (0.25f + 0.55f * (float)rng.NextDouble());
                var at = FreeSpot(centre, angle, r, used);
                used.Add(at);
                var local = root.InverseTransformPoint(at);
                float yaw = (float)rng.NextDouble() * 360f;
                var v = GreyboxKit.PlaceCharacter(crowd, "Cherry_Visitor_" + i, local, yaw, VisitorPresets[i]);
                if (v != null) { v.SetActive(false); visitors.Add(v); }
            }

            var service = host.GetComponent<CherrySeason>() ?? host.AddComponent<CherrySeason>();
            service.Configure(systems.session, config, Object.FindAnyObjectByType<CampusRx.Phone.PhoneService>(),
                host.GetComponent<CampusRx.Core.SaveService>(), host.GetComponent<CampusRx.Exams.FinalExamService>(),
                crowns, tm.blossom, tm.broad, props.gameObject, visitors.ToArray(), root,
                systems.session != null ? systems.session.Player : null);
            EditorUtility.SetDirty(service);
            foreach (var (ps, id) in photoSpots) { ps.Configure(service, collect, id); EditorUtility.SetDirty(ps); }
            photoSpots.Clear();
            props.gameObject.SetActive(false);
            Debug.Log($"[Campus Rx] Cherry season: {crowns.Length} cherry crowns, {ids.Length} photo spots, {visitors.Count} visitors.");
        }

        static readonly List<(CherryPhotoSpot, string)> photoSpots = new List<(CherryPhotoSpot, string)>();

        /// <summary>Walkable ground near the polar point, clear of trunks and of earlier spots.</summary>
        static Vector3 FreeSpot(Vector3 centre, float angleDeg, float r, List<Vector3> used)
        {
            for (int k = 0; k < 24; k++)
            {
                float a = (angleDeg + k * 17f) * Mathf.Deg2Rad;
                float rr = r * (1f - 0.03f * k);
                var p = Ground(centre + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * rr);
                if (used.Any(u => (u - p).sqrMagnitude < 3.2f * 3.2f)) continue;
                bool blocked = false;
                foreach (var c in Physics.OverlapSphere(p + Vector3.up * 1f, 1.1f))
                    if (!c.isTrigger && c.name != "Ground" && !(c is TerrainCollider) && c.bounds.size.y > 0.5f && c.bounds.max.y > p.y + 0.4f)
                    { blocked = true; break; }
                if (!blocked) return p;
            }
            return Ground(centre + new Vector3(Mathf.Cos(angleDeg * Mathf.Deg2Rad), 0f, Mathf.Sin(angleDeg * Mathf.Deg2Rad)) * r);
        }

        static Vector3 Flat(Vector3 v) { v.y = 0f; return v.sqrMagnitude < 1e-4f ? Vector3.forward : v.normalized; }

        static Vector3 Ground(Vector3 p)
        {
            if (Physics.Raycast(new Vector3(p.x, 60f, p.z), Vector3.down, out var hit, 120f)) return new Vector3(p.x, hit.point.y, p.z);
            return new Vector3(p.x, 0f, p.z);
        }

        static void BuildPetals(Transform parent, float radius)
        {
            var go = new GameObject("Cherry_Petals");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, 5f, 0f);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.duration = 10f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(7f, 10f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.07f, 0.12f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.82f, 0.88f), new Color(1f, 0.92f, 0.95f));
            main.gravityModifier = 0.012f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 900;
            main.prewarm = true;
            var emission = ps.emission;
            emission.rateOverTime = 90f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(radius * 1.8f, 2.5f, radius * 1.8f);
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(0.25f, 0.6f);
            vel.y = new ParticleSystem.MinMaxCurve(-0.35f, -0.2f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.15f, 0.2f);
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.35f;
            noise.frequency = 0.4f;
            noise.quality = ParticleSystemNoiseQuality.Low;
            var rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-2f, 2f);
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.sharedMaterial = PetalMaterial();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            ps.Play();
        }

        static Material PetalMaterial()
        {
            var tex = PetalTexture();
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(PetalMaterialPath);
            if (mat == null)
            {
                mat = new Material(shader) { name = "M_CherryPetal" };
                AssetDatabase.CreateAsset(mat, PetalMaterialPath);
            }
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
            mat.SetColor("_BaseColor", new Color(1f, 0.9f, 0.93f, 0.95f));
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>A 64 px single petal: soft oval with a notch at the tip, pale pink to white at the base.</summary>
        static Texture2D PetalTexture()
        {
            var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(PetalTexturePath);
            if (existing != null) return existing;
            const int n = 64;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = (x + 0.5f) / n * 2f - 1f, v = (y + 0.5f) / n * 2f - 1f;
                    float e = u * u / 0.42f + v * v / 0.85f;                  // oval
                    float notch = Mathf.Clamp01(1f - (u * u * 14f + (v - 0.95f) * (v - 0.95f) * 9f)); // cut at the top
                    float a = Mathf.Clamp01((1f - e) * 6f) * (1f - notch);
                    var c = Color.Lerp(new Color(1f, 1f, 1f), new Color(1f, 0.72f, 0.8f), (v + 1f) * 0.5f);
                    c.a = a;
                    px[y * n + x] = c;
                }
            tex.SetPixels(px);
            tex.Apply();
            GreyboxKit.EnsureFolder(Path.GetDirectoryName(PetalTexturePath).Replace('\\', '/'));
            File.WriteAllBytes(PetalTexturePath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(PetalTexturePath);
            var imp = (TextureImporter)AssetImporter.GetAtPath(PetalTexturePath);
            imp.alphaIsTransparency = true;
            imp.mipmapEnabled = true;
            imp.wrapMode = TextureWrapMode.Clamp;
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(PetalTexturePath);
        }
    }
}
