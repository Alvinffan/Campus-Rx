using CampusRx.Core;
using CampusRx.Player;
using UnityEngine;

namespace CampusRx.Wildlife
{
    /// <summary>
    /// The swan mother of each family. Without feed: "看天鹅" (a small mood boost once per game day, and a hint that the
    /// campus shop sells swan feed). With feed: "喂天鹅" uses one, the swans honk twice, and the first feeding of the
    /// day lifts the mood more. World events "swan.watch" / "swan.feed".
    /// </summary>
    public sealed class SwanWatch : Interactable
    {
        WildlifeConfig config;
        CampusRx.Shop.ShopService shop;
        static int watchedDay = -1, fedDay = -1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { watchedDay = -1; fedDay = -1; }

        public void Init(WildlifeConfig settings, CampusRx.Shop.ShopService shopService = null)
        {
            config = settings;
            shop = shopService;
        }

        bool HasFeed => shop != null && config != null && shop.Count(config.swanFeedItemId) > 0;

        public override string PromptKey => HasFeed ? "interact.feed_swans" : "interact.watch_swans";

        public override void Interact(GameSession session)
        {
            int day = session.Clock != null ? session.Clock.Now.Day : 0;
            if (HasFeed && shop.Use(config.swanFeedItemId))
            {
                WildlifeSounds.Raise(AnimalCall.SwanHonks, transform.position);
                if (day != fedDay)
                {
                    fedDay = day;
                    session.ModifyStats(mood: config.swanFeedMood);
                    session.Toast("wildlife.swans_fed", shop.Count(config.swanFeedItemId));
                }
                else session.Toast("wildlife.swans_fed_again", shop.Count(config.swanFeedItemId));
                CampusRx.Quests.QuestEvents.Raise("swan.feed");
                return;
            }
            if (day == watchedDay)
            {
                session.Toast("wildlife.swans_watch_again");
                return;
            }
            watchedDay = day;
            session.ModifyStats(mood: config != null ? config.swanWatchMood : 2f);
            session.Toast(shop != null ? "wildlife.swans_watch_hint" : "wildlife.swans_watch");
            CampusRx.Quests.QuestEvents.Raise("swan.watch");
        }
    }
}
