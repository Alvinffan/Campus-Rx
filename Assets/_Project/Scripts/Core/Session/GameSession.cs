using System;
using UnityEngine;

namespace CampusRx.Core
{
    /// <summary>
    /// The running game: owns the player's stats, holds references to the clock, timetable and campus,
    /// and is the one object gameplay scripts talk to. One per gameplay scene; wired by the campus builder.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public sealed class GameSession : MonoBehaviour
    {
        [SerializeField] GameClock clock;
        [SerializeField] ClassSchedule schedule;
        [SerializeField] StatsConfig statsConfig;
        [SerializeField] LocalizationConfig localization;
        [SerializeField] CampusDirectory campus;
        [SerializeField] Transform player;

        PlayerStats stats;
        bool lowEnergyWarned;

        public GameClock Clock => clock;
        public ClassSchedule Schedule => schedule;
        public StatsConfig StatsConfig => statsConfig;
        public CampusDirectory Campus => campus;
        public Transform Player => player;
        /// <summary>Read-only view; change stats through <see cref="ModifyStats"/> / <see cref="SetStats"/>.</summary>
        public PlayerStats Stats => stats;

        public event Action StatsChanged;
        /// <summary>A short, already-localized message for the HUD.</summary>
        public event Action<string> ToastRequested;
        /// <summary>
        /// While a centred panel (shop, menu) is open, set this to the panel's half width: toasts then line up to the
        /// right of it instead of covering it. 0 = centred.
        /// </summary>
        public float ToastSideOffset { get; set; }
        /// <summary>True while a scripted action (sleeping, attending class) runs: player input should pause.</summary>
        public event Action<bool> BusyChanged;

        public bool IsBusy { get; private set; }

        /// <summary>
        /// While true, time passing (ticks or jumps) doesn't drain energy. Scripted actions (sleep, class, meals)
        /// set this around their clock jump so their own configured costs are the whole effect.
        /// </summary>
        public bool SuppressTimeDrain { get; set; }

        void Awake()
        {
            Loc.Init(localization);
            stats = statsConfig != null ? statsConfig.CreateStartingStats() : new PlayerStats();
            if (clock == null || schedule == null || statsConfig == null || localization == null)
                Debug.LogError($"[Campus Rx] {nameof(GameSession)} on '{name}' is missing references (clock / schedule / stats / localization).", this);
        }

        void OnEnable()
        {
            if (clock == null)
                return;
            clock.MinuteChanged += OnMinute;
            clock.Jumped += OnJumped;
        }

        void OnDisable()
        {
            if (clock == null)
                return;
            clock.MinuteChanged -= OnMinute;
            clock.Jumped -= OnJumped;
        }

        void OnMinute(GameTime time)
        {
            if (statsConfig == null || SuppressTimeDrain)
                return;
            ModifyStats(energy: -statsConfig.energyDrainPerHour / 60f, notify: time.Minute == 0);
        }

        void OnJumped(GameTime from, GameTime to)
        {
            if (statsConfig == null || to <= from || SuppressTimeDrain)
                return;
            ModifyStats(energy: -statsConfig.energyDrainPerHour * (to - from) / 60f);
        }

        /// <summary>Add (or subtract) stats, clamped to the config limits.</summary>
        /// <param name="notify">Raise StatsChanged (pass false for tiny per-minute drains to avoid UI churn).</param>
        public void ModifyStats(int credits = 0, float energy = 0f, float mood = 0f, int money = 0, bool notify = true, int favor = 0)
        {
            stats.favor = Mathf.Clamp(stats.favor + favor, 0, statsConfig != null ? statsConfig.maxFavor : 100);
            stats.credits = Mathf.Max(0, stats.credits + credits);
            stats.money = Mathf.Max(0, stats.money + money);
            float maxEnergy = statsConfig != null ? statsConfig.maxEnergy : 100f;
            float maxMood = statsConfig != null ? statsConfig.maxMood : 100f;
            stats.energy = Mathf.Clamp(stats.energy + energy, 0f, maxEnergy);
            stats.mood = Mathf.Clamp(stats.mood + mood, 0f, maxMood);

            if (statsConfig != null)
            {
                if (stats.energy <= statsConfig.lowEnergyWarning && !lowEnergyWarned)
                {
                    lowEnergyWarned = true;
                    Toast("toast.low_energy");
                }
                else if (stats.energy > statsConfig.lowEnergyWarning)
                {
                    lowEnergyWarned = false;
                }
            }
            if (notify)
                StatsChanged?.Invoke();
        }

        /// <summary>Replace all stats (loading a save).</summary>
        public void SetStats(PlayerStats value)
        {
            stats = value != null ? value.Clone() : statsConfig.CreateStartingStats();
            StatsChanged?.Invoke();
        }

        /// <summary>Show a localized HUD message: <c>Toast("toast.saved")</c>.</summary>
        public void Toast(string key, params object[] args) => ToastRequested?.Invoke(Loc.Get(key, args));

        /// <summary>Asks the follow camera to swing round and show the player and <c>subject</c> side by side (e.g. petting a cat).</summary>
        public event Action<Vector3> SideViewRequested;
        public void RequestSideView(Vector3 subject) => SideViewRequested?.Invoke(subject);

        /// <summary>Place id the phone map highlights over the next class (e.g. a delivery target); null = none.</summary>
        public string NavigationTargetId { get; set; }

        /// <summary>Destination the player picked on the big map (a place); beats classes and quests until reached.</summary>
        public string ManualNavigationPlaceId { get; set; }

        /// <summary>A free point picked on the big map (world space); beats everything until reached.</summary>
        public Vector3? ManualNavigationPoint { get; set; }

        public bool HasManualNavigation => ManualNavigationPoint.HasValue || !string.IsNullOrEmpty(ManualNavigationPlaceId);

        public void ClearManualNavigation()
        {
            ManualNavigationPlaceId = null;
            ManualNavigationPoint = null;
        }

        /// <summary>The player's gender (new-game choice, saved). Female switches the text variant to "f".</summary>
        public PlayerGender Gender { get; private set; }
        public event Action GenderChanged;

        public void SetGender(PlayerGender gender)
        {
            Loc.Variant = gender == PlayerGender.Female ? "f" : "";
            if (Gender == gender)
                return;
            Gender = gender;
            GenderChanged?.Invoke();
        }

        /// <summary>A full-screen UI (the phone) has focus: movement, camera and interaction pause, time keeps running.</summary>
        public bool UiOpen { get; private set; }
        public event Action<bool> UiOpenChanged;

        /// <summary>True while the player shouldn't move or interact (busy action or open UI).</summary>
        public bool InputLocked => IsBusy || UiOpen;

        public void SetUiOpen(bool open)
        {
            if (UiOpen == open)
                return;
            UiOpen = open;
            UiOpenChanged?.Invoke(open);
        }

        /// <summary>Mark a scripted action as running (blocks interaction / movement).</summary>
        public void SetBusy(bool busy)
        {
            if (IsBusy == busy)
                return;
            IsBusy = busy;
            BusyChanged?.Invoke(busy);
        }

        /// <summary>Move the player (teleport): disables the CharacterController for the move.</summary>
        public void TeleportPlayer(Vector3 position, float yaw)
        {
            if (player == null)
                return;
            var cc = player.GetComponent<CharacterController>();
            if (cc != null)
                cc.enabled = false;
            player.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            if (cc != null)
                cc.enabled = true;
        }
    }
}
