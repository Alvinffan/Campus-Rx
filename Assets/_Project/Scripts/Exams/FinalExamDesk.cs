using System.Collections;
using CampusRx.Core;
using CampusRx.MiniGames;
using CampusRx.Player;
using UnityEngine;

namespace CampusRx.Exams
{
    /// <summary>
    /// The exam-room lectern in 致远楼: on exam day (doors open → late cut-off) E sits the 期末考试 mini-game, the clock
    /// moves to the end of the exam and <see cref="FinalExamService.Grade"/> writes the report card.
    /// </summary>
    public sealed class FinalExamDesk : Interactable
    {
        [SerializeField] FinalExamService service;
        [SerializeField] MiniGameRunner runner;
        [SerializeField] MiniGameDefinition game;
        [Tooltip("毕业答辩: in the thesis semester the lectern holds the defence instead.")]
        [SerializeField] GraduationService graduation;
        [SerializeField] MiniGameDefinition defenceGame;
        [Tooltip("Cheat-sheet peeks allowed when the player took the 小抄.")]
        [SerializeField, Min(0)] int cheatPeeks = 3;
        [SerializeField, Min(0f)] float blackoutSeconds = 0.6f;

        Coroutine routine;

        bool Defence => graduation != null && graduation.IsDefenceOpen;

        public override string PromptKey => Defence ? "thesis.prompt_defence" : service != null && service.IsRetake ? "final.prompt_retake" : "final.prompt";
        public override bool IsAvailable(GameSession session) => Defence || (service != null && service.IsOpen);
        public bool Running => routine != null;

        public override void Interact(GameSession session)
        {
            if (session == null || session.IsBusy || routine != null) return;
            if (Defence)
            {
                if (runner == null || defenceGame == null || !runner.CanRun(defenceGame)) { session.Toast("final.unavailable"); return; }
                routine = StartCoroutine(Defend(session));
                return;
            }
            if (service == null || !service.IsOpen) return;
            if (runner == null || game == null || !runner.CanRun(game)) { session.Toast("final.unavailable"); return; }
            routine = StartCoroutine(Sit(session));
        }

        IEnumerator Sit(GameSession session)
        {
            bool paused = session.Clock.Paused;
            session.SetBusy(true);
            session.Clock.Paused = true;
            yield return new WaitForSecondsRealtime(blackoutSeconds);
            MiniGameResult result = null;
            bool done = false;
            var request = new MiniGameRequest(game.id, "", "final.title", 1, Random.Range(int.MinValue, int.MaxValue))
            {
                mode = "final",
                hints = service.HasCheatSheet ? cheatPeeks : 0,
            };
            if (runner.TryRun(game, request, r => { result = r; done = true; }))
                while (!done) yield return null;
            session.Clock.Paused = paused;
            if (session.Clock.Now < service.ExamEnd)
            {
                bool drain = session.SuppressTimeDrain;
                session.SuppressTimeDrain = true;
                session.Clock.JumpTo(service.ExamEnd);
                session.SuppressTimeDrain = drain;
            }
            session.SetBusy(false);
            routine = null;
            // Walking out of the exam counts as sitting it with what was answered (an aborted run scores 0).
            service.Grade(result ?? MiniGameResult.Aborted());
        }

        IEnumerator Defend(GameSession session)
        {
            bool paused = session.Clock.Paused;
            session.SetBusy(true);
            session.Clock.Paused = true;
            yield return new WaitForSecondsRealtime(blackoutSeconds);
            MiniGameResult result = null;
            bool done = false;
            var request = new MiniGameRequest(defenceGame.id, graduation.SubjectKey, "defense.title", 1, Random.Range(int.MinValue, int.MaxValue)) { mode = "defence" };
            if (runner.TryRun(defenceGame, request, r => { result = r; done = true; }))
                while (!done) yield return null;
            session.Clock.Paused = paused;
            var end = graduation.DefenceEnd;
            if (session.Clock.Now < end)
            {
                bool drain = session.SuppressTimeDrain;
                session.SuppressTimeDrain = true;
                session.Clock.JumpTo(end);
                session.SuppressTimeDrain = drain;
            }
            session.SetBusy(false);
            routine = null;
            graduation.GradeDefence(result);
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            if (routine == null) return;
            StopCoroutine(routine);
            routine = null;
        }

#if UNITY_EDITOR
        public void Configure(FinalExamService examService, MiniGameRunner gameRunner, MiniGameDefinition definition)
        { service = examService; runner = gameRunner; game = definition; }
        public void ConfigureDefence(GraduationService grad, MiniGameDefinition definition) { graduation = grad; defenceGame = definition; }
#endif
    }
}
