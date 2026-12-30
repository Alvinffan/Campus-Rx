using CampusRx.Core;
using CampusRx.Exams;
using CampusRx.Phone;
using CampusRx.Player;
using CampusRx.Quests;
using UnityEngine;

namespace CampusRx.Events
{
    /// <summary>
    /// 阳光长跑 (乐跑): like the real phone app, running outdoors in the morning (6:00–8:00) or evening (16:00–21:30)
    /// counts towards a per-semester distance. Walking, cycling and anything indoors don't count. A toast every km;
    /// the monitor explains it in week 1 and reminds in week 3 if you're behind; when the semester's report card
    /// arrives it is settled — reached: mood and 体育圈 goodwill; missed: the PE grade costs credits.
    /// Saved as flags "sunrun.*"; world events sunrun.km, sunrun.pass, sunrun.fail.
    /// </summary>
    public sealed class SunRun : MonoBehaviour
    {
        const string Prefix = "sunrun.";

        [SerializeField] GameSession session;
        [SerializeField] SunRunConfig config;
        [SerializeField] PhoneService phone;
        [SerializeField] SaveService save;
        [SerializeField] FinalExamService exam;
        [SerializeField] PlayerController controller;
        [SerializeField] BikeRider bike;

        float km;           // shown km this semester
        int toastedSteps, announcedSem = -1, remindedSem = -1, semester = -1;
        Vector3 lastPos;
        bool havePos;
        float indoorCheck;
        bool indoors;

        public float Km => km;
        public SunRunConfig Config => config;
        public bool CountingNow { get; private set; }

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
            if (save == null) return;
            save.Saving -= OnSaving;
            save.Loaded -= OnLoaded;
        }

        int Sem => exam != null ? exam.Semester : 1;
        int DayOf(int week, Weekday d) => ((exam != null ? exam.SemesterStartWeek : 1) + week - 2) * 7 + (int)d;

        bool InWindow(int m) =>
            (m >= config.morningFrom.Minutes && m < config.morningTo.Minutes) || (m >= config.eveningFrom.Minutes && m < config.eveningTo.Minutes);

        void Update()
        {
            if (session == null || session.Clock == null || config == null || session.Player == null) return;
            if (semester < 0) semester = Sem;
            var now = session.Clock.Now;

            if (phone != null)
            {
                if (announcedSem != Sem && now >= new GameTime(DayOf(1, config.announceDay), config.announceAt.Minutes))
                {
                    announcedSem = Sem;
                    phone.Post(PhoneThreads.Class, "phone.sender.monitor", "sunrun.announce",
                        new object[] { config.targetKm.ToString("0"), config.morningFrom.ToString(), config.morningTo.ToString(), config.eveningFrom.ToString(), config.eveningTo.ToString() });
                }
                if (remindedSem != Sem && now >= new GameTime(DayOf(config.reminderWeek, config.announceDay), config.announceAt.Minutes))
                {
                    remindedSem = Sem;
                    if (km < config.targetKm * 0.5f)
                        phone.Post(PhoneThreads.Class, "phone.sender.monitor", "sunrun.remind", new object[] { km.ToString("0.0"), config.targetKm.ToString("0") });
                }
            }

            var pos = session.Player.position;
            if (!havePos) { lastPos = pos; havePos = true; }
            Vector3 delta = pos - lastPos; delta.y = 0f;
            lastPos = pos;
            indoorCheck -= Time.deltaTime;
            if (indoorCheck <= 0f) { indoorCheck = 0.5f; indoors = Indoors(pos); }

            CountingNow = !session.Clock.Paused && !session.InputLocked && InWindow(now.MinuteOfDay)
                && controller != null && controller.CurrentSpeed >= config.minSpeed && (bike == null || !bike.Riding) && !indoors;
            float step = delta.magnitude;
            if (!CountingNow || step > 2f) return; // teleports don't count
            AddKm(step / 1000f * config.distanceScale);
        }

        void AddKm(float shown)
        {
            bool wasShort = km < config.targetKm;
            km += shown;
            int steps = Mathf.FloorToInt(km / Mathf.Max(0.1f, config.stepKm));
            if (steps > toastedSteps)
            {
                toastedSteps = steps;
                QuestEvents.Raise("sunrun.km");
                if (wasShort && km >= config.targetKm) session.Toast("sunrun.done", config.targetKm.ToString("0"));
                else session.Toast("sunrun.toast", km.ToString("0.0"), config.targetKm.ToString("0"));
            }
        }

        bool Indoors(Vector3 p)
        {
            if (session.Campus == null) return false;
            var places = session.Campus.Places;
            for (int i = 0; i < places.Count; i++)
                if (places[i] != null && places[i].ContainsPoint(p, 0.5f)) return true;
            return false;
        }

        void OnEvent(string id)
        {
            // The report card (期末) ends the semester: settle the running requirement.
            if (!id.StartsWith("exam.final.") || id.Length != "exam.final.".Length + 1) return;
            if (km >= config.targetKm)
            {
                session.ModifyStats(mood: config.passMood);
                phone?.Post(PhoneThreads.Class, "phone.sender.monitor", "sunrun.pass", new object[] { km.ToString("0.0") });
                QuestEvents.Raise("sunrun.pass");
            }
            else
            {
                session.ModifyStats(credits: -config.failCredits);
                phone?.Post(PhoneThreads.Counselor, "phone.sender.counselor", "sunrun.fail", new object[] { km.ToString("0.0"), config.targetKm.ToString("0"), config.failCredits });
                QuestEvents.Raise("sunrun.fail");
            }
            km = 0f;
            toastedSteps = 0;
        }

        /// <summary>Tests: add shown km directly.</summary>
        public void DebugAdd(float shownKm) => AddKm(shownKm);

        void OnSaving(SaveData data)
        {
            data.flags.RemoveAll(f => f.StartsWith(Prefix));
            data.flags.Add($"{Prefix}km={km.ToString(System.Globalization.CultureInfo.InvariantCulture)}");
            data.flags.Add($"{Prefix}ann={announcedSem}");
            data.flags.Add($"{Prefix}rem={remindedSem}");
        }

        void OnLoaded(SaveData data)
        {
            km = 0f; announcedSem = remindedSem = -1; havePos = false;
            foreach (var f in data.flags)
            {
                if (!f.StartsWith(Prefix)) continue;
                int eq = f.IndexOf('=');
                if (eq < 0) continue;
                string k = f.Substring(Prefix.Length, eq - Prefix.Length), v = f.Substring(eq + 1);
                if (k == "km") float.TryParse(v, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out km);
                else if (k == "ann") int.TryParse(v, out announcedSem);
                else if (k == "rem") int.TryParse(v, out remindedSem);
            }
            toastedSteps = Mathf.FloorToInt(km / Mathf.Max(0.1f, config != null ? config.stepKm : 1f));
        }

        public void Configure(GameSession s, SunRunConfig c, PhoneService p, SaveService sv, FinalExamService e, PlayerController pc, BikeRider b)
        { session = s; config = c; phone = p; save = sv; exam = e; controller = pc; bike = b; }
    }
}
