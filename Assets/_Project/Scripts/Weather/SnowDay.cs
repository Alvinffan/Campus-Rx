using CampusRx.Core;
using CampusRx.Events;
using CampusRx.Exams;
using CampusRx.Phone;
using CampusRx.Quests;
using UnityEngine;

namespace CampusRx.Weather
{
    /// <summary>
    /// 初雪: on one day each autumn semester (SnowDayConfig, final week) the campus wakes up white — the lawns swap to a
    /// snow texture, the grass tufts are buried, snowmen stand by the doors, flakes fall in the morning under a grey sky
    /// and a roommate shouts in the dorm chat. By the dorm, E = a snowball fight (one card on HomeBreakView); one answer
    /// leaves your own snowman there for the day. No rain on that day. Flags "snow.*"; world events snow.see /
    /// snow.play / snow.snowman. Materials are edited at runtime and restored on exit.
    /// </summary>
    public sealed class SnowDay : MonoBehaviour
    {
        [System.Serializable]
        public sealed class Surface
        {
            public Material material;
            [Tooltip("Replace the base map with the snow texture (lawns); otherwise only tint (paving).")]
            public bool snowTexture = true;
            [Tooltip("Base colour when covered (snow texture) or colour multiplier (tint only).")]
            public Color color = Color.white;
            [Tooltip("Smoothness when covered; below 0 = unchanged.")]
            public float smoothness = -1f;
        }

        const string Prefix = "snow.";

        [SerializeField] GameSession session;
        [SerializeField] SnowDayConfig config;
        [SerializeField] FinalExamService exams;
        [SerializeField] PhoneService phone;
        [SerializeField] SaveService save;
        [SerializeField] WeatherService weather;
        [SerializeField] HomeBreakView view;
        [SerializeField] ParticleSystem flakes;
        [SerializeField] GameObject props;
        [SerializeField] GameObject playerSnowman;
        [SerializeField] GameObject grass;
        [SerializeField] Texture2D snowTexture;
        [SerializeField] Surface[] surfaces = new Surface[0];
        [Tooltip("The roommates in the snowball fight, dressed as boys / girls like the player's room.")]
        [SerializeField] CampusRx.Characters.CharacterRig[] roommates = new CampusRx.Characters.CharacterRig[0];
        [SerializeField] CampusRx.Characters.CharacterAppearance[] boyLooks = new CampusRx.Characters.CharacterAppearance[0];
        [SerializeField] CampusRx.Characters.CharacterAppearance[] girlLooks = new CampusRx.Characters.CharacterAppearance[0];
        [SerializeField] Color back = new Color(0.82f, 0.88f, 0.95f, 1f);
        [SerializeField] Color text = new Color(0.12f, 0.18f, 0.30f);

        /// <summary>0..1 snowfall right now (sky, birds).</summary>
        public static float Falling { get; private set; }
        public static float Sky { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Falling = 0f; Sky = 0f; }

        static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");

        Texture[] origMap;
        Color[] origColor;
        float[] origSmooth;
        bool covered, captured;
        float amount, nextCheck;
        int dressed = -1;
        int postedDay = -1, playedDay = -1, builtDay = -1, sawDay = -1;
        HomeBreakCard card;

        public bool IsToday { get; private set; }
        public bool Covered => covered;
        public bool IsFalling => amount > 0.5f;
        public bool PlayedToday => session != null && playedDay == session.Clock.Now.Day;
        public bool SnowmanBuiltToday => session != null && builtDay == session.Clock.Now.Day;
        public bool IsRunning { get; private set; }
        public HomeBreakView View => view;
        public GameObject Props => props;
        /// <summary>Tests / shots: today snows.</summary>
        public bool DebugForce { get; set; }

        void OnEnable()
        {
            if (save == null) return;
            save.Saving += OnSaving;
            save.Loaded += OnLoaded;
        }

        void OnDisable()
        {
            if (save == null) return;
            save.Saving -= OnSaving;
            save.Loaded -= OnLoaded;
        }

