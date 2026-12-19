using CampusRx.Core;
using CampusRx.Interactions;
using UnityEngine;

namespace CampusRx.Events
{
    /// <summary>文艺汇演 audience: E watches the show (time passes, mood up), once per gala.</summary>
    public sealed class ArtGalaSeat : ScriptedInteractable
    {
        [SerializeField] ArtGala gala;

        int watchedDay = -1;

        public override string PromptKey => "gala.watch";
        public override bool IsAvailable(GameSession session) => gala != null && gala.IsOn;
        public bool WatchedTonight(GameSession s) => s != null && s.Clock != null && watchedDay == s.Clock.Now.Day;

        public override void Interact(GameSession session)
        {
            if (gala == null || !gala.IsOn || !CanStart(session)) return;
            if (WatchedTonight(session)) { session.Toast("gala.watched_already"); return; }
            RunScripted(session);
        }

        protected override void ApplyScripted(GameSession session)
        {
            var c = gala.Config;
            watchedDay = session.Clock.Now.Day;
            JumpClockWithoutDrain(session, session.Clock.Now.AddMinutes(c.watchMinutes));
            session.ModifyStats(mood: c.watchMood);
            QueueToast("gala.watched", c.watchMinutes);
            CampusRx.Quests.QuestEvents.Raise("gala.watch");
        }

#if UNITY_EDITOR
        public void Configure(ArtGala service) => gala = service;
#endif
    }
}
