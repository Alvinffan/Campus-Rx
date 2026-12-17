using UnityEngine;
using UnityEngine.Rendering;

namespace CampusRx.Player
{
    /// <summary>
    /// In tight spaces (the dorm room) the follow camera gets pushed into the player; switch the body to
    /// shadows-only when the camera is closer than <see cref="PlayerConfig.hideBodyCameraDistance"/>.
    /// </summary>
    public sealed class HideWhenCameraClose : MonoBehaviour
    {
        [SerializeField] PlayerConfig settings;
        [SerializeField] Transform cameraTransform;
        [SerializeField] Transform target;
        [SerializeField] Renderer[] renderers;

        bool hidden;

        void Awake()
        {
            var rig = GetComponent<CampusRx.Characters.CharacterRig>();
            if (rig == null) return;
            rig.Rebuilt += TakeRigRenderers;
            if (rig.Renderers.Count > 0) TakeRigRenderers();

            void TakeRigRenderers()
            {
                renderers = new System.Collections.Generic.List<Renderer>(rig.Renderers).ToArray();
                hidden = false;
            }
        }

        void LateUpdate()
        {
            if (cameraTransform == null || target == null || settings == null) return;
            bool hide = (cameraTransform.position - target.position).sqrMagnitude < settings.hideBodyCameraDistance * settings.hideBodyCameraDistance;
            if (hide == hidden) return;
            hidden = hide;
            foreach (var r in renderers)
                if (r != null) r.shadowCastingMode = hide ? ShadowCastingMode.ShadowsOnly : ShadowCastingMode.On;
        }
    }
}
