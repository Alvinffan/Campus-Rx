using CampusRx.Core;
using CampusRx.Interactions;
using UnityEngine;

namespace CampusRx.Events
{
    /// <summary>校运会 spots: the start line (registered runners race the 100 m) and the stand (看台加油).</summary>
    public sealed class SportsMeetSpot : ScriptedInteractable
    {
        public enum Kind { Race, Cheer }

        [SerializeField] SportsMeet meet;
        [SerializeField] SprintRaceView raceView;
        [SerializeField] Kind kind;

        public override string PromptKey => kind == Kind.Race ? "sports.prompt_race" : "sports.prompt_cheer";
        public override bool IsAvailable(GameSession s) => meet != null && meet.IsOn && (kind == Kind.Cheer || meet.RaceOpen);

        public override void Interact(GameSession session)
        {
            if (meet == null || !meet.IsOn || !CanStart(session)) return;
            if (kind == Kind.Cheer)
            {
                if (meet.CheeredToday) { session.Toast("sports.cheered_already"); return; }
                RunScripted(session);
                return;
            }
            if (!meet.Registered) { session.Toast("sports.not_registered"); return; }
            if (meet.RacedThisMeet) { session.Toast("sports.raced_already"); return; }
            if (raceView == null) return;
            raceView.Open(meet.Config, (rank, seconds) =>
            {
                if (rank <= 0) { session.Toast("sports.toast_dq"); meet.FinishRace(0, 0f); return; }
                meet.FinishRace(rank, seconds);
                session.Toast(rank <= 3 ? "sports.toast_medal" : "sports.toast_done", rank, seconds.ToString("0.00"), Loc.Get("sports.medal." + Mathf.Clamp(rank, 1, 4)));
            });
        }

        protected override void ApplyScripted(GameSession session)
        {
            var c = meet.Config;
            meet.Cheered();
            CampusRx.Audio.EventSfx.Play(CampusRx.Audio.EventSfx.Kind.Cheer, 0.6f);
            JumpClockWithoutDrain(session, session.Clock.Now.AddMinutes(c.cheerMinutes));
            session.ModifyStats(mood: c.cheerMood);
            QueueToast("sports.cheered", c.cheerMinutes);
            CampusRx.Quests.QuestEvents.Raise("sports.watch");
        }

#if UNITY_EDITOR
        public void Configure(SportsMeet m, SprintRaceView v, Kind k) { meet = m; raceView = v; kind = k; }
#endif
    }
}
