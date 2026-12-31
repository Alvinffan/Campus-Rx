using CampusRx.Core;
using CampusRx.Exams;
using CampusRx.Phone;
using CampusRx.Quests;
using UnityEngine;

namespace CampusRx.Events
{
    /// <summary>
    /// 校园猫生小猫: in week <see cref="CampusKittensConfig.weekOfSemester"/> of each spring semester a cardboard box with
    /// three kittens (built by CampusKittensSetup, inactive otherwise) sits on the lawn by the library. The dorm chat
    /// spots it on the first day; E at the box (KittenBox) once a day opens one card: name them (medicine names) / buy
    /// cat food / photograph them for the campus wall. When the week ends the cat club posts that they were adopted.
    /// Days from FinalExamService (no save); flags "kitten.*". World events kitten.visit / kitten.named.
    /// </summary>
    public sealed class CampusKittens : MonoBehaviour
    {
        const string Prefix = "kitten.";

        [SerializeField] GameSession session;
        [SerializeField] CampusKittensConfig config;
        [SerializeField] FinalExamService exams;
        [SerializeField] PhoneService phone;
        [SerializeField] HomeBreakView view;
        [SerializeField] SaveService save;
        [SerializeField] GameObject props;
        [SerializeField] Transform[] kittens;
        [SerializeField] Color back = new Color(0.55f, 0.38f, 0.22f, 1f);
        [SerializeField] Color text = new Color(0.99f, 0.96f, 0.9f);

        int postedSemester, adoptedSemester, visitedDay = -1, visitedSemester;
        float nextCheck;

        public bool IsOn { get; private set; }
        public bool IsRunning { get; private set; }
        public bool VisitedToday => session != null && visitedDay == session.Clock.Now.Day;
        public HomeBreakView View => view;
        public GameObject Props => props;
        public string LastResult { get; private set; }

        public int FirstDay => exams != null && config != null ? (exams.SemesterStartWeek - 1 + config.weekOfSemester) * 7 : -1;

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
            if (kittens != null && IsOn)
                for (int i = 0; i < kittens.Length; i++)
                    if (kittens[i] != null) // sleepy breathing and the odd look around
                    {
                        float t = Time.time * 0.9f + i * 1.7f;
                        kittens[i].localScale = new Vector3(1f, 1f + Mathf.Sin(t * 2.2f) * 0.035f, 1f) * 0.42f;
                        kittens[i].localRotation = Quaternion.Euler(0f, kittens[i].localEulerAngles.y + Mathf.Sin(t * 0.5f) * 0.15f, 0f);
                    }
            if (session == null || session.Clock == null || config == null || exams == null || Time.unscaledTime < nextCheck) return;
            nextCheck = Time.unscaledTime + 0.5f;
            Refresh();
        }

        public void Refresh()
        {
            var now = session.Clock.Now;
            int sem = exams.Semester, first = FirstDay;
            bool season = sem % 2 == config.semesterParity;
            bool on = season && now.Day >= first && now.Day < first + 7 && (now.Day > first || now.MinuteOfDay >= config.fromMinute);
            IsOn = on;
            if (props != null && props.activeSelf != on) props.SetActive(on);
            if (on && postedSemester < sem && phone != null)
            {
                postedSemester = sem;
                phone.Post(PhoneThreads.Dorm, "phone.sender.roommate3", "kitten.chat");
            }
            if (season && now.Day >= first + 7 && adoptedSemester < sem && visitedSemester == sem && phone != null)
            {
                adoptedSemester = sem;
                phone.Post(PhoneThreads.Club, "kitten.club", "kitten.adopted");
            }
        }

        object[] Args(int[] picks) => new object[]
        {
            Loc.Get("phone.sender.roommate1"), Loc.Get("phone.sender.roommate2"), Loc.Get("phone.sender.roommate3"),
            Loc.Get(Prefix + "name." + picks[0]), Loc.Get(Prefix + "name." + picks[1]), Loc.Get(Prefix + "name." + picks[2]),
        };

        /// <summary>E at the box.</summary>
        public void Visit()
        {
            if (!IsOn || VisitedToday || IsRunning || view == null) return;
            IsRunning = true;
            visitedDay = session.Clock.Now.Day;
            visitedSemester = exams.Semester;
            var picks = new int[3];
            picks[0] = Random.Range(0, config.names);
            do picks[1] = Random.Range(0, config.names); while (picks[1] == picks[0]);
            do picks[2] = Random.Range(0, config.names); while (picks[2] == picks[0] || picks[2] == picks[1]);
            var args = Args(picks);
            if (kittens != null && kittens.Length > 0 && kittens[0] != null)
                CampusRx.Wildlife.WildlifeSounds.Raise(CampusRx.Wildlife.AnimalCall.CatMeow, kittens[0].position); // "mew"
            session.SetBusy(true);
            session.Clock.Paused = true;
            view.Open(back, text, Prefix + "glyph", false);
            var labels = new string[config.options.Length];
            for (int i = 0; i < labels.Length; i++) labels[i] = Loc.Get(Prefix + config.options[i].id, args);
            view.ShowCard(Loc.Get(Prefix + "header"), Loc.Get(Prefix + "title"), Loc.Get(Prefix + "text", args), labels, k =>
            {
                var o = config.options[Mathf.Clamp(k, 0, config.options.Length - 1)];
                LastResult = Prefix + o.id + ".result";
                view.ShowResult(Loc.Get(LastResult, args), () =>
                {
                    view.Close();
                    session.Clock.Paused = false;
                    session.SetBusy(false);
                    IsRunning = false;
                    session.ModifyStats(mood: o.mood, money: session.Stats.money + o.money >= 0 ? o.money : 0, notify: false);
                    QuestEvents.Raise("kitten.visit");
                    if (o.id == "name") QuestEvents.Raise("kitten.named");
                });
            });
        }

        void OnSaving(SaveData data)
        {
            data.flags.RemoveAll(f => f.StartsWith(Prefix));
            data.flags.Add($"{Prefix}posted={postedSemester}");
            data.flags.Add($"{Prefix}adopted={adoptedSemester}");
            data.flags.Add($"{Prefix}visited={visitedDay}");
            data.flags.Add($"{Prefix}visitedsem={visitedSemester}");
        }

        void OnLoaded(SaveData data)
        {
            postedSemester = adoptedSemester = visitedSemester = 0; visitedDay = -1;
            foreach (var f in data.flags)
            {
                if (f.StartsWith(Prefix + "posted=")) int.TryParse(f.Substring(Prefix.Length + 7), out postedSemester);
                else if (f.StartsWith(Prefix + "adopted=")) int.TryParse(f.Substring(Prefix.Length + 8), out adoptedSemester);
                else if (f.StartsWith(Prefix + "visited=")) int.TryParse(f.Substring(Prefix.Length + 8), out visitedDay);
                else if (f.StartsWith(Prefix + "visitedsem=")) int.TryParse(f.Substring(Prefix.Length + 11), out visitedSemester);
            }
        }

#if UNITY_EDITOR
        public void Configure(GameSession s, CampusKittensConfig c, FinalExamService e, PhoneService p, HomeBreakView v, SaveService sv, GameObject propsRoot, Transform[] kittenList)
        { session = s; config = c; exams = e; phone = p; view = v; save = sv; props = propsRoot; kittens = kittenList; }
        public void DebugReset() { postedSemester = adoptedSemester = visitedSemester = 0; visitedDay = -1; IsRunning = false; }
#endif
    }
}