        public bool IsSnowDay(int day)
        {
            if (DebugForce && session != null && session.Clock != null && day == session.Clock.Now.Day) return true;
            if (config == null || exams == null || exams.Config == null) return false;
            if (exams.Semester % 2 != config.semesterParity) return false;
            int week = day / 7 - exams.SemesterStartWeek + 2;
            int target = config.week > 0 ? config.week : exams.Config.semesterWeeks;
            return week == target && (Weekday)(day % 7) == config.weekday;
        }

        /// <summary>Snowball fight is on (snow day, daytime, not played yet).</summary>
        public bool CanPlay => IsToday && !PlayedToday && !IsRunning && session.Clock.Now.MinuteOfDay >= config.playMinutes.x && session.Clock.Now.MinuteOfDay < config.playMinutes.y;

        void Update()
        {
            if (session == null || session.Clock == null || config == null) return;
            if (Time.unscaledTime >= nextCheck) { nextCheck = Time.unscaledTime + 0.5f; Refresh(); }
            var now = session.Clock.Now;
            int m = now.MinuteOfDay;
            bool fall = IsToday && m >= config.fallMinutes.x && m < config.fallMinutes.y;
            amount = Mathf.MoveTowards(amount, fall ? 1f : 0f, Time.deltaTime / config.fadeSeconds);
            Falling = amount;
            Sky = amount * config.overcast;
            if (flakes != null)
            {
                var player = session.Player;
                if (player != null) flakes.transform.position = player.position + Vector3.up * 10f;
                bool indoors = weather != null && weather.Indoors;
                var em = flakes.emission;
                em.rateOverTime = indoors ? 0f : amount * config.flakesPerSecond;
                if (amount > 0.01f && !flakes.isPlaying) flakes.Play();
                if (amount <= 0.01f && flakes.isPlaying) flakes.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }
        }

        public void Refresh()
        {
            var now = session.Clock.Now;
            IsToday = IsSnowDay(now.Day);
            if (IsToday != covered) ApplyCover(IsToday);
            if (props != null && props.activeSelf != IsToday) props.SetActive(IsToday);
            int g = session.Gender == PlayerGender.Female ? 1 : 0;
            if (IsToday && dressed != g)
            {
                dressed = g;
                var looks = g == 1 ? girlLooks : boyLooks;
                for (int i = 0; i < roommates.Length && i < looks.Length; i++)
                    if (roommates[i] != null && looks[i] != null) roommates[i].Apply(looks[i]);
            }
            if (grass != null && grass.activeSelf == IsToday) grass.SetActive(!IsToday);
            bool mine = IsToday && builtDay == now.Day;
            if (playerSnowman != null && playerSnowman.activeSelf != mine) playerSnowman.SetActive(mine);
            if (!IsToday) return;
            if (postedDay != now.Day && now.MinuteOfDay >= config.chatMinute && phone != null)
            {
                postedDay = now.Day;
                phone.Post(PhoneThreads.Dorm, "phone.sender.roommate1", "snow.dorm");
            }
            if (sawDay != now.Day && !session.IsBusy && weather != null && !weather.Indoors && session.Player != null && now.MinuteOfDay >= 6 * 60)
            {
                sawDay = now.Day;
                session.Toast("snow.first");
                if (config.firstLookMood != 0f) session.ModifyStats(mood: config.firstLookMood, notify: false);
                QuestEvents.Raise("snow.see");
            }
        }

        void ApplyCover(bool on)
        {
            if (!captured)
            {
                captured = true;
                origMap = new Texture[surfaces.Length];
                origColor = new Color[surfaces.Length];
                origSmooth = new float[surfaces.Length];
                for (int i = 0; i < surfaces.Length; i++)
                {
                    var mat = surfaces[i]?.material;
                    if (mat == null) continue;
                    origMap[i] = mat.HasProperty(BaseMapId) ? mat.GetTexture(BaseMapId) : null;
                    origColor[i] = mat.HasProperty(BaseColorId) ? mat.GetColor(BaseColorId) : Color.white;
                    origSmooth[i] = mat.HasProperty(SmoothnessId) ? mat.GetFloat(SmoothnessId) : 0f;
                }
            }
            covered = on;
            for (int i = 0; i < surfaces.Length; i++)
            {
                var s = surfaces[i];
                var mat = s?.material;
                if (mat == null) continue;
                if (s.snowTexture && snowTexture != null && mat.HasProperty(BaseMapId)) mat.SetTexture(BaseMapId, on ? snowTexture : origMap[i]);
                var c = origColor[i];
                var target = s.snowTexture ? s.color : new Color(c.r * s.color.r, c.g * s.color.g, c.b * s.color.b, c.a);
                if (mat.HasProperty(BaseColorId)) mat.SetColor(BaseColorId, on ? target : c);
                if (s.smoothness >= 0f && mat.HasProperty(SmoothnessId)) mat.SetFloat(SmoothnessId, on ? s.smoothness : origSmooth[i]);
            }
        }

