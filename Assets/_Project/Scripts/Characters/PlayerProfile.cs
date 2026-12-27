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
        [Tooltip("New game: the 选择角色 screen waits until the title screen and the prologue are done.")]
        [SerializeField] TitleScreen title;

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

        float savedRadius, savedPitch;

        void LateUpdate()
        {
            // Kept every frame while choosing: spawn placement can still turn the player after Start.
            if (previewCamera) FacePlayer();
        }

        /// <summary>World-space orbit: camera = target + Euler(pitch, axis, 0) * back, so axis = player yaw + 180 looks at the face.</summary>
        void FacePlayer()
        {
            if (orbit == null || session == null || session.Player == null) return;
            orbit.HorizontalAxis.Value = Mathf.Repeat(session.Player.eulerAngles.y, 360f) - 180f;
        }
        bool previewCamera;

        IEnumerator Start()
        {
            yield return null; // SaveService loads in its own Start
            while (title != null && title.Blocking) yield return null;
            if (loaded || session == null) yield break;
            if (selectView == null) { Chosen = true; yield break; }
            // Swing the camera round to the player's front so the preview shows the face, not the backpack.
            if (orbit != null && session.Player != null)
            {
                FacePlayer();
                savedRadius = orbit.Radius;
                savedPitch = orbit.VerticalAxis.Value;
                orbit.Radius = config != null ? config.previewCameraDistance : savedRadius;
                orbit.VerticalAxis.Value = config != null ? config.previewCameraPitch : savedPitch;
                previewCamera = true;
            }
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
            if (previewCamera && orbit != null)
            {
                orbit.Radius = savedRadius;
                orbit.VerticalAxis.Value = savedPitch;
                // Swing back behind the player, who wakes facing the room door (it used to stay in front of the face).
                if (session.Player != null) orbit.HorizontalAxis.Value = Mathf.DeltaAngle(0f, session.Player.eulerAngles.y);
                previewCamera = false;
            }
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
