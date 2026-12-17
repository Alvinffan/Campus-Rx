using UnityEngine;
using UnityEngine.InputSystem;

namespace CampusRx.Core
{
    /// <summary>
    /// Development shortcuts (editor and development builds only):
    /// F1 switch language, F2 toggle clock fast-forward, F3 skip ahead.
    /// </summary>
    public sealed class DevHotkeys : MonoBehaviour
    {
        [SerializeField] GameSession session;

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null || session == null || session.Clock == null)
                return;
            var clock = session.Clock;

            if (keyboard.f1Key.wasPressedThisFrame)
                Loc.CycleLanguage();
            if (keyboard.f2Key.wasPressedThisFrame)
            {
                bool fast = clock.SpeedMultiplier <= 1f;
                clock.SpeedMultiplier = fast ? clock.Config.devFastForwardMultiplier : 1f;
                session.Toast(fast ? "toast.dev_fast_on" : "toast.dev_fast_off", clock.Config.devFastForwardMultiplier);
            }
            if (keyboard.f3Key.wasPressedThisFrame)
                clock.JumpTo(clock.Now.AddMinutes(clock.Config.devSkipMinutes));
        }
#endif
    }
}
