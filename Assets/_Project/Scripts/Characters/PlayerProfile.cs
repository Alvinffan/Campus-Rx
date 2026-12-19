using System.Collections;
using CampusRx.Core;
using CampusRx.UI;
using UnityEngine;

namespace CampusRx.Characters
{
    /// <summary>
    /// The player's gender: asked on a new game (CharacterSelectView), saved in SaveData.playerGender, applied to
    /// GameSession (text variant, roommates and the player's dorm follow GameSession.GenderChanged).
    /// </summary>
    public sealed class PlayerProfile : MonoBehaviour
    {
        [SerializeField] GameSession session;
        [SerializeField] SaveService save;
        [SerializeField] CharacterRig playerRig;
        [SerializeField] CharacterSelectView selectView;
        [SerializeField] CharacterSelectConfig config;
        [Tooltip("Third-person camera orbit: swung round to the player's front while choosing.")]
        [SerializeField] Unity.Cinemachine.CinemachineOrbitalFollow orbit;

        bool loaded;

        public bool Chosen { get; private set; }

        void OnEnable()
        {
            if (save == null) return;
            save.Saving += OnSaving;
            save.Loaded += OnLoaded;
        }

        void OnDisable()
        {
            if (save == null) return;
            save.Saving -= OnSaving;
            save.Loaded -= OnLoaded;
        }

        IEnumerator Start()
        {
            yield return null; // SaveService loads in its own Start
            if (loaded || session == null) yield break;
            if (selectView == null) { Chosen = true; yield break; }
            // Swing the camera round to the player's front so the preview shows the face, not the backpack.
            if (orbit != null && session.Player != null)
                orbit.HorizontalAxis.Value = Mathf.Repeat(session.Player.eulerAngles.y, 360f) - (session.Player.eulerAngles.y > 180f ? 360f : 0f);
            selectView.Open(session.Gender, Preview, Choose);
        }

        void Preview(PlayerGender g)
        {
            if (playerRig == null || config == null || playerRig.Catalog == null) return;
            var look = playerRig.Catalog.Preset(g == PlayerGender.Female ? config.girlPreset : config.boyPreset);
            if (look != null) playerRig.Apply(look);
        }

        /// <summary>Set the gender and dress the player in that starting look (new game; also the playtest hook).</summary>
        public void Choose(PlayerGender g)
        {
            Preview(g);
            session.SetGender(g);
            Chosen = true;
        }

        void OnSaving(SaveData data) => data.playerGender = session != null && session.Gender == PlayerGender.Female ? "f" : "m";

        void OnLoaded(SaveData data)
        {
            loaded = true;
            Chosen = true;
            if (session != null) session.SetGender(data.playerGender == "f" ? PlayerGender.Female : PlayerGender.Male);
        }

#if UNITY_EDITOR
        public void Configure(GameSession owner, SaveService saveService, CharacterRig rig, CharacterSelectView view, CharacterSelectConfig settings,
            Unity.Cinemachine.CinemachineOrbitalFollow cameraOrbit)
        {
            session = owner; save = saveService; playerRig = rig; selectView = view; config = settings; orbit = cameraOrbit;
        }
#endif
    }
}
