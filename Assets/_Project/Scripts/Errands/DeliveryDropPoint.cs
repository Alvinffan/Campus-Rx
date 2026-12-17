using CampusRx.Core;
using CampusRx.Player;
using UnityEngine;

namespace CampusRx.Errands
{
    /// <summary>A dorm entrance where deliveries are handed over (one per dorm).</summary>
    public sealed class DeliveryDropPoint : Interactable
    {
        [SerializeField] DeliveryService service;
        [SerializeField] string placeId;

        public override string PromptKey => "interact.deliver";
        public override bool IsAvailable(GameSession s) =>
            service != null && service.Current == DeliveryService.State.Carrying && service.TargetPlaceId == placeId;
        public override void Interact(GameSession s) => service.Deliver();

#if UNITY_EDITOR
        public void Configure(DeliveryService owner, string id) { service = owner; placeId = id; }
#endif
    }
}
