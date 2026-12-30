using CampusRx.Core;
using CampusRx.Shop;
using UnityEngine;

namespace CampusRx.Weather
{
    /// <summary>
    /// Daily showers picked from the day number (deterministic, nothing to save). While it rains: rain particles
    /// around the player (stopped indoors), a rain loop, an overcast sky (DayLighting.Overcast), no birdsong; outdoors
    /// without the shop umbrella the player's mood drops, with it the umbrella opens over their head.
    /// </summary>
    public sealed class WeatherService : MonoBehaviour
    {
        [SerializeField] GameSession session;
        [SerializeField] WeatherConfig config;
        [SerializeField] DayLighting lighting;
        [SerializeField] ShopService shop;
        [SerializeField] ParticleSystem rain;
        [SerializeField] AudioSource rainAudio;
        [SerializeField] GameObject umbrella;
        [SerializeField] SnowDay snow;

        /// <summary>0..1 rain strength right now (read by audio / wildlife).</summary>
        public static float RainAmount { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => RainAmount = 0f;

        int plannedDay = -1, startMinute, endMinute;
        bool rainsToday;
        float amount, checkTimer, wetMoodAccum;
        bool indoors, toastedWet, toastedUmbrella;
        int? debugForce;
        GameTime lastTime;
        bool hasLastTime;

        static readonly int WindScaleId = Shader.PropertyToID("_CampusWindScale");
        public bool IsRaining => amount > 0.5f;
        public bool Indoors => indoors;
        public bool UmbrellaOpen => umbrella != null && umbrella.activeSelf;

        /// <summary>Rain planned for <paramref name="day"/>: start / end minute of the day.</summary>
        public bool ForecastFor(int day, out int start, out int end)
        {
            start = end = 0;
            if (config == null || day < config.dryDaysAtStart) return false;
            if (snow != null && snow.IsSnowDay(day)) return false; // 初雪: no rain on the snow day
            var rng = new System.Random(config.seed * 7919 + day * 104729);
            if (rng.NextDouble() >= config.rainChancePerDay) return false;
            start = rng.Next(config.startHours.x, config.startHours.y + 1) * 60 + rng.Next(0, 60);
            end = Mathf.Min(24 * 60 - 1, start + rng.Next(config.durationMinutes.x, config.durationMinutes.y + 1));
            return true;
        }

        void Awake()
        {
            if (rainAudio != null)
            {
                if (rainAudio.clip == null) rainAudio.clip = CampusRx.Audio.SoundSynth.RainLoop(AudioSettings.outputSampleRate > 0 ? AudioSettings.outputSampleRate : 44100);
                rainAudio.loop = true;
                rainAudio.volume = 0f;
            }
            if (umbrella != null) umbrella.SetActive(false);
        }

        void Update()
        {
            if (session == null || config == null || session.Clock == null) return;
            var now = session.Clock.Now;
            if (now.Day != plannedDay)
            {
                plannedDay = now.Day;
                rainsToday = ForecastFor(now.Day, out startMinute, out endMinute);
            }
            int m = now.MinuteOfDay;
            bool want = debugForce.HasValue ? debugForce.Value == 1 : rainsToday && m >= startMinute && m < endMinute;
            float step = Time.deltaTime / config.fadeSeconds;
            amount = Mathf.MoveTowards(amount, want ? 1f : 0f, step);
            RainAmount = amount;

            checkTimer -= Time.deltaTime;
            if (checkTimer <= 0f) { checkTimer = 0.3f; indoors = IsIndoors(); }

            if (lighting != null) lighting.Overcast = Mathf.Max(amount * config.overcast, SnowDay.Sky);
            Shader.SetGlobalFloat(WindScaleId, 1f + amount * config.rainWindBoost);
            var player = session.Player;
            if (rain != null)
            {
                if (player != null) rain.transform.position = player.position + Vector3.up * 12f;
                var em = rain.emission;
                em.rateOverTime = indoors ? 0f : amount * config.dropsPerSecond;
                if (amount > 0.01f && !rain.isPlaying) rain.Play();
                if (amount <= 0.01f && rain.isPlaying) rain.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }
            if (rainAudio != null)
            {
                float v = amount * config.volume * GameSettings.AmbienceVolume * (indoors ? config.indoorVolume : 1f);
                rainAudio.volume = v;
                if (v > 0.001f && !rainAudio.isPlaying) rainAudio.Play();
                else if (v <= 0.001f && rainAudio.isPlaying) rainAudio.Stop();
            }

            bool outsideInRain = amount > 0.5f && !indoors && player != null;
            bool hasUmbrella = shop != null && shop.Owns(UmbrellaId);
            if (umbrella != null)
            {
                bool show = outsideInRain && hasUmbrella && !session.IsBusy;
                if (umbrella.activeSelf != show) umbrella.SetActive(show);
            }
            // Getting wet: mood per game minute outdoors without an umbrella.
            int minutes = hasLastTime ? now - lastTime : 0;
            lastTime = now; hasLastTime = true;
            if (outsideInRain && !hasUmbrella && minutes > 0 && minutes < 30 && !session.IsBusy)
            {
                if (!toastedWet) { toastedWet = true; session.Toast("weather.wet"); }
                wetMoodAccum += config.moodPerHourWet * minutes / 60f;
                if (wetMoodAccum <= -1f)
                {
                    session.ModifyStats(mood: Mathf.Ceil(wetMoodAccum), notify: false);
                    wetMoodAccum -= Mathf.Ceil(wetMoodAccum);
                }
            }
            if (outsideInRain && hasUmbrella && !toastedUmbrella) { toastedUmbrella = true; session.Toast("weather.umbrella"); }
            if (amount <= 0.01f) { toastedWet = false; toastedUmbrella = false; }
        }

        public const string UmbrellaId = "umbrella";

        bool IsIndoors()
        {
            if (session.Campus == null || session.Player == null) return false;
            var places = session.Campus.Places;
            for (int i = 0; i < places.Count; i++)
                if (places[i] != null && places[i].ContainsPoint(session.Player.position, 0.5f)) return true;
            return false;
        }

        /// <summary>Playtest / debug: force rain on (true), off (false) or back to the forecast (null).</summary>
        public void DebugForce(bool? raining) { debugForce = raining.HasValue ? (raining.Value ? 1 : 0) : (int?)null; }
        public void DebugSnap() { amount = debugForce == 1 ? 1f : 0f; RainAmount = amount; checkTimer = 0f; }

#if UNITY_EDITOR
        public void SetSnow(SnowDay s) => snow = s;
        public void Configure(GameSession owner, WeatherConfig settings, DayLighting dayLighting, ShopService shopService,
            ParticleSystem rainParticles, AudioSource audio, GameObject umbrellaModel)
        {
            session = owner; config = settings; lighting = dayLighting; shop = shopService; rain = rainParticles; rainAudio = audio; umbrella = umbrellaModel;
        }
#endif
    }
}
