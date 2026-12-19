using CampusRx.Core;
using UnityEngine;

namespace CampusRx.Exploration
{
    /// <summary>A 校园秘境 viewpoint: found when the player walks within CollectibleConfig.discoveryRadius.</summary>
    public sealed class DiscoverySpot : MonoBehaviour
    {
        [SerializeField] GameSession session;
        [SerializeField] CollectibleService service;
        [SerializeField] string setId = "spots";
        [SerializeField] string entryId;

        float nextCheck;

        public string EntryId => entryId;

        void Update()
        {
            if (Time.time < nextCheck || service == null || session == null || session.Player == null || service.Config == null) return;
            nextCheck = Time.time + service.Config.discoveryCheckInterval;
            if (service.Has(setId, entryId)) return;
            float r = service.Config.discoveryRadius;
            if ((session.Player.position - transform.position).sqrMagnitude <= r * r)
            {
                service.Collect(setId, entryId);
            }
        }

        void OnEnable() => nextCheck = 0f;

#if UNITY_EDITOR
        public void Configure(GameSession owner, CollectibleService collectibles, string set, string id)
        {
            session = owner; service = collectibles; setId = set; entryId = id;
        }
#endif
    }
}
