using CampusRx.Core;
using CampusRx.Player;
using UnityEngine;

namespace CampusRx.Errands
{
    /// <summary>The parcel station's pickup shelf: E collects every waiting parcel.</summary>
    public sealed class ParcelShelf : Interactable
    {
        [SerializeField] ParcelService service;

        public override string PromptKey => service != null && service.WaitingCount > 0 ? "interact.parcel_pickup" : "interact.parcel_check";
        public override void Interact(GameSession s) { if (service != null) service.PickUpAll(); }

#if UNITY_EDITOR
        public void Configure(ParcelService owner) => service = owner;
#endif
    }
}
