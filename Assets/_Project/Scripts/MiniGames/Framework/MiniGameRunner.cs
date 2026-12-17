using System;
using System.Collections;
using System.Collections.Generic;
using CampusRx.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace CampusRx.MiniGames
{
    /// <summary>
    /// Runs mini-games: loads the game's scene additively, finds its <see cref="MiniGameController"/> among the
    /// scene's root objects, passes the request, waits for the result, applies the stat deltas to the session,
    /// unloads the scene and calls back. Lives on the Game Systems object.
    ///
    /// While a game runs, the player's gameplay action map ("Player": move, look, jump, interact) is disabled,
    /// so the character and camera stay put without the HUD's busy blackout. Mini-games read their own input
    /// (keyboard / gamepad devices directly, or their own action maps).
    /// </summary>
    public sealed class MiniGameRunner : MonoBehaviour
    {
        [SerializeField] GameSession session;
        [Tooltip("The project's input actions; the map below is disabled while a mini-game runs.")]
        [SerializeField] InputActionAsset inputActions;
        [Tooltip("Action map paused while a mini-game runs (movement, camera, interaction).")]
        [SerializeField] string pausedActionMap = "Player";
        [Tooltip("Stop the game clock while a mini-game runs (callers that already paused it are unaffected).")]
        [SerializeField] bool pauseClock = true;

        readonly List<GameObject> rootBuffer = new List<GameObject>();
        Coroutine routine;
        MiniGameController activeController;
        Action<MiniGameResult> pendingFinished;
        InputActionMap pausedMap;
        bool mapWasEnabled;
        bool clockWasPaused;

        public bool IsRunning => routine != null;
        /// <summary>Raised with true when a mini-game starts loading and false once it is unloaded.</summary>
        public event Action<bool> RunningChanged;

        /// <summary>True if <paramref name="game"/> can be started now (configured, in Build Settings, nothing running).</summary>
        public bool CanRun(MiniGameDefinition game) => !IsRunning && IsPlayable(game);

        /// <summary>True if the game's scene is set and included in Build Settings.</summary>
        public static bool IsPlayable(MiniGameDefinition game) =>
            game != null && !string.IsNullOrEmpty(game.scenePath) &&
            SceneUtility.GetBuildIndexByScenePath(game.scenePath) >= 0;

        /// <summary>
        /// Start <paramref name="game"/>. <paramref name="finished"/> is called exactly once with the result
        /// (stats already applied), or not at all if this returns false.
        /// </summary>
        public bool TryRun(MiniGameDefinition game, MiniGameRequest request, Action<MiniGameResult> finished)
        {
            if (!isActiveAndEnabled || !CanRun(game))
            {
                if (game != null && !IsPlayable(game))
                    Debug.LogWarning($"[Campus Rx] MiniGameRunner: '{game.id}' scene '{game.scenePath}' is not in Build Settings.", this);
                return false;
            }
            request ??= new MiniGameRequest();
            if (string.IsNullOrEmpty(request.gameId))
                request.gameId = game.id;
            pendingFinished = finished;
            routine = StartCoroutine(Run(game, request));
            return true;
        }

        IEnumerator Run(MiniGameDefinition game, MiniGameRequest request)
        {
            PauseWorld(true);
            RunningChanged?.Invoke(true);

            MiniGameResult result = null;
            Scene scene = default;
            var load = SceneManager.LoadSceneAsync(game.scenePath, LoadSceneMode.Additive);
            if (load == null)
            {
                Debug.LogError($"[Campus Rx] MiniGameRunner: could not load '{game.scenePath}'.", this);
            }
            else
            {
                yield return load;
                scene = SceneManager.GetSceneByPath(game.scenePath);
                activeController = FindController(scene);
                if (activeController == null)
                {
                    Debug.LogError($"[Campus Rx] MiniGameRunner: no {nameof(MiniGameController)} on a root object of '{game.scenePath}'.", this);
                }
                else
                {
                    bool done = false;
                    activeController.Begin(request, r =>
                    {
                        result = r;
                        done = true;
                    });
                    // The controller may be destroyed without completing (it aborts in OnDestroy, but be safe).
                    while (!done && activeController != null)
                        yield return null;
                }
            }

            activeController = null;
            result ??= MiniGameResult.Aborted();
            if (scene.IsValid() && scene.isLoaded)
            {
                var unload = SceneManager.UnloadSceneAsync(scene);
                if (unload != null)
                    yield return unload;
            }

            Apply(result);
            routine = null;
            PauseWorld(false);
            RunningChanged?.Invoke(false);
            InvokeFinished(result);
        }

        void InvokeFinished(MiniGameResult result)
        {
            var callback = pendingFinished;
            pendingFinished = null;
            try
            {
                callback?.Invoke(result);
            }
            catch (Exception e)
            {
                Debug.LogException(e, this);
            }
        }

        MiniGameController FindController(Scene scene)
        {
            if (!scene.IsValid() || !scene.isLoaded)
                return null;
            rootBuffer.Clear();
            scene.GetRootGameObjects(rootBuffer);
            MiniGameController found = null;
            foreach (var root in rootBuffer)
            {
                if (root.TryGetComponent(out MiniGameController controller))
                {
                    if (found != null)
                        Debug.LogWarning($"[Campus Rx] MiniGameRunner: '{scene.path}' has more than one {nameof(MiniGameController)}; using '{found.name}'.", this);
                    else
                        found = controller;
                }
            }
            rootBuffer.Clear();
            return found;
        }

        void Apply(MiniGameResult result)
        {
            if (session == null)
            {
                Debug.LogWarning("[Campus Rx] MiniGameRunner has no GameSession; result not applied.", this);
                return;
            }
            if (result.creditsDelta != 0 || result.moodDelta != 0f || result.energyDelta != 0f)
                session.ModifyStats(credits: result.creditsDelta, energy: result.energyDelta, mood: result.moodDelta);
        }

        void PauseWorld(bool pause)
        {
            if (pause)
            {
                pausedMap = inputActions != null && !string.IsNullOrEmpty(pausedActionMap)
                    ? inputActions.FindActionMap(pausedActionMap)
                    : null;
                mapWasEnabled = pausedMap != null && pausedMap.enabled;
                if (mapWasEnabled)
                    pausedMap.Disable();
                if (pauseClock && session != null && session.Clock != null)
                {
                    clockWasPaused = session.Clock.Paused;
                    session.Clock.Paused = true;
                }
            }
            else
            {
                if (mapWasEnabled && pausedMap != null)
                    pausedMap.Enable();
                pausedMap = null;
                mapWasEnabled = false;
                if (pauseClock && session != null && session.Clock != null)
                    session.Clock.Paused = clockWasPaused;
            }
        }

        void OnDisable()
        {
            if (routine == null)
                return;
            // Leaving play mode / tearing down the scene: never leave input disabled.
            StopCoroutine(routine);
            routine = null;
            if (activeController != null)
                activeController.Abort();
            activeController = null;
            PauseWorld(false);
            RunningChanged?.Invoke(false);
            InvokeFinished(MiniGameResult.Aborted()); // callers must not stay waiting (stats are not applied)
        }
    }
}
