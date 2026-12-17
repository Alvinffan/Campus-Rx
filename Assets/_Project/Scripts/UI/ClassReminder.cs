using CampusRx.Core;
using UnityEngine;

namespace CampusRx.UI
{
    /// <summary>
    /// Toasts "class in N minutes" reminders (minutes from <see cref="ClassReminderConfig"/>) and "class has started",
    /// checked once per in-game minute.
    /// </summary>
    public sealed class ClassReminder : MonoBehaviour
    {
        [SerializeField] GameSession session;
        [SerializeField] ClassReminderConfig config;

        GameClock subscribedClock;

        void Awake()
        {
            if (session == null || config == null)
            {
                Debug.LogError($"{nameof(ClassReminder)} on '{name}' needs Session and Config assigned.", this);
                enabled = false;
            }
        }

        void OnEnable()
        {
            if (session == null || config == null)
                return;
            subscribedClock = session.Clock;
            if (subscribedClock != null)
                subscribedClock.MinuteChanged += OnMinuteChanged;
        }

        void OnDisable()
        {
            if (subscribedClock != null)
                subscribedClock.MinuteChanged -= OnMinuteChanged;
            subscribedClock = null;
        }

        void OnMinuteChanged(GameTime now)
        {
            var schedule = session.Schedule;
            if (schedule == null || schedule.sessions == null)
                return;

            if (config.announceClassStart)
            {
                foreach (var s in schedule.sessions)
                {
                    if (s != null && s.IsOn(now.Weekday) && s.start.Minutes == now.MinuteOfDay)
                        session.Toast("hud.class_started", Loc.Get(s.nameKey), Loc.Get("place." + s.placeId));
                }
            }

            var minutes = config.reminderMinutesBefore;
            if (minutes == null || minutes.Length == 0)
                return;
            if (!schedule.TryGetNext(now, out var next, out var startsAt))
                return;
            int until = startsAt - now;
            for (int i = 0; i < minutes.Length; i++)
            {
                if (minutes[i] > 0 && minutes[i] == until)
                {
                    session.Toast("hud.class_reminder", until, Loc.Get(next.nameKey), Loc.Get("place." + next.placeId));
                    break;
                }
            }
        }
    }
}
