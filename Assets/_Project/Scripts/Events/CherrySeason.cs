using CampusRx.Core;
using CampusRx.Exams;
using CampusRx.Phone;
using CampusRx.Quests;
using UnityEngine;

namespace CampusRx.Events
{
    /// <summary>
    /// 樱花季 (DESIGN.md 学期事件: 樱花季拍照点、游客增多): the first weeks of each spring semester the cherry grove
    /// blooms (outside the season its crowns wear green leaves), petals drift down, visitors with cameras stand
    /// under the trees (a few on weekdays, a crowd at weekends) and the <see cref="CherryPhotoSpot"/>s fill the
    /// "cherry" photo set. The class monitor posts when it starts and on the last weekend; the first stroll under the
    /// blossoms each day lifts the mood. Saved as SaveData.flags "cherry.*".
    /// </summary>
    public sealed class CherrySeason : MonoBehaviour
    {
        const string Prefix = "cherry.";

        [SerializeField] GameSession session;
        [SerializeField] CherrySeasonConfig config;
        [SerializeField] PhoneService phone;
        [SerializeField] SaveService save;
        [SerializeField] FinalExamService semester;
        [Tooltip("Cherry crown renderers: blossom material in season, leaf material outside it.")]
        [SerializeField] Renderer[] crowns = new Renderer[0];
        [SerializeField] Material bloomMaterial;
        [SerializeField] Material leafMaterial;
        [Tooltip("Shown during the season (falling petals, photo-spot frames).")]
        [SerializeField] GameObject seasonProps;
        [Tooltip("Visitors in order: the first weekdayVisitors come on weekdays, all of them at weekends.")]
        [SerializeField] GameObject[] visitors = new GameObject[0];
        [SerializeField] Transform groveCentre;
        [SerializeField] Transform player;

        int announcedSemester, lastChanceSemester, strollDay = -1;
        int bloomState = -1, visitorState = -1;

        public CherrySeasonConfig Config => config;
        /// <summary>Editor/test override: null follows the calendar.</summary>
        public bool? ForceSeason { get; set; }
        public int VisitorsShown => visitorState < 0 ? 0 : visitorState;
        public bool BloomShown => bloomState == 1;
        public int StrollDay => strollDay;

        int Semester => semester != null ? semester.Semester : 1;
        int StartWeek => semester != null ? semester.SemesterStartWeek : 1;

        public bool IsSpringSemester => config != null && Semester % 2 == config.springSemesterParity;

        /// <summary>Whether game week <paramref name="week"/> (1-based) of the current semester is in bloom.</summary>
        public bool IsSeasonWeek(int week)
        {
            if (config == null || !IsSpringSemester) return false;
            int w = week - StartWeek + 1;
            return w >= config.fromWeekOfSemester && w < config.fromWeekOfSemester + config.weeks;
        }

        public bool IsSeasonNow => ForceSeason ?? (session != null && session.Clock != null && IsSeasonWeek(session.Clock.Now.Week));

        public bool IsPhotoLight
        {
            get
            {
                if (session == null || session.Clock == null || config == null) return false;
                int m = session.Clock.Now.MinuteOfDay;
                return m >= config.photoFrom.Minutes && m < config.photoUntil.Minutes;
            }
        }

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

        void Update()
        {
            if (config == null || session == null || session.Clock == null) return;
            bool on = IsSeasonNow;
            SetBloom(on);
            var now = session.Clock.Now;
            int visitorsWanted = 0;
            if (on && now.MinuteOfDay >= config.visitorsFrom.Minutes && now.MinuteOfDay < config.visitorsUntil.Minutes)
                visitorsWanted = now.Weekday >= Weekday.Saturday ? visitors.Length : Mathf.Min(config.weekdayVisitors, visitors.Length);
            SetVisitors(visitorsWanted);
            if (!on) return;

            int sem = Semester;
            if (phone != null && announcedSemester != sem && now.MinuteOfDay >= config.announceAt.Minutes)
            {
                announcedSemester = sem;
                phone.Post(PhoneThreads.Class, config.announceSenderKey, "cherry.announce");
            }
            int lastWeek = StartWeek + config.fromWeekOfSemester + config.weeks - 2;
            if (phone != null && lastChanceSemester != sem && now.Week == lastWeek && now.Weekday >= config.lastChanceDay
                && now.MinuteOfDay >= config.announceAt.Minutes)
            {
                lastChanceSemester = sem;
                phone.Post(PhoneThreads.Dorm, "phone.sender.roommate3", "cherry.last_chance");
            }
            if (strollDay != now.Day && player != null && groveCentre != null && !session.IsBusy)
            {
                var d = player.position - groveCentre.position;
                d.y = 0f;
                if (d.sqrMagnitude <= config.strollRadius * config.strollRadius)
                {
                    strollDay = now.Day;
                    session.ModifyStats(mood: config.strollMood, notify: false);
                    session.Toast("cherry.stroll");
                    QuestEvents.Raise("cherry.stroll");
                }
            }
        }

        void SetBloom(bool on)
        {
            int want = on ? 1 : 0;
            if (bloomState == want) return;
            bloomState = want;
            var mat = on ? bloomMaterial : leafMaterial;
            if (mat != null)
                foreach (var r in crowns)
                    if (r != null) r.sharedMaterial = mat;
            if (seasonProps != null) seasonProps.SetActive(on);
        }

        void SetVisitors(int n)
        {
            if (visitorState == n) return;
            visitorState = n;
            for (int i = 0; i < visitors.Length; i++)
                if (visitors[i] != null) visitors[i].SetActive(i < n);
        }

        void OnSaving(SaveData data)
        {
            data.flags.RemoveAll(f => f.StartsWith(Prefix));
            data.flags.Add(Prefix + "announced=" + announcedSemester);
            data.flags.Add(Prefix + "lastchance=" + lastChanceSemester);
            data.flags.Add(Prefix + "stroll=" + strollDay);
        }

        void OnLoaded(SaveData data)
        {
            announcedSemester = lastChanceSemester = 0;
            strollDay = -1;
            if (data.flags == null) return;
            foreach (var f in data.flags)
            {
                if (!f.StartsWith(Prefix)) continue;
                int eq = f.LastIndexOf('=');
                if (eq < 0 || !int.TryParse(f.Substring(eq + 1), out int v)) continue;
                switch (f.Substring(Prefix.Length, eq - Prefix.Length))
                {
                    case "announced": announcedSemester = v; break;
                    case "lastchance": lastChanceSemester = v; break;
                    case "stroll": strollDay = v; break;
                }
            }
        }

#if UNITY_EDITOR
        public void Configure(GameSession owner, CherrySeasonConfig settings, PhoneService phoneService, SaveService saveService,
            FinalExamService semesterService, Renderer[] crownRenderers, Material bloom, Material leaf, GameObject props,
            GameObject[] visitorObjects, Transform centre, Transform playerTransform)
        {
            session = owner; config = settings; phone = phoneService; save = saveService; semester = semesterService;
            crowns = crownRenderers; bloomMaterial = bloom; leafMaterial = leaf; seasonProps = props;
            visitors = visitorObjects; groveCentre = centre; player = playerTransform;
        }
        public void DebugReset() { announcedSemester = lastChanceSemester = 0; strollDay = -1; ForceSeason = null; }
        public int CrownCount => crowns != null ? crowns.Length : 0;
        public Material CurrentCrownMaterial => crowns != null && crowns.Length > 0 && crowns[0] != null ? crowns[0].sharedMaterial : null;
#endif
    }
}
