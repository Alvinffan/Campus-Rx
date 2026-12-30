using CampusRx.Core;
using CampusRx.Player;
using UnityEngine;

namespace CampusRx.Events
{
    /// <summary>百团大战 booth: E for the pitch and a flyer, E again to join (only during the fair).</summary>
    public sealed class RecruitBooth : Interactable
    {
        [SerializeField] ClubRecruit recruit;
        [SerializeField] string clubId;

        public string ClubId => clubId;

        public override string PromptKey => recruit != null && recruit.IsJoined(clubId) ? "club." + clubId + ".prompt_member"
            : recruit != null && recruit.HasFlyer(clubId) ? "club." + clubId + ".prompt_join" : "club." + clubId + ".prompt_learn";

        public override bool IsAvailable(GameSession s) => recruit != null && recruit.IsOn;

        public override void Interact(GameSession session)
        {
            if (recruit == null || !recruit.IsOn || session.IsBusy) return;
            recruit.Visit(clubId);
        }

#if UNITY_EDITOR
        public void Configure(ClubRecruit r, string id) { recruit = r; clubId = id; }
#endif
    }
}
