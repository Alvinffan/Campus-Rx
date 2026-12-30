using CampusRx.Core;
using CampusRx.Player;
using UnityEngine;

namespace CampusRx.Weather
{
    /// <summary>初雪: by the dorm on a snow day, E = snowball fight with the roommates (once that day).</summary>
    public sealed class SnowFightSpot : Interactable
    {
        [SerializeField] SnowDay snow;

        public override string PromptKey => "snow.prompt";

        public override bool IsAvailable(GameSession s) => snow != null && snow.CanPlay;

        public override void Interact(GameSession session)
        {
            if (snow == null || session.IsBusy) return;
            snow.Play();
        }

#if UNITY_EDITOR
        public void Configure(SnowDay s) { snow = s; }
#endif
    }
}
