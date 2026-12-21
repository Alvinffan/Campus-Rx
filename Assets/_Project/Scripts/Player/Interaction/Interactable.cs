using System.Collections.Generic;
using CampusRx.Core;
using UnityEngine;

namespace CampusRx.Player
{
    /// <summary>
    /// Base class for anything the player can use with the Interact key (E / gamepad north):
    /// beds, classroom seats, canteen counters, NPCs. Subclasses give a prompt key and an action.
    /// Instances register themselves, so the <see cref="PlayerInteractor"/> needs no physics queries.
    /// </summary>
    public abstract class Interactable : MonoBehaviour
    {
        static readonly List<Interactable> Registered = new List<Interactable>();

        /// <summary>All enabled interactables in loaded scenes.</summary>
        public static IReadOnlyList<Interactable> All => Registered;

        [Tooltip("Where the player must stand near. Defaults to this transform.")]
        [SerializeField] Transform interactionPoint;

        public Vector3 Position => interactionPoint != null ? interactionPoint.position : transform.position;

        /// <summary>Localization key for the prompt verb, e.g. "interact.sleep" → 睡觉 / Sleep.</summary>
        public abstract string PromptKey { get; }

        /// <summary>
        /// Whether to offer this right now. Return true even when the action will be refused,
        /// and explain the refusal with a toast in <see cref="Interact"/> (e.g. "还不困").
        /// Return false only to hide it completely.
        /// </summary>
        public virtual bool IsAvailable(GameSession session) => true;

        /// <summary>
        /// Multiplies this candidate's selection score (lower wins): below 1 beats other interactables at the same
        /// distance, e.g. a quest marker over a passer-by NPC who happens to stand on it.
        /// </summary>
        public virtual float SelectionWeight => 1f;

        public abstract void Interact(GameSession session);

        protected virtual void OnEnable() => Registered.Add(this);
        protected virtual void OnDisable() => Registered.Remove(this);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Registered.Clear(); // domain reload is disabled in this project
    }
}
