using CampusRx.Core;
using CampusRx.Player;
using UnityEngine;

namespace CampusRx.Events
{
    /// <summary>楼下表白: stand with the crowd and press E to cheer 「在一起！」 (once per evening).</summary>
    public sealed class ConfessionSpot : Interactable
    {
        [SerializeField] DormConfession confession;

        public override string PromptKey => "confess.prompt";

        public override bool IsAvailable(GameSession s) => confession != null && confession.IsOn && !confession.CheeredTonight;

        public override void Interact(GameSession session)
        {
            if (confession == null || session.IsBusy) return;
            confession.Cheer();
        }

#if UNITY_EDITOR
        public void Configure(DormConfession c) { confession = c; }
#endif
    }
}
