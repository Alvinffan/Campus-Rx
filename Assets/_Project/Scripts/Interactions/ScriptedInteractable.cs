using System;
using System.Collections;
using CampusRx.Core;
using CampusRx.Player;
using UnityEngine;

namespace CampusRx.Interactions
{
    /// <summary>
    /// An interactable whose action runs behind a fade to black: go busy, wait, apply effects
    /// (<see cref="ApplyScripted"/>), wait, stop being busy, then show the queued toast.
    /// </summary>
    public abstract class ScriptedInteractable : Interactable
    {
        [SerializeField] InteractionBalance balance;

        GameSession running;
        Coroutine routine;
        bool clockWasPaused;
        string pendingToastKey;
        object[] pendingToastArgs;

        protected InteractionBalance Balance => balance;

        /// <summary>True if the action may start: config present, session usable, nothing else running.</summary>
        protected bool CanStart(GameSession session)
        {
            if (balance == null)
            {
                Debug.LogError($"[Campus Rx] {GetType().Name} on '{name}' has no {nameof(InteractionBalance)} assigned.", this);
                return false;
            }
            return session != null && session.Clock != null && !session.IsBusy && routine == null;
        }

        /// <summary>Start the fade-out / apply / fade-in sequence.</summary>
        protected void RunScripted(GameSession session)
        {
            if (!CanStart(session))
                return;
            routine = StartCoroutine(Sequence(session));
        }

        /// <summary>Apply the action's effects while the screen is black.</summary>
        protected abstract void ApplyScripted(GameSession session);

        /// <summary>Show this toast once the screen fades back in.</summary>
        protected void QueueToast(string key, params object[] args)
        {
            pendingToastKey = key;
            pendingToastArgs = args;
        }

        /// <summary>
        /// Advance the clock without the per-hour energy drain (the action's own costs are the whole effect,
        /// and no "so tired" toast fires mid-blackout).
        /// </summary>
        protected static void JumpClockWithoutDrain(GameSession session, GameTime target)
        {
            bool previous = session.SuppressTimeDrain;
            session.SuppressTimeDrain = true;
            try
            {
                session.Clock.JumpTo(target);
            }
            finally
            {
                session.SuppressTimeDrain = previous;
            }
        }

        protected static string WeekdayName(Weekday day) => Loc.Get("weekday." + (int)day);

        IEnumerator Sequence(GameSession session)
        {
            running = session;
            pendingToastKey = null;
            pendingToastArgs = null;
            clockWasPaused = session.Clock.Paused;
            session.SetBusy(true);
            if (balance.pauseClockWhileBusy)
                session.Clock.Paused = true;

            yield return new WaitForSecondsRealtime(balance.blackoutSeconds);
            try
            {
                ApplyScripted(session);
            }
            catch (Exception e)
            {
                Debug.LogException(e, this);
            }
            yield return new WaitForSecondsRealtime(balance.settleSeconds);

            Finish();
        }

        void Finish()
        {
            var session = running;
            running = null;
            routine = null;
            if (session == null)
                return;
            if (balance != null && balance.pauseClockWhileBusy && session.Clock != null)
                session.Clock.Paused = clockWasPaused;
            session.SetBusy(false);
            if (pendingToastKey != null)
            {
                session.Toast(pendingToastKey, pendingToastArgs ?? Array.Empty<object>());
                pendingToastKey = null;
                pendingToastArgs = null;
            }
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            if (routine != null)
            {
                StopCoroutine(routine);
                Finish(); // never leave the game stuck busy
            }
        }
    }
}
