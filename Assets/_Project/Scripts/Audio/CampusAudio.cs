using CampusRx.Core;
using CampusRx.Phone;
using CampusRx.Player;
using UnityEngine;

namespace CampusRx.Audio
{
    /// <summary>
    /// Campus sound manager (on Game Systems): the class bell at every class start / end, birds by day and crickets
    /// at night around the player, footsteps from the player's movement, a ping for phone messages and a pop for
    /// toasts. Uses recorded clips from <see cref="AudioConfig"/> where given, otherwise <see cref="SoundSynth"/>.
    /// </summary>
    public sealed class CampusAudio : MonoBehaviour
    {
        [SerializeField] GameSession session;
        [SerializeField] AudioConfig config;
        [SerializeField] PhoneService phone;
        [SerializeField] PlayerController player;

        AudioClip bell, night, notify, toast, canteen, swan, cat;
        AudioSource animalSource;
        AudioSource[] canteenSources = System.Array.Empty<AudioSource>();
        AudioClip[] birds, steps;
        AudioSource ui, bellSource, nightSource, birdSource, stepSource;
        float birdTimer;
        Vector3 lastPos;
        float strideLeft;
        int stepIndex;
        bool subscribed;

        public int BellsRung { get; private set; }
        public int StepsPlayed { get; private set; }
        public int BirdsPlayed { get; private set; }
        public int CanteenSources => canteenSources.Length;

        void Awake()
        {
            if (config == null)
                return;
            int sr = config.sampleRate;
            bell = config.bellClip != null ? config.bellClip : SoundSynth.Bell(sr);
            night = config.nightLoopClip != null ? config.nightLoopClip : SoundSynth.NightLoop(sr);
            notify = config.notifyClip != null ? config.notifyClip : SoundSynth.Notify(sr);
            toast = config.toastClip != null ? config.toastClip : SoundSynth.Toast(sr);
            canteen = config.canteenLoopClip != null ? config.canteenLoopClip : SoundSynth.CanteenLoop(sr);
            swan = config.swanClip != null ? config.swanClip : SoundSynth.SwanHonks(sr);
            cat = config.catClip != null ? config.catClip : SoundSynth.CatMeow(sr);
            birds = config.birdClips != null && config.birdClips.Length > 0 ? config.birdClips : MakeBirds(sr);
            steps = config.footstepClips != null && config.footstepClips.Length > 0 ? config.footstepClips : MakeSteps(sr);

            ui = Source("UI", false);
            bellSource = Source("Bell", false);
            nightSource = Source("Night", false);
            nightSource.clip = night;
            nightSource.loop = true;
            nightSource.volume = 0f;
            birdSource = Source("Birds", true);
            birdSource.minDistance = 6f;
            birdSource.maxDistance = 60f;
            stepSource = Source("Steps", false);
            animalSource = Source("Animals", true);
            animalSource.minDistance = config.animalDistance.x;
            animalSource.maxDistance = config.animalDistance.y;
            birdTimer = Random.Range(config.birdInterval.x, config.birdInterval.y);
        }

        static AudioClip[] MakeBirds(int sr)
        {
            var a = new AudioClip[6];
            for (int i = 0; i < a.Length; i++) a[i] = SoundSynth.Bird(i, sr);
            return a;
        }

        static AudioClip[] MakeSteps(int sr)
        {
            var a = new AudioClip[4];
            for (int i = 0; i < a.Length; i++) a[i] = SoundSynth.Footstep(i, sr);
            return a;
        }

        AudioSource Source(string name, bool spatial)
        {
            var go = new GameObject("Audio_" + name);
            go.transform.SetParent(transform, false);
            var s = go.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.spatialBlend = spatial ? 1f : 0f;
            s.rolloffMode = AudioRolloffMode.Linear;
            return s;
        }

        void OnEnable()
        {
            if (config == null || session == null)
                return;
            if (session.Clock != null)
                session.Clock.MinuteChanged += OnMinute;
            session.ToastRequested += OnToast;
            if (phone != null)
                phone.Posted += OnPosted;
            CampusRx.Wildlife.WildlifeSounds.Called += OnAnimal;
            subscribed = true;
            if (player != null)
                lastPos = player.transform.position;
        }

        void OnDisable()
        {
            if (!subscribed)
                return;
            subscribed = false;
            if (session.Clock != null)
                session.Clock.MinuteChanged -= OnMinute;
            session.ToastRequested -= OnToast;
            if (phone != null)
                phone.Posted -= OnPosted;
            CampusRx.Wildlife.WildlifeSounds.Called -= OnAnimal;
        }

        public int AnimalCallsPlayed { get; private set; }

        void OnAnimal(CampusRx.Wildlife.AnimalCall call, Vector3 at)
        {
            if (animalSource == null) return;
            var clip = call == CampusRx.Wildlife.AnimalCall.SwanHonks ? swan : cat;
            if (clip == null) return;
            animalSource.transform.position = at + Vector3.up * 0.5f;
            animalSource.pitch = Random.Range(0.94f, 1.06f);
            animalSource.PlayOneShot(clip, config.animalVolume * config.masterVolume * GameSettings.EffectsVolume);
            AnimalCallsPlayed++;
        }

