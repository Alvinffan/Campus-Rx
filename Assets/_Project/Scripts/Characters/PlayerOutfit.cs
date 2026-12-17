using CampusRx.Core;
using UnityEngine;

namespace CampusRx.Characters
{
    /// <summary>Keeps the player's look in the save file (SaveData v3) and applies it on load.</summary>
    [RequireComponent(typeof(CharacterRig))]
    public sealed class PlayerOutfit : MonoBehaviour
    {
        [SerializeField] SaveService saveService;

        CharacterRig rig;

        public CharacterRig Rig => rig != null ? rig : rig = GetComponent<CharacterRig>();

        void OnEnable()
        {
            if (saveService == null) return;
            saveService.Saving += OnSaving;
            saveService.Loaded += OnLoaded;
        }

        void OnDisable()
        {
            if (saveService == null) return;
            saveService.Saving -= OnSaving;
            saveService.Loaded -= OnLoaded;
        }

        void OnSaving(SaveData data)
        {
            data.hasPlayerLook = true;
            data.playerLook = Rig.Appearance.Clone();
        }

        void OnLoaded(SaveData data)
        {
            if (data.hasPlayerLook && data.playerLook != null && !string.IsNullOrEmpty(data.playerLook.top))
                Rig.Apply(data.playerLook);
        }

#if UNITY_EDITOR
        public void Configure(SaveService save) => saveService = save;
#endif
    }
}
