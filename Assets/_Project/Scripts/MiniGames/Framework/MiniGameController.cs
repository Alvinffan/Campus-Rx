using System;
using CampusRx.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CampusRx.MiniGames
{
    /// <summary>
    /// Root component of every mini-game scene (one per scene, on a root GameObject).
    /// The <see cref="MiniGameRunner"/> loads the scene additively, calls <see cref="Begin"/>, and waits for
    /// <see cref="Complete"/>. Mini-games never touch the session or other main-game state themselves:
    /// they only report a <see cref="MiniGameResult"/>.
    ///
    /// Opened on its own in the editor (only scene loaded), the controller starts itself with
    /// <see cref="CreateStandaloneRequest"/> so the game can be tested without the campus.
    /// </summary>
    public abstract class MiniGameController : MonoBehaviour
    {
        [Header("Standalone testing (scene opened on its own)")]
        [Tooltip("Loaded into Loc only when nothing else initialised it (no GameSession around).")]
        [SerializeField] LocalizationConfig standaloneLocalization;
        [Tooltip("Start automatically when this is the only loaded scene.")]
        [SerializeField] bool autoStartStandalone = true;
        [Tooltip("Objects only wanted when the scene runs on its own (e.g. a camera); deactivated when loaded by a runner.")]
        [SerializeField] GameObject[] standaloneOnly;

        Action<MiniGameResult> onComplete;

        public bool IsRunning { get; private set; }
        public MiniGameRequest Request { get; private set; }

        /// <summary>Start the game. Called once by the runner (or by Start when standalone).</summary>
        public void Begin(MiniGameRequest request, Action<MiniGameResult> completed)
        {
            if (IsRunning)
            {
                Debug.LogWarning($"[Campus Rx] {GetType().Name}: Begin called while already running.", this);
                return;
            }
            Request = request ?? new MiniGameRequest();
            onComplete = completed;
            IsRunning = true;
            OnBegin(Request);
        }

        /// <summary>End the game now with no rewards (e.g. the runner is shutting down).</summary>
        public void Abort() => Complete(MiniGameResult.Aborted());

        /// <summary>Report the result and stop. Safe to call once; later calls are ignored.</summary>
        protected void Complete(MiniGameResult result)
        {
            if (!IsRunning)
                return;
            IsRunning = false;
            OnEnd();
            var callback = onComplete;
            onComplete = null;
            callback?.Invoke(result ?? MiniGameResult.Aborted());
        }

        /// <summary>Set up and show the game for <paramref name="request"/>.</summary>
        protected abstract void OnBegin(MiniGameRequest request);

        /// <summary>Called when the game ends (completed or aborted), before the result is handed back.</summary>
        protected virtual void OnEnd() { }

        /// <summary>The request used when the scene is played on its own.</summary>
        protected virtual MiniGameRequest CreateStandaloneRequest() =>
            new MiniGameRequest { seed = Environment.TickCount, standalone = true };

        protected virtual void Awake()
        {
            // Loaded additively next to the campus: the campus camera renders, so drop standalone helpers.
            if (SceneManager.sceneCount > 1 && standaloneOnly != null)
                foreach (var go in standaloneOnly)
                    if (go != null)
                        go.SetActive(false);
        }

        protected virtual void Start()
        {
            // Loaded by a runner: the campus scene is loaded too, and the runner calls Begin.
            if (IsRunning || !autoStartStandalone || SceneManager.sceneCount != 1)
                return;
            if (!Loc.IsReady && standaloneLocalization != null)
                Loc.Init(standaloneLocalization);
            Begin(CreateStandaloneRequest(), result =>
                Debug.Log($"[Campus Rx] {GetType().Name} standalone result: {result.outcome}, " +
                          $"score {result.score}/{result.maxScore}, credits {result.creditsDelta:+0;-0;0}, mood {result.moodDelta:+0.#;-0.#;0}"));
        }

        protected virtual void OnDestroy()
        {
            // Scene unloaded under us: make sure the waiting runner hears about it.
            if (IsRunning)
                Abort();
        }
    }
}