        void Start()
        {
            if (nightSource != null)
                nightSource.Play();
            // One looping 3D murmur per canteen, at the place marker.
            if (config != null && session != null && session.Campus != null && config.canteenPlaceIds != null)
            {
                var list = new System.Collections.Generic.List<AudioSource>();
                foreach (var id in config.canteenPlaceIds)
                {
                    if (!session.Campus.TryGet(id, out var place))
                        continue;
                    var src = Source("Canteen_" + id, true);
                    src.transform.position = place.transform.position + Vector3.up * 2f;
                    src.clip = canteen;
                    src.loop = true;
                    src.minDistance = config.canteenDistance.x;
                    src.maxDistance = config.canteenDistance.y;
                    src.volume = 0f;
                    src.time = Random.Range(0f, canteen.length * 0.9f);
                    src.Play();
                    list.Add(src);
                }
                canteenSources = list.ToArray();
            }
        }

        // ------------------------------------------------------------------ events

        void OnMinute(GameTime now)
        {
            if (!config.bellsEnabled || session.Schedule == null || session.Schedule.sessions == null)
                return;
            int minute = now.MinuteOfDay;
            foreach (var s in session.Schedule.sessions)
            {
                if (s == null || !s.IsOn(now.Weekday))
                    continue;
                if (s.start.Minutes == minute || s.end.Minutes == minute)
                {
                    RingBell();
                    return;
                }
            }
        }

        public void RingBell()
        {
            if (bellSource == null)
                return;
            bellSource.PlayOneShot(bell, config.bellVolume * config.masterVolume * GameSettings.EffectsVolume);
            BellsRung++;
        }

        void OnToast(string _)
        {
            if (ui != null)
                ui.PlayOneShot(toast, config.toastVolume * config.masterVolume * GameSettings.EffectsVolume);
        }

        void OnPosted(PhoneMessage _)
        {
            if (ui != null)
                ui.PlayOneShot(notify, config.notifyVolume * config.masterVolume * GameSettings.EffectsVolume);
        }

        // ------------------------------------------------------------------ per frame

        void Update()
        {
            if (config == null || session == null || session.Clock == null)
                return;
            float dt = Time.deltaTime;
            int hour = session.Clock.Now.Hour;
            bool day = hour >= config.birdHours.x && hour < config.birdHours.y;
            bool nightTime = hour >= config.nightFromHour || hour < config.birdHours.x;

            // Night loop fades with the hour.
            float target = nightTime ? config.nightVolume * config.masterVolume * GameSettings.AmbienceVolume : 0f;
            nightSource.volume = Mathf.MoveTowards(nightSource.volume, target, dt / config.nightFade * Mathf.Max(0.01f, config.nightVolume));

            // Canteen murmur: full at meal times, quiet otherwise.
            if (canteenSources.Length > 0)
            {
                float h = session.Clock.Now.MinuteOfDay / 60f;
                bool meal = false;
                if (config.canteenMealHours != null)
                    foreach (var m in config.canteenMealHours)
                        if (h >= m.x && h < m.y) { meal = true; break; }
                float cv = config.canteenVolume * config.masterVolume * GameSettings.AmbienceVolume * (meal ? 1f : config.canteenOffHoursFactor);
                foreach (var src in canteenSources)
                    src.volume = Mathf.MoveTowards(src.volume, cv, dt * 0.25f);
            }

            // Birds around the player (they keep quiet in the rain).
            if (day && player != null && CampusRx.Weather.WeatherService.RainAmount < 0.3f)
            {
                birdTimer -= dt;
                if (birdTimer <= 0f)
                {
                    birdTimer = Random.Range(config.birdInterval.x, config.birdInterval.y);
                    Vector2 dir = Random.insideUnitCircle.normalized * Random.Range(config.birdDistance.x, config.birdDistance.y);
                    birdSource.transform.position = player.transform.position + new Vector3(dir.x, Random.Range(4f, 10f), dir.y);
                    birdSource.pitch = Random.Range(0.9f, 1.15f);
                    birdSource.PlayOneShot(birds[Random.Range(0, birds.Length)], config.birdVolume * config.masterVolume * GameSettings.AmbienceVolume);
                    BirdsPlayed++;
                }
            }

            // Footsteps from horizontal movement while grounded.
            if (player != null)
            {
                Vector3 p = player.transform.position;
                Vector3 delta = p - lastPos;
                lastPos = p;
                delta.y = 0f;
                float dist = delta.magnitude;
                float speed = dt > 0f ? dist / dt : 0f;
                if (player.IsGrounded && speed > config.minStepSpeed && dist < 2f && !session.IsBusy)
                {
                    strideLeft -= dist;
                    if (strideLeft <= 0f)
                    {
                        strideLeft = config.strideLength * Mathf.Lerp(1f, 1.4f, Mathf.InverseLerp(3f, 7f, speed));
                        stepSource.pitch = Random.Range(config.footstepPitch.x, config.footstepPitch.y);
                        stepSource.PlayOneShot(steps[stepIndex++ % steps.Length], config.footstepVolume * config.masterVolume * GameSettings.EffectsVolume);
                        StepsPlayed++;
                    }
                }
            }
        }

#if UNITY_EDITOR
        public void Configure(GameSession owner, AudioConfig settings, PhoneService phoneService, PlayerController playerController)
        {
            session = owner;
            config = settings;
            phone = phoneService;
            player = playerController;
        }
#endif
    }
}
