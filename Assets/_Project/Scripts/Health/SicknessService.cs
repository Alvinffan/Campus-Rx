using CampusRx.Core;
using CampusRx.Phone;
using CampusRx.Player;
using CampusRx.Quests;
using CampusRx.Weather;
using UnityEngine;

namespace CampusRx.Health
{
    /// <summary>
    /// 生病: you can catch a cold from getting soaked without an umbrella, an all-nighter, running on empty for hours or
    /// the flu going round, and a stomach bug from 黑暗料理. While ill you can't sprint and energy / mood drain every
    /// game hour; a cold left untreated turns into a fever. The campus clinic (<see cref="ClinicDesk"/>) cures you.
    /// Saved as SaveData.flags "health.*"; world events health.ill / health.cured.
    /// </summary>
    public sealed class SicknessService : MonoBehaviour
    {
        const string Prefix = "health.";

        [SerializeField] GameSession session;
        [SerializeField] SicknessConfig config;
        [SerializeField] SaveService save;
        [SerializeField] WeatherService weather;
        [SerializeField] PhoneService phone;

        static string currentNameKey;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => currentNameKey = null;

        /// <summary>Name key of the current illness for the HUD (null when well).</summary>
        public static string CurrentNameKey => currentNameKey;

        string current;
        int sinceDay, immuneUntil, wetMinutes, lowMinutes, fluCheckedDay = -1, minutes;
        float drainEnergy, drainMood;
        PlayerController player;
        GameClock clock;

        public bool IsIll => !string.IsNullOrEmpty(current);
        public Illness Current => IsIll && config != null ? config.Find(current) : null;
        public int SinceDay => sinceDay;

        void OnEnable()
        {
            QuestEvents.Raised += OnEvent;
            if (save == null) return;
            save.Saving += OnSaving;
            save.Loaded += OnLoaded;
        }

        void OnDisable()
        {
            QuestEvents.Raised -= OnEvent;
            if (clock != null) clock.MinuteChanged -= OnMinute;
            clock = null;
            if (save == null) return;
            save.Saving -= OnSaving;
            save.Loaded -= OnLoaded;
        }

        void Update()
        {
            if (clock == null && session != null && session.Clock != null)
            {
                clock = session.Clock;
                clock.MinuteChanged += OnMinute;
            }
            if (player == null && session != null && session.Player != null) player = session.Player.GetComponent<PlayerController>();
            if (player != null) player.SprintBlocked = Current != null && Current.noSprint;
        }

        void OnMinute(GameTime t)
        {
            if (config == null || session == null || session.Stats == null) return;
            var ill = Current;
            if (ill == null)
            {
                bool canCatch = t.Day >= config.graceDays && t.Day >= immuneUntil;
                bool soaking = weather != null && weather.IsRaining && !weather.Indoors && !weather.UmbrellaOpen;
                wetMinutes = soaking ? wetMinutes + 1 : Mathf.Max(0, wetMinutes - 2);
                if (wetMinutes >= config.soakedMinutes)
                {
                    wetMinutes = 0;
                    if (canCatch && Random.value < config.soakedColdChance) { Catch("cold", "health.cause.rain"); return; }
                }
                lowMinutes = session.Stats.energy <= config.lowEnergy ? lowMinutes + 1 : 0;
                if (lowMinutes >= config.lowEnergyMinutes)
                {
                    lowMinutes = 0;
                    if (canCatch && Random.value < config.lowEnergyColdChance) { Catch("cold", "health.cause.tired"); return; }
                }
                if (t.Day != fluCheckedDay && t.Hour >= 7)
                {
                    fluCheckedDay = t.Day;
                    if (canCatch && Random.value < config.dailyFluChance) Catch("cold", "health.cause.flu");
                }
                return;
            }
            drainEnergy += ill.energyPerHour / 60f;
            drainMood += ill.moodPerHour / 60f;
            if (++minutes >= 60)
            {
                minutes = 0;
                if (!session.IsBusy) session.ModifyStats(energy: drainEnergy, mood: drainMood, notify: false);
                drainEnergy = 0f; drainMood = 0f;
            }
            if (!string.IsNullOrEmpty(ill.worsensTo) && t.Day - sinceDay >= ill.worsenAfterDays && config.Find(ill.worsensTo) != null)
                Catch(ill.worsensTo, "health.cause.worse");
            else if (ill.selfHealDays > 0 && t.Day - sinceDay >= ill.selfHealDays)
            {
                Cure();
                session.Toast("health.self_healed");
            }
        }

        void OnEvent(string id)
        {
            if (config == null || IsIll || session == null || session.Clock == null) return;
            int day = session.Clock.Now.Day;
            if (day < config.graceDays || day < immuneUntil) return;
            if (id == "midterm.allnighter" && Random.value < config.allNighterColdChance) Catch("cold", "health.cause.allnighter");
            else if (id == "canteen.dark" && Random.value < config.darkFoodStomachChance) Catch("stomach", "health.cause.dark_food");
        }

        /// <summary>Fall ill with <paramref name="id"/> (also the playtest hook).</summary>
        public void Catch(string id, string causeKey)
        {
            var ill = config != null ? config.Find(id) : null;
            if (ill == null || session == null || session.Clock == null) return;
            bool worse = IsIll;
            current = id;
            sinceDay = session.Clock.Now.Day;
            currentNameKey = ill.nameKey;
            drainEnergy = 0f; drainMood = 0f; minutes = 0;
            session.Toast(worse ? "health.worse" : "health.caught", Loc.Get(ill.nameKey), Loc.Get(causeKey));
            if (phone != null) phone.Post(PhoneThreads.Dorm, "phone.sender.roommate1", "health.roommate." + id);
            QuestEvents.Raise("health.ill");
        }

        /// <summary>Get better (clinic or rest); a few days of immunity follow.</summary>
        public void Cure()
        {
            if (!IsIll) return;
            current = null;
            currentNameKey = null;
            immuneUntil = session != null && session.Clock != null ? session.Clock.Now.Day + config.immuneDays : 0;
            wetMinutes = 0; lowMinutes = 0;
            if (player != null) player.SprintBlocked = false;
            QuestEvents.Raise("health.cured");
        }

        void OnSaving(SaveData data)
        {
            data.flags.RemoveAll(f => f.StartsWith(Prefix));
            if (IsIll) data.flags.Add($"{Prefix}ill={current}:{sinceDay}");
            data.flags.Add(Prefix + "immune=" + immuneUntil);
        }

        void OnLoaded(SaveData data)
        {
            current = null; currentNameKey = null; immuneUntil = 0; wetMinutes = 0; lowMinutes = 0;
            if (data.flags == null) return;
            foreach (var f in data.flags)
            {
                if (f.StartsWith(Prefix + "ill="))
                {
                    var parts = f.Substring(Prefix.Length + 4).Split(':');
                    if (parts.Length == 2 && int.TryParse(parts[1], out int d) && config != null && config.Find(parts[0]) != null)
                    {
                        current = parts[0]; sinceDay = d; currentNameKey = config.Find(current).nameKey;
                    }
                }
                else if (f.StartsWith(Prefix + "immune=")) int.TryParse(f.Substring(Prefix.Length + 7), out immuneUntil);
            }
        }

#if UNITY_EDITOR
        public void Configure(GameSession s, SicknessConfig c, SaveService sv, WeatherService w, PhoneService p)
        {
            session = s; config = c; save = sv; weather = w; phone = p;
        }
#endif
    }
}
