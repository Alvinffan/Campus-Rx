using CampusRx.Core;
using CampusRx.Player;
using UnityEngine;

namespace CampusRx.Wildlife
{
    /// <summary>"看天鹅": a small mood boost once per game day. Added to each swan mother at spawn.</summary>
    public sealed class SwanWatch : Interactable
    {
        WildlifeConfig config;
        static int watchedDay = -1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => watchedDay = -1;

        public void Init(WildlifeConfig settings) => config = settings;

        public override string PromptKey => "interact.watch_swans";

        public override void Interact(GameSession session)
        {
            int day = session.Clock != null ? session.Clock.Now.Day : 0;
            if (day == watchedDay)
            {
                session.Toast("wildlife.swans_watch_again");
                return;
            }
            watchedDay = day;
            session.ModifyStats(mood: config != null ? config.swanWatchMood : 2f);
            session.Toast("wildlife.swans_watch");
        }
    }
}
