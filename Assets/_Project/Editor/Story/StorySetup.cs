using System.Linq;
using CampusRx.Story;
using CampusRx.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CampusRx.Editor.Story
{
    /// <summary>
    /// Title screen + new-game prologue (开场动画): paints the prologue art if missing, fills PrologueConfig, adds
    /// TitleScreen / PrologueView to the campus scene and lets PlayerProfile wait for them. Run from OsmCampusBuilder
    /// (after the settings menu and WardrobeSetup) or from the menu.
    /// </summary>
    internal static class StorySetup
    {
        const string PrologueConfigPath = GreyboxKit.Root + "/Data/Story/PrologueConfig.asset";
        const string TitleConfigPath = GreyboxKit.Root + "/Data/UI/TitleConfig.asset";

        [MenuItem("Campus Rx/Story/Paint Prologue Art")]
        [MenuItem("Campus Rx/Story/Render Prologue Music")]
        static void MusicMenu()
        {
            var config = GreyboxKit.LoadOrCreate<PrologueConfig>(PrologueConfigPath);
            PrologueMusic.Render(config);
            AssetDatabase.SaveAssets();
        }

        static void PaintMenu()
        {
            var config = FillConfig(force: true);
            Debug.Log($"[Campus Rx] Prologue art painted into {PrologueArt.Dir} ({config.officeMonitors.Length} office monitors).");
        }

        /// <summary>Paint the art (always when <paramref name="force"/>, else only if missing) and point the config at it.</summary>
        public static PrologueConfig FillConfig(bool force)
        {
            var config = GreyboxKit.LoadOrCreate<PrologueConfig>(PrologueConfigPath);
            bool missing = AssetDatabase.LoadAssetAtPath<Texture2D>($"{PrologueArt.Dir}/p4_front.png") == null || config.officeMonitors == null || config.officeMonitors.Length == 0;
            if (force || missing)
            {
                var r = PrologueArt.PaintAll();
                config.officeMonitors = r.officeMonitors.ToArray();
                config.officeClock = r.officeClock;
                config.phoneSpot = r.phoneSpot;
                config.layerSize = new Vector2(PrologueArt.LW, PrologueArt.LH);
            }
            Texture2D T(string n) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{PrologueArt.Dir}/{n}.png");
            config.cityFar = T("p1_far"); config.cityMid = T("p1_mid"); config.cityFront = T("p1_front");
            config.walkerA = T("walker_a"); config.walkerB = T("walker_b"); config.heroA = T("walkerp_a"); config.heroB = T("walkerp_b");
            config.subwayCar = T("p2_car"); config.riderHold = T("rider_hold"); config.riderHold2 = T("rider_hold2"); config.riderPhone = T("rider_phone");
            config.officeBack = T("p3_bg"); config.officeFront = T("p3_front"); config.clockFace = T("clock_face");
            config.rainBack = T("p4_bg"); config.rainFront = T("p4_front");
            config.softDot = T("soft_dot");
            config.petal = AssetDatabase.LoadAssetAtPath<Texture2D>(GreyboxKit.Root + "/Art/Textures/T_CherryPetal.png");
            config.rounded = AssetDatabase.LoadAssetAtPath<Sprite>($"{PrologueArt.Dir}/rounded.png");
            config.music = AssetDatabase.LoadAssetAtPath<AudioClip>(PrologueMusic.Path);
            if (force || config.music == null || Mathf.Abs(config.musicBarSeconds - config.MusicBarSeconds) > 0.01f)
                PrologueMusic.Render(config);
            EditorUtility.SetDirty(config);
            AssetDatabase.SaveAssets();
            return config;
        }

        public static void Build(CampusRx.Editor.Campus.CampusGameplayBuilder.Result systems, InputActionAsset inputActions)
        {
            var prologueConfig = FillConfig(force: false);
            var titleConfig = GreyboxKit.LoadOrCreate<TitleConfig>(TitleConfigPath);
            var hudStyle = GreyboxKit.LoadOrCreate<HudStyle>(GreyboxKit.Root + "/Data/UI/HudStyle.asset");

            var go = new GameObject("Title And Prologue");
            var prologue = go.AddComponent<PrologueView>();
            prologue.Configure(prologueConfig, hudStyle);
            EditorUtility.SetDirty(prologue);

            var library = Object.FindObjectsByType<CampusRx.Core.CampusPlace>(FindObjectsSortMode.None).FirstOrDefault(p => p.PlaceId == "library");
            if (library == null) Debug.LogWarning("[Campus Rx] StorySetup: no library place; the title camera stays on the player camera.");
            var title = go.AddComponent<TitleScreen>();
            title.Configure(systems.session, systems.systems.GetComponent<CampusRx.Core.SaveService>(), titleConfig, hudStyle, inputActions,
                Object.FindAnyObjectByType<SettingsView>(), prologue, library != null ? library.transform : null);
            var bed = Object.FindAnyObjectByType<CampusRx.Interactions.Bed>();
            if (bed != null)
            {
                var so = new SerializedObject(bed);
                title.SetWakePoint(so.FindProperty("wakePoint").objectReferenceValue as Transform, so.FindProperty("wakeYaw").floatValue);
            }
            else Debug.LogWarning("[Campus Rx] StorySetup: no player bed; a new game starts outside the dorm.");
            EditorUtility.SetDirty(title);

            var profile = systems.systems.GetComponent<CampusRx.Characters.PlayerProfile>();
            if (profile != null) { GreyboxKit.SetRef(profile, "title", title); EditorUtility.SetDirty(profile); }
            else Debug.LogWarning("[Campus Rx] StorySetup: PlayerProfile missing; the character choice will not wait for the prologue.");
        }
    }
}
