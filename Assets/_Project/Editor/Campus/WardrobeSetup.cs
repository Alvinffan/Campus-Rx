using CampusRx.Characters;
using CampusRx.Core;
using CampusRx.UI;
using UnityEditor;
using UnityEngine;

namespace CampusRx.Editor.Campus
{
    /// <summary>Adds the wardrobe panel, hooks it to the dorm wardrobe(s) and saves the player's outfit.</summary>
    internal static class WardrobeSetup
    {
        public static void Build(CampusGameplayBuilder.Context ctx, CampusGameplayBuilder.Result systems)
        {
            var rig = ctx.player != null ? ctx.player.GetComponent<CharacterRig>() : null;
            if (rig == null)
            {
                Debug.LogWarning("[Campus Rx] WardrobeSetup: the player has no CharacterRig; wardrobe skipped.");
                return;
            }
            var save = systems.systems.GetComponent<SaveService>();
            var outfit = ctx.player.GetComponent<PlayerOutfit>() ?? ctx.player.AddComponent<PlayerOutfit>();
            outfit.Configure(save);
            EditorUtility.SetDirty(outfit);

            var config = GreyboxKit.LoadOrCreate<WardrobeConfig>(GreyboxKit.Root + "/Data/Characters/WardrobeConfig.asset");
            var hudStyle = GreyboxKit.LoadOrCreate<HudStyle>(GreyboxKit.Root + "/Data/UI/HudStyle.asset");
            var cam = Camera.main != null ? Camera.main.transform : Object.FindAnyObjectByType<Camera>()?.transform;
            var viewGo = new GameObject("Wardrobe");
            var view = viewGo.AddComponent<WardrobeView>();
            view.Configure(systems.session, config, hudStyle, ctx.inputActions, rig, cam);
            EditorUtility.SetDirty(view);

            // New game: 选择角色 (boy / girl) screen and the saved choice.
            var selectConfig = GreyboxKit.LoadOrCreate<CharacterSelectConfig>(GreyboxKit.Root + "/Data/UI/CharacterSelectConfig.asset");
            var selectGo = new GameObject("Character Select");
            var selectView = selectGo.AddComponent<CharacterSelectView>();
            selectView.Configure(systems.session, selectConfig, hudStyle, ctx.inputActions);
            EditorUtility.SetDirty(selectView);
            var profile = systems.systems.GetComponent<PlayerProfile>() ?? systems.systems.AddComponent<PlayerProfile>();
            profile.Configure(systems.session, save, rig, selectView, selectConfig, Object.FindAnyObjectByType<Unity.Cinemachine.CinemachineOrbitalFollow>());
            EditorUtility.SetDirty(profile);

            foreach (var wardrobe in Object.FindObjectsByType<Wardrobe>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                GreyboxKit.SetRef(wardrobe, "view", view);
        }
    }
}
