using CampusRx.Core;
using CampusRx.Player;
using UnityEngine;

namespace CampusRx.Interactions
{
    /// <summary>One piece of trash on the dorm floor. Shown and hidden by <see cref="DormChores"/>; E picks it up.</summary>
    public sealed class DormTrash : Interactable
    {
        [SerializeField] DormChores chores;
        [SerializeField] int index;

        public int Index => index;
        public override string PromptKey => "interact.pick_trash";

        public override void Interact(GameSession session)
        {
            if (chores != null)
                chores.PickUp(this, session);
            else
                gameObject.SetActive(false);
        }

        public void Configure(DormChores owner, int i)
        {
            chores = owner;
            index = i;
        }
    }
}
