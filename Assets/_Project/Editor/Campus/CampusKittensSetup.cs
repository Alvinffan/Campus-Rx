using CampusRx.Core;
using CampusRx.Events;
using UnityEditor;
using UnityEngine;

namespace CampusRx.Editor.Campus
{
    /// <summary>
    /// 校园猫生小猫: on open lawn near the library door, a cardboard box with an old towel and three kittens, a water
    /// bowl and a hand-written 「猫协 · 请勿带走」 sign; the KittenBox interaction in front. Inactive until CampusKittens
    /// switches it on (one week each spring semester).
    /// </summary>
    internal static class CampusKittensSetup
    {
        const float PropScale = 1.6f;
        const string ConfigPath = GreyboxKit.Root + "/Data/Events/CampusKittensConfig.asset";
        const string WildlifePath = GreyboxKit.Root + "/Data/Wildlife/WildlifeConfig.asset";

        public static void Build(Transform env, CampusGameplayBuilder.Result systems)
        {
            var go = systems.systems;
            var view = go.GetComponent<HomeBreakView>();
            var exams = go.GetComponent<CampusRx.Exams.FinalExamService>();
            if (view == null || exams == null) { Debug.LogWarning("[Campus Rx] Kittens: needs HomeBreakView and FinalExamService."); return; }
            CampusPlace library = null;
            foreach (var p in Object.FindObjectsByType<CampusPlace>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (p.PlaceId == "library") library = p;
            if (library == null) { Debug.LogWarning("[Campus Rx] Kittens: no library place."); return; }

            var outDir = library.Entrance - library.Inside; outDir.y = 0f;
            outDir = outDir.sqrMagnitude > 0.01f ? outDir.normalized : Vector3.forward;
            Vector3? spot = null;
            // Off to one side of the steps, on grass: clear 2.4 m square, open sky, not on a path.
            for (float r = 9f; r <= 30f && spot == null; r += 1.5f)
                foreach (float a in new[] { 55f, -55f, 75f, -75f, 40f, -40f, 95f, -95f })
                {
                    var c = library.Entrance + Quaternion.Euler(0f, a, 0f) * outDir * r;
                    if (Physics.CheckBox(c + Vector3.up * 0.9f, new Vector3(1.8f, 0.8f, 1.8f), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore)) continue;
                    if (!Physics.Raycast(c + Vector3.up * 60f, Vector3.down, out var hit, 80f, ~0, QueryTriggerInteraction.Ignore) || hit.point.y > 0.5f) continue;
                    if (!hit.collider.name.Contains("Ground")) continue; // lawn, not a paved path or plaza
                    spot = new Vector3(c.x, hit.point.y, c.z);
                    break;
                }
            if (spot == null) { Debug.LogWarning("[Campus Rx] Kittens: no clear lawn near the library."); return; }

            var root = new GameObject("CampusKittens").transform;
            root.SetParent(env, false);
            var toPath = library.Entrance - spot.Value; toPath.y = 0f;
            root.SetPositionAndRotation(spot.Value, Quaternion.LookRotation(toPath.sqrMagnitude > 0.01f ? toPath.normalized : Vector3.forward)); // box front faces the library path
            var props = new GameObject("CampusKittens_Props").transform;
            props.SetParent(root, false);
            props.localScale = Vector3.one * PropScale; // the whole box scene ×1.6: readable from the path, kittens ≈ 2/3 of an adult cat

            var card = GreyboxKit.LoadOrCreateMaterial("M_Kitten_Cardboard", new Color(0.66f, 0.5f, 0.32f));
            var towel = GreyboxKit.LoadOrCreateMaterial("M_Kitten_Towel", new Color(0.86f, 0.78f, 0.64f));
            var bowl = GreyboxKit.LoadOrCreateMaterial("M_Kitten_Bowl", new Color(0.3f, 0.55f, 0.8f));
            var board = GreyboxKit.LoadOrCreateMaterial("M_Kitten_Sign", new Color(0.97f, 0.96f, 0.92f));
            var stake = GreyboxKit.LoadOrCreateMaterial("M_Kitten_Stake", new Color(0.45f, 0.33f, 0.22f));
            // Open cardboard box (0.8 × 0.6 m, 0.32 m high) with flaps folded out.
            float bw = 0.8f, bd = 0.6f, bh = 0.2f, t = 0.02f; // low sides: the kittens' heads show over them
            GreyboxKit.LocalBlock(props, "Box_Bottom", new Vector3(0f, 0.01f, 0f), new Vector3(bw, t, bd), card, collider: true);
            GreyboxKit.LocalBlock(props, "Box_Front", new Vector3(0f, bh * 0.5f, bd * 0.5f), new Vector3(bw, bh, t), card, collider: false);
            GreyboxKit.LocalBlock(props, "Box_Back", new Vector3(0f, bh * 0.5f, -bd * 0.5f), new Vector3(bw, bh, t), card, collider: false);
            GreyboxKit.LocalBlock(props, "Box_Left", new Vector3(-bw * 0.5f, bh * 0.5f, 0f), new Vector3(t, bh, bd), card, collider: false);
            GreyboxKit.LocalBlock(props, "Box_Right", new Vector3(bw * 0.5f, bh * 0.5f, 0f), new Vector3(t, bh, bd), card, collider: false);
            foreach (var (pos, rot, size) in new[]
            {
                (new Vector3(0f, bh + 0.08f, -bd * 0.5f - 0.1f), new Vector3(55f, 0f, 0f), new Vector3(bw, 0.26f, t)),
                (new Vector3(-bw * 0.5f - 0.08f, bh + 0.06f, 0f), new Vector3(0f, 0f, 60f), new Vector3(t, 0.22f, bd)),
            })
            {
                var flap = GreyboxKit.LocalBlock(props, "Box_Flap", pos, size, card, collider: false);
                flap.transform.localRotation = Quaternion.Euler(rot);
            }
            GreyboxKit.LocalBlock(props, "Towel", new Vector3(0f, 0.05f, 0f), new Vector3(bw - 0.06f, 0.06f, bd - 0.06f), towel, collider: false);
            GreyboxKit.LocalBlock(props, "Towel_Fold", new Vector3(bw * 0.5f - 0.02f, bh - 0.02f, 0.05f), new Vector3(0.05f, 0.04f, bd - 0.2f), towel, collider: false);
            var water = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Object.DestroyImmediate(water.GetComponent<Collider>());
            water.name = "Bowl";
            water.transform.SetParent(props, false);
            water.transform.localPosition = new Vector3(bw * 0.5f + 0.35f, 0.03f, 0.25f);
            water.transform.localScale = new Vector3(0.2f, 0.03f, 0.2f);
            water.GetComponent<MeshRenderer>().sharedMaterial = bowl;

            // Kittens: three cats at 0.42 scale curled on the towel (CampusKittens animates them).
            var wild = AssetDatabase.LoadAssetAtPath<CampusRx.Wildlife.WildlifeConfig>(WildlifePath);
            var kittens = new Transform[3];
            var rng = new System.Random(31);
            Vector3[] at = { new Vector3(-0.2f, 0.08f, 0.05f), new Vector3(0.05f, 0.08f, -0.1f), new Vector3(0.24f, 0.08f, 0.08f) };
            float[] yaw = { 35f, 160f, -80f };
            for (int i = 0; i < 3; i++)
            {
                Material coat = wild != null && wild.catCoats != null && wild.catCoats.Length > 0 ? wild.catCoats[rng.Next(wild.catCoats.Length)] : card;
                var k = CampusRx.Wildlife.AnimalBodies.Cat(props, coat, wild != null && wild.catDetail != null ? wild.catDetail : coat);
                k.name = "Kitten_" + i;
                k.localPosition = at[i];
                k.localRotation = Quaternion.Euler(0f, yaw[i], 0f);
                k.localScale = Vector3.one * 0.42f;
                foreach (var c in k.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
                kittens[i] = k;
            }

            // Hand-written sign on a stake behind the box.
            GreyboxKit.LocalBlock(props, "Sign_Stake", new Vector3(0f, 0.45f, -bd * 0.5f - 0.25f), new Vector3(0.04f, 0.9f, 0.04f), stake, collider: false);
            GreyboxKit.LocalBlock(props, "Sign_Board", new Vector3(0f, 0.82f, -bd * 0.5f - 0.22f), new Vector3(0.62f, 0.34f, 0.02f), board, collider: false);
            var sign = CanteenExterior.Sign(props, "Sign_Text", "kitten.sign", new Vector3(0f, 0.82f, -bd * 0.5f - 0.205f), 180f, 0.1f, new Color(0.15f, 0.15f, 0.18f));
            var signSo = new SerializedObject(sign.GetComponent<CampusRx.UI.WorldSign>());
            signSo.FindProperty("maxWidth").floatValue = 0.56f;
            signSo.ApplyModifiedPropertiesWithoutUndo();

            var service = go.GetComponent<CampusKittens>() ?? go.AddComponent<CampusKittens>();
            service.Configure(systems.session, GreyboxKit.LoadOrCreate<CampusKittensConfig>(ConfigPath), exams,
                Object.FindAnyObjectByType<CampusRx.Phone.PhoneService>(), view, go.GetComponent<SaveService>(), props.gameObject, kittens);
            EditorUtility.SetDirty(service);

            var spotGo = new GameObject("KittenBox");
            spotGo.transform.SetParent(props, false);
            spotGo.transform.localPosition = new Vector3(0f, 0.05f, bd * 0.5f + 0.4f);
            var box = spotGo.AddComponent<KittenBox>();
            box.Configure(service);
            var point = new GameObject("Point").transform;
            point.SetParent(spotGo.transform, false);
            point.localPosition = new Vector3(0f, 0f, 0.3f);
            GreyboxKit.SetRef(box, "interactionPoint", point);
            EditorUtility.SetDirty(box);
            props.gameObject.SetActive(false);
            Debug.Log($"[Campus Rx] Kitten box placed at {root.position}.");
        }
    }
}
