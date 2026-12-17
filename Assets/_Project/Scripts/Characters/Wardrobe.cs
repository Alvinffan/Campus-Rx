using CampusRx.Core;
using CampusRx.Player;
using UnityEngine;

namespace CampusRx.Characters
{
    /// <summary>The player's dorm wardrobe: opens the <see cref="WardrobeView"/> to change clothes.</summary>
    public sealed class Wardrobe : Interactable
    {
        [SerializeField] WardrobeView view;

        public override string PromptKey => "interact.wardrobe";

        public override bool IsAvailable(GameSession session) => view != null;

        public override void Interact(GameSession session)
        {
            if (session == null || session.IsBusy || session.UiOpen) return;
            view.Open();
        }
    }
}
