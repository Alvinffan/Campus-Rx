using CampusRx.Core;
using CampusRx.Exploration;
using CampusRx.Player;
using CampusRx.Quests;
using UnityEngine;

namespace CampusRx.Events
{
    /// <summary>樱花季 photo spot in the cherry grove: in bloom and daylight, E takes the photo into the "cherry" set.</summary>
    public sealed class CherryPhotoSpot : Interactable
    {
        [SerializeField] CherrySeason season;
        [SerializeField] CollectibleService collectibles;
        [SerializeField] string entryId;

        public string EntryId => entryId;
        public override string PromptKey => "cherry.photo";

        public override bool IsAvailable(GameSession s) =>
            season != null && season.IsSeasonNow && collectibles != null && !collectibles.Has(season.Config.photoSetId, entryId);

        public override void Interact(GameSession s)
        {
            if (season == null || collectibles == null || s.IsBusy || !season.IsSeasonNow) return;
            if (!season.IsPhotoLight) { s.Toast("cherry.photo_dark"); return; }
            if (collectibles.Collect(season.Config.photoSetId, entryId)) QuestEvents.Raise("cherry.photo");
        }

#if UNITY_EDITOR
        public void Configure(CherrySeason service, CollectibleService collect, string id) { season = service; collectibles = collect; entryId = id; }
#endif
    }
}
