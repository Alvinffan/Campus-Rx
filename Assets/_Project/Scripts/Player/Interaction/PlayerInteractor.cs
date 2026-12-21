using System;
using CampusRx.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CampusRx.Player
{
    /// <summary>
    /// Picks the best <see cref="Interactable"/> near and in front of the player, exposes it for the HUD prompt,
    /// and calls it when the Interact action is pressed.
    /// </summary>
    public sealed class PlayerInteractor : MonoBehaviour
    {
        [SerializeField] PlayerConfig settings;
        [SerializeField] InputActionAsset inputActions;
        [SerializeField] GameSession session;

        InputAction interactAction;
        Interactable current;

        /// <summary>The interactable the prompt is showing, or null.</summary>
        public Interactable Current => current;
        public event Action<Interactable> CurrentChanged;
        /// <summary>Raised after the player pressed Interact on <see cref="Current"/> (tutorial, analytics).</summary>
        public event Action<Interactable> Interacted;

        void Awake()
        {
            if (settings == null || inputActions == null || session == null)
            {
                Debug.LogError($"{nameof(PlayerInteractor)} on '{name}' needs Settings, Input Actions and Session assigned.", this);
                enabled = false;
                return;
            }
            interactAction = inputActions.FindActionMap("Player", throwIfNotFound: true).FindAction("Interact", throwIfNotFound: true);
        }

        void Update()
        {
            var best = session.InputLocked ? null : FindBest();
            if (best != current)
            {
                current = best;
                CurrentChanged?.Invoke(current);
            }
            if (current != null && interactAction.WasPressedThisFrame())
            {
                var target = current;
                target.Interact(session);
                Interacted?.Invoke(target);
            }
        }

        Interactable FindBest()
        {
            Vector3 origin = transform.position;
            Vector3 forward = transform.forward;
            float maxDistSq = settings.interactRadius * settings.interactRadius;
            float minDot = Mathf.Cos(settings.interactMaxAngle * Mathf.Deg2Rad);
            Interactable best = null;
            float bestScore = float.MaxValue;
            var all = Interactable.All;
            for (int i = 0; i < all.Count; i++)
            {
                var candidate = all[i];
                Vector3 to = candidate.Position - origin;
                to.y = 0f;
                float distSq = to.sqrMagnitude;
                if (distSq > maxDistSq)
                    continue;
                float dot = distSq > 0.0001f ? Vector3.Dot(forward, to / Mathf.Sqrt(distSq)) : 1f;
                if (dot < minDot || !candidate.IsAvailable(session))
                    continue;
                // Prefer close and centred.
                float score = distSq * (2f - dot) * candidate.SelectionWeight;
                if (score < bestScore)
                {
                    bestScore = score;
                    best = candidate;
                }
            }
            return best;
        }
    }
}
