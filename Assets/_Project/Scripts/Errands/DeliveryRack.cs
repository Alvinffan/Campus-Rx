using CampusRx.Core;
using CampusRx.Player;
using UnityEngine;

namespace CampusRx.Errands
{
    /// <summary>外卖架 by the gate: pick up the current order.</summary>
    public sealed class DeliveryRack : Interactable
    {
        [SerializeField] DeliveryService service;

        public override string PromptKey => "interact.pickup_delivery";
        public override bool IsAvailable(GameSession s) => service != null && service.Current == DeliveryService.State.Waiting;
        public override void Interact(GameSession s) => service.PickUp();

#if UNITY_EDITOR
        public void Configure(DeliveryService owner) => service = owner;
#endif
    }
}
