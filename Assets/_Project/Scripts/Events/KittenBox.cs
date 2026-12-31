using CampusRx.Core;
using CampusRx.Player;
using UnityEngine;

namespace CampusRx.Events
{
    /// <summary>校园猫生小猫: the box of kittens by the library — E once a day.</summary>
    public sealed class KittenBox : Interactable
    {
        [SerializeField] CampusKittens kittens;

        public override string PromptKey => "kitten.prompt";

        public override bool IsAvailable(GameSession s) => kittens != null && kittens.IsOn && !kittens.VisitedToday && !kittens.IsRunning;

        public override void Interact(GameSession session)
        {
            if (kittens == null || session.IsBusy) return;
            kittens.Visit();
        }

#if UNITY_EDITOR
        public void Configure(CampusKittens k) { kittens = k; }
#endif
    }
}