        void OnDestroy() { if (captured && covered) ApplyCover(false); }
        void OnApplicationQuit() { if (captured && covered) ApplyCover(false); }

        /// <summary>E by the dorm: the snowball fight card.</summary>
        public void Play()
        {
            if (!CanPlay || view == null || config.card?.options == null || session.IsBusy) return;
            card = config.card;
            IsRunning = true;
            session.SetBusy(true);
            session.Clock.Paused = true;
            view.Open(back, text, "snow.glyph", false);
            var labels = new string[card.options.Length];
            for (int k = 0; k < labels.Length; k++) labels[k] = Loc.Get($"snow.{card.id}.{card.options[k].id}");
            view.ShowCard(Loc.Get("snow.header"), Loc.Get($"snow.{card.id}.title"), Loc.Get($"snow.{card.id}.text", Names()), labels, Pick);
        }

        object[] Names() => new object[] { Loc.Get("phone.sender.roommate1"), Loc.Get("phone.sender.roommate2"), Loc.Get("phone.sender.roommate3") };

        void Pick(int k)
        {
            var o = card.options[Mathf.Clamp(k, 0, card.options.Length - 1)];
            view.ShowResult(Loc.Get($"snow.{card.id}.{o.id}.result", Names()), () =>
            {
                view.Close();
                session.Clock.Paused = false;
                session.SetBusy(false);
                IsRunning = false;
                int day = session.Clock.Now.Day;
                playedDay = day;
                if (o.mood != 0f || o.energy != 0f) session.ModifyStats(mood: o.mood, energy: o.energy, notify: false);
                QuestEvents.Raise("snow.play");
                if (o.id == "snowman")
                {
                    builtDay = day;
                    QuestEvents.Raise("snow.snowman");
                }
                Refresh();
            });
        }

        void OnSaving(SaveData data)
        {
            data.flags.RemoveAll(f => f.StartsWith(Prefix));
            data.flags.Add($"{Prefix}posted={postedDay}");
            data.flags.Add($"{Prefix}played={playedDay}");
            data.flags.Add($"{Prefix}built={builtDay}");
            data.flags.Add($"{Prefix}saw={sawDay}");
        }

        void OnLoaded(SaveData data)
        {
            postedDay = playedDay = builtDay = sawDay = -1;
            foreach (var f in data.flags)
            {
                if (!f.StartsWith(Prefix)) continue;
                int eq = f.IndexOf('=');
                if (eq < 0 || !int.TryParse(f.Substring(eq + 1), out int v)) continue;
                switch (f.Substring(Prefix.Length, eq - Prefix.Length))
                {
                    case "posted": postedDay = v; break;
                    case "played": playedDay = v; break;
                    case "built": builtDay = v; break;
                    case "saw": sawDay = v; break;
                }
            }
        }

#if UNITY_EDITOR
        public void Configure(GameSession s, SnowDayConfig c, FinalExamService e, PhoneService p, SaveService sv, WeatherService w, HomeBreakView v,
            ParticleSystem f, GameObject propsRoot, GameObject mySnowman, GameObject grassRoot, Texture2D snow, Surface[] covers)
        {
            session = s; config = c; exams = e; phone = p; save = sv; weather = w; view = v; flakes = f; props = propsRoot;
            playerSnowman = mySnowman; grass = grassRoot; snowTexture = snow; surfaces = covers;
        }

        public void SetRoommates(CampusRx.Characters.CharacterRig[] rigs, CampusRx.Characters.CharacterAppearance[] boys, CampusRx.Characters.CharacterAppearance[] girls)
        {
            roommates = rigs; boyLooks = boys; girlLooks = girls;
        }
#endif
    }
}
