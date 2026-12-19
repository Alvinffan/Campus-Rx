using System.Linq;
using CampusRx.Events;
using UnityEditor;
using UnityEngine;

namespace CampusRx.Editor.Campus
{
    /// <summary>
    /// 文艺汇演: the gala service on Game Systems and its dressing on the club stage (shown only while it is on): a gold
    /// banner over the 「社团之夜」 one, coloured stage lights, an audience in front of the stage and a watching spot.
    /// </summary>
    internal static class ArtGalaSetup
    {
        const string ConfigPath = GreyboxKit.Root + "/Data/Events/ArtGalaConfig.asset";

        public static void Build(CampusGameplayBuilder.Result systems)
        {
            var config = GreyboxKit.LoadOrCreate<ArtGalaConfig>(ConfigPath);
            var stages = Object.FindObjectsByType<CampusRx.Interactions.ClubStage>(FindObjectsSortMode.None);
            if (stages.Length == 0) { Debug.LogWarning("[Campus Rx] Art gala: no club stage."); return; }
            var root = stages[0].transform.parent;

            var props = new GameObject("Gala").transform;
            props.SetParent(root, false);
            var banner = root.Find("Banner");
            if (banner != null)
            {
                var gold = GreyboxKit.LoadOrCreateMaterial("M_Gala_Banner", new Color(0.78f, 0.55f, 0.16f));
                var cover = GreyboxKit.LocalBlock(props, "Gala_Banner", banner.localPosition + new Vector3(0f, 0f, 0.03f), banner.localScale + new Vector3(0.2f, 0.1f, 0f), gold, collider: false);
                cover.transform.localRotation = banner.localRotation;
                var sign = new GameObject("Gala_Sign");
                sign.transform.SetParent(props, false);
                sign.transform.localPosition = banner.localPosition + new Vector3(0f, 0f, 0.07f);
                sign.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                sign.AddComponent<TextMesh>();
                var ws = sign.AddComponent<CampusRx.UI.WorldSign>();
                var so = new SerializedObject(ws);
                so.FindProperty("textKey").stringValue = "gala.banner";
                so.FindProperty("shader").objectReferenceValue = Shader.Find("CampusRx/WorldText");
                so.FindProperty("letterHeight").floatValue = 0.75f;
                so.FindProperty("color").colorValue = new Color(0.45f, 0.06f, 0.08f);
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            // Coloured stage lights from the front corners, aimed at the deck.
            var colours = new[] { new Color(1f, 0.35f, 0.75f), new Color(0.35f, 0.75f, 1f) };
            for (int i = 0; i < 2; i++)
            {
                var l = new GameObject("Gala_Light_" + i).AddComponent<Light>();
                l.transform.SetParent(props, false);
                l.transform.localPosition = new Vector3(i == 0 ? -5f : 5f, 5f, 6f);
                l.transform.LookAt(root.TransformPoint(new Vector3(0f, 1.5f, 0f)));
                l.type = LightType.Spot;
                l.color = colours[i];
                l.intensity = 150f;
                l.range = 26f;
                l.spotAngle = 55f;
                l.shadows = LightShadows.None;
            }

            // Warm wash over the deck and the front rows, so the show reads at night.
            var wash = new GameObject("Gala_Wash").AddComponent<Light>();
            wash.transform.SetParent(props, false);
            wash.transform.localPosition = new Vector3(0f, 4.5f, 4f);
            wash.type = LightType.Point;
            wash.color = new Color(1f, 0.82f, 0.6f);
            wash.intensity = 35f;
            wash.range = 16f;
            wash.shadows = LightShadows.None;

            // Audience: two loose rows facing the stage.
            var presets = new[] { "student_sample", "roommate_foodie", "lab_partner", "roommate_f_grinder", "senpai_piano", "roommate_slacker", "roommate_f_foodie", "roommate_grinder", "roommate_f_slacker", "student_sample" };
            var rng = new System.Random(77);
            for (int i = 0; i < presets.Length; i++)
            {
                int row = i / 5, col = i % 5;
                var pos = new Vector3((col - 2) * 1.5f + (float)(rng.NextDouble() - 0.5) * 0.5f, 0f, 6.5f + row * 1.6f + (float)(rng.NextDouble() - 0.5) * 0.4f);
                GreyboxKit.PlaceCharacter(props, "Gala_Audience_" + i, pos, 180f + (float)(rng.NextDouble() - 0.5) * 20f, presets[i]);
            }

            var seatGo = new GameObject("Gala_Watch");
            seatGo.transform.SetParent(props, false);
            seatGo.transform.localPosition = new Vector3(0f, 0f, 10.5f);
            var seat = seatGo.AddComponent<ArtGalaSeat>();
            seat.Configure(null);
            GreyboxKit.SetRef(seat, "balance", GreyboxKit.LoadOrCreate<CampusRx.Interactions.InteractionBalance>(GreyboxKit.Root + "/Data/Interactions/InteractionBalance.asset"));

            var gala = systems.systems.GetComponent<ArtGala>() ?? systems.systems.AddComponent<ArtGala>();
            gala.Configure(systems.session, config, Object.FindAnyObjectByType<CampusRx.Phone.PhoneService>(),
                systems.systems.GetComponent<CampusRx.Exams.FinalExamService>(), props.gameObject);
            EditorUtility.SetDirty(gala);
            seat.Configure(gala);
            EditorUtility.SetDirty(seat);
            foreach (var s in stages) { GreyboxKit.SetRef(s, "gala", gala); EditorUtility.SetDirty(s); }
            props.gameObject.SetActive(false);
        }
    }
}
