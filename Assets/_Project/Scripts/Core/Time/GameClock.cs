using System;
using UnityEngine;

namespace CampusRx.Core
{
    /// <summary>
    /// Runs in-game time. Ticks one minute per <see cref="TimeConfig.realSecondsPerGameMinute"/>,
    /// raises events on each minute / period / day, and can jump forward (sleep, attending class).
    /// </summary>
    public sealed class GameClock : MonoBehaviour
    {
        [SerializeField] TimeConfig config;

        GameTime now;
        float accumulator;
        DayPeriod currentPeriod;

        public TimeConfig Config => config;
        public GameTime Now => now;
        public DayPeriod CurrentPeriod => currentPeriod;
        public bool Paused { get; set; }
        /// <summary>Multiplies clock speed (dev fast-forward). 1 = normal.</summary>
        public float SpeedMultiplier { get; set; } = 1f;

        /// <summary>Every in-game minute, including each minute crossed by normal ticking (not by jumps).</summary>
        public event Action<GameTime> MinuteChanged;
        public event Action<DayPeriod> PeriodChanged;
        /// <summary>New day index.</summary>
        public event Action<int> DayChanged;
        /// <summary>(from, to) after a jump or a load. Listeners should refresh fully rather than replay minutes.</summary>
        public event Action<GameTime, GameTime> Jumped;

        void Awake()
        {
            if (config == null)
            {
                Debug.LogError($"{nameof(GameClock)} on '{name}' has no {nameof(TimeConfig)} assigned.", this);
                enabled = false;
                return;
            }
            now = new GameTime(config.startDay, config.startTime.Minutes);
            currentPeriod = FindPeriod(now);
        }

        void Update()
        {
            if (Paused)
                return;
            accumulator += Time.deltaTime * SpeedMultiplier;
            float step = config.realSecondsPerGameMinute;
            int ticks = 0;
            while (accumulator >= step && ticks < config.maxMinutesPerFrame)
            {
                accumulator -= step;
                ticks++;
                Tick();
            }
            if (ticks == config.maxMinutesPerFrame)
                accumulator = Mathf.Min(accumulator, step);
        }

        void Tick()
        {
            int previousDay = now.Day;
            now = now.AddMinutes(1);
            MinuteChanged?.Invoke(now);
            if (now.Day != previousDay)
                DayChanged?.Invoke(now.Day);
            UpdatePeriod();
        }

        /// <summary>Jump forward to <paramref name="target"/> (ignored if not in the future).</summary>
        public void JumpTo(GameTime target)
        {
            if (target <= now)
                return;
            SetTime(target);
        }

        /// <summary>Set the time in either direction (loading a save). Raises Jumped, then day / period / minute events.</summary>
        public void SetTime(GameTime target)
        {
            var from = now;
            now = target;
            accumulator = 0f;
            Jumped?.Invoke(from, now);
            if (now.Day != from.Day)
                DayChanged?.Invoke(now.Day);
            UpdatePeriod();
            MinuteChanged?.Invoke(now);
        }

        void UpdatePeriod()
        {
            var period = FindPeriod(now);
            if (period == currentPeriod)
                return;
            currentPeriod = period;
            if (period != null)
                PeriodChanged?.Invoke(period);
        }

        /// <summary>The period containing <paramref name="time"/>; before the first period of the day, the last one (night) applies.</summary>
        public DayPeriod FindPeriod(GameTime time)
        {
            var periods = config.periods;
            if (periods == null || periods.Length == 0)
                return null;
            int minute = time.MinuteOfDay;
            DayPeriod found = periods[periods.Length - 1];
            foreach (var p in periods)
                if (p.start.Minutes <= minute)
                    found = p;
            return found;
        }
    }
}
