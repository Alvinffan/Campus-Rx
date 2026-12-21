using CampusRx.Core;
using CampusRx.MiniGames;
using CampusRx.Player;
using UnityEngine;

namespace CampusRx.Events
{
    /// <summary>军训 formation on the sports ground: E falls in and starts the 踢正步 march game (review mode on the last day).</summary>
    public sealed class DrillSpot : Interactable
    {
        [SerializeField] MilitaryTraining training;
        [SerializeField] MiniGameRunner runner;
        [SerializeField] MiniGameDefinition game;

        public override string PromptKey => training != null && session != null && session.Clock != null && training.IsReviewDay(session.Clock.Now.Day)
            ? "drill.join_review" : "drill.join";

        GameSession session;

        public override bool IsAvailable(GameSession s)
        {
            session = s;
            return training != null && training.IsOn && (runner == null || !runner.IsRunning);
        }

        public override void Interact(GameSession s)
        {
            session = s;
            if (training == null || runner == null || game == null)
            {
                Debug.LogError($"[Campus Rx] DrillSpot '{name}' is missing its training service, runner or game.", this);
                return;
            }
            if (s.IsBusy || runner.IsRunning || !training.IsOn) return;
            if (training.DrilledToday) { s.Toast("drill.already"); return; }
            if (s.Stats.energy < training.Config.minEnergy) { s.Toast("drill.tired"); return; }
            bool review = training.IsReviewDay(s.Clock.Now.Day);
            var request = new MiniGameRequest(game.id, "", "", 1 + training.Attended, Random.Range(int.MinValue, int.MaxValue))
            {
                mode = review ? "review" : "",
            };
            bool started = runner.TryRun(game, request, result => training.Finish(result));
            if (!started) Debug.LogWarning("[Campus Rx] DrillSpot: the march game could not start.", this);
        }

#if UNITY_EDITOR
        public void Configure(MilitaryTraining service, MiniGameRunner gameRunner, MiniGameDefinition definition)
        { training = service; runner = gameRunner; game = definition; }
#endif
    }
}
