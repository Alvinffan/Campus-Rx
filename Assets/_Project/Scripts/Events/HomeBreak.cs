using CampusRx.Core;
using CampusRx.Exams;
using CampusRx.Phone;
using CampusRx.Quests;
using UnityEngine;

namespace CampusRx.Events
{
    /// <summary>
    /// 寒假 / 暑假回家: after a semester's report card (the autumn one → winter break, 春节; spring → summer) the game
    /// shows a few story cards with choices — 春运抢票, 年夜饭 with the relatives asking about your grades, 红包 (Mum
    /// keeps half), a high-school reunion, Mum packing the suitcase; in summer an internship / rest / trip — then the
    /// player is back on their dorm bed the evening before the new semester and the roommates post in the dorm chat.
    /// The clock is paused while the cards show. Saved as flags "home.*"; world events break.winter / break.summer.
    /// </summary>
    public sealed class HomeBreak : MonoBehaviour
    {
        const string Prefix = "home.";

        [SerializeField] GameSession session;
        [SerializeField] HomeBreakConfig config;
        [SerializeField] PhoneService phone;
        [SerializeField] SaveService save;
        [SerializeField] FinalExamService exam;
        [SerializeField] HomeBreakView view;
        [SerializeField] Transform returnPoint;
        [Tooltip("大三暑假: internship / revision instead of the summer plan.")]
        [SerializeField] CareerPath career;
        [SerializeField] float returnYaw;

        int doneSemester = -1, pendingSince = -1, cardIndex, moneyTotal;
        float moodTotal;
        bool running, winter;
        HomeBreakCard[] cards;
        System.Random rng;

        public bool IsRunning => running;
        /// <summary>Tests (full playtest): no break cards (they wait for Enter).</summary>
        public bool DebugSuspended { get; set; }
        public bool IsWinter => winter;
        public int CardIndex => cardIndex;
        public int CardCount => cards != null ? cards.Length : 0;
        public HomeBreakView View => view;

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
            if (running || session == null || session.Clock == null || config == null || exam == null || view == null) return;
            int sem = exam.Semester;
            if (DebugSuspended) { doneSemester = sem; return; }
            if (doneSemester < 0) { doneSemester = sem; return; } // first frame / old save: no break for semesters already started
            if (sem <= doneSemester) { pendingSince = -1; return; }
            var now = session.Clock.Now;
            if (pendingSince < 0) pendingSince = now.TotalMinutes;
            if (now.TotalMinutes - pendingSince < config.startDelayMinutes) return;
            if (session.IsBusy || session.UiOpen) return;
            Begin(sem);
        }

        /// <summary>Tests: start the break now as if the semester before <paramref name="newSemester"/> just ended.</summary>
        public void DebugBegin(int newSemester) { if (!running) Begin(newSemester); }

        void Begin(int newSemester)
        {
            running = true;
            doneSemester = newSemester;
            pendingSince = -1;
            winter = (newSemester - 1) % 2 == 1; // semester 1 (autumn) ends in winter
            cards = winter ? config.winter : config.summer;
            if (!winter && career != null && cards != null)
            {
                HomeBreakCard swap = career.InternThisSummer(newSemester - 1) ? config.internCard
                    : career.RevisionThisSummer(newSemester - 1) ? config.revisionCard : null;
                if (swap != null)
                {
                    cards = (HomeBreakCard[])cards.Clone();
                    for (int i = 0; i < cards.Length; i++) if (cards[i] != null && cards[i].id == "summer_plan") cards[i] = swap;
                }
            }
            cardIndex = 0;
            moneyTotal = 0;
            moodTotal = 0f;
            rng = new System.Random(newSemester * 7919 + 17);
            session.SetBusy(true);
            session.Clock.Paused = true;
            view.Open(winter);
            if (winter) CampusRx.Audio.EventSfx.Play(CampusRx.Audio.EventSfx.Kind.Firecrackers, 0.5f);
            ShowCard();
        }

        string Grade
        {
            get
            {
                var h = exam != null ? exam.History : "";
                return string.IsNullOrEmpty(h) ? "B" : h.Substring(h.Length - 1);
            }
        }

        void ShowCard()
        {
            if (cards == null || cardIndex >= cards.Length) { Summary(); return; }
            var card = cards[cardIndex];
            string textKey = card.variants > 1 ? $"home.{card.id}.text.{rng.Next(card.variants)}" : $"home.{card.id}.text";
            int finished = exam.Semester - 1;
            var labels = new string[card.options != null ? card.options.Length : 0];
            for (int i = 0; i < labels.Length; i++) labels[i] = Loc.Get($"home.{card.id}.{card.options[i].id}", Grade);
            view.ShowCard(Loc.Get(winter ? "home.header.winter" : "home.header.summer", cardIndex + 1, cards.Length),
                Loc.Get($"home.{card.id}.title"), Loc.Get(textKey, Grade, finished), labels, Choose);
        }

        void Choose(int i)
        {
            var card = cards[cardIndex];
            if (card.options == null || card.options.Length == 0) { Next(); return; }
            var o = card.options[Mathf.Clamp(i, 0, card.options.Length - 1)];
            bool good = !string.IsNullOrEmpty(o.goodGrades) && o.goodGrades.Contains(Grade);
            int gross = o.moneyMax > o.money ? rng.Next(o.money, o.moneyMax + 1) : o.money;
            if (o.moneyMax > o.money) gross = Mathf.RoundToInt(gross / 10f) * 10;
            if (good) gross += o.goodMoney;
            int net = o.keepHalf ? Mathf.RoundToInt(gross / 20f) * 10 : gross;
            if (net < 0) net = -Mathf.Min(-net, session.Stats.money); // can't spend what you don't have
            float mood = o.mood + (good ? o.goodMood : 0f);
            session.ModifyStats(money: net, mood: mood, energy: o.energy, notify: false);
            moneyTotal += net;
            if (career != null && card.id == "summer_intern") career.MarkInterned();
            if (career != null && card.id == "summer_revise") career.CountSummerRevision(o.points);
            moodTotal += mood;
            string resultKey = $"home.{card.id}.{o.id}.result";
            if (good && Loc.Has(resultKey + "_good")) resultKey += "_good";
            view.ShowResult(Loc.Get(resultKey, Mathf.Abs(net), gross, Grade), Next);
        }

        void Next()
        {
            cardIndex++;
            ShowCard();
        }

        void Summary()
        {
            string money = moneyTotal >= 0 ? "+" + moneyTotal : moneyTotal.ToString();
            string mood = (moodTotal >= 0 ? "+" : "") + Mathf.RoundToInt(moodTotal);
            view.ShowCard(Loc.Get(winter ? "home.header.winter_end" : "home.header.summer_end"),
                Loc.Get(winter ? "home.end.title.winter" : "home.end.title.summer"),
                Loc.Get(winter ? "home.end.text.winter" : "home.end.text.summer", money, mood, exam.Semester),
                new[] { Loc.Get("home.end.go") }, _ => Finish());
        }

        void Finish()
        {
            view.Close();
            var now = session.Clock.Now;
            int startDay = (exam.SemesterStartWeek - 1) * 7;
            var target = new GameTime(startDay - 1, config.returnAt.Minutes);
            if (target <= now) target = now.AddMinutes(60);
            session.Clock.Paused = false;
            bool previous = session.SuppressTimeDrain;
            session.SuppressTimeDrain = true;
            try { session.Clock.JumpTo(target); }
            finally { session.SuppressTimeDrain = previous; }
            if (returnPoint != null) session.TeleportPlayer(returnPoint.position, returnYaw);
            session.SetBusy(false);
            running = false;
            if (phone != null)
                phone.Post(PhoneThreads.Dorm, config.returnSenderKey, winter ? "home.back.winter" : "home.back.summer");
            session.Toast(winter ? "home.toast.winter" : "home.toast.summer", exam.Semester);
            QuestEvents.Raise(winter ? "break.winter" : "break.summer");
        }

        void OnSaving(SaveData data)
        {
            data.flags.RemoveAll(f => f.StartsWith(Prefix));
            // A break interrupted by quitting counts as taken (its stats so far were applied).
            data.flags.Add($"{Prefix}done={doneSemester}");
        }

        void OnLoaded(SaveData data)
        {
            doneSemester = -1;
            pendingSince = -1;
            foreach (var f in data.flags)
                if (f.StartsWith(Prefix + "done=") && int.TryParse(f.Substring(Prefix.Length + 5), out var v)) doneSemester = v;
        }

        public void Configure(GameSession s, HomeBreakConfig c, PhoneService p, SaveService sv, FinalExamService e, HomeBreakView v, Transform back, float yaw)
        { session = s; config = c; phone = p; save = sv; exam = e; view = v; returnPoint = back; returnYaw = yaw; }

        public void SetCareer(CareerPath c) => career = c;
        /// <summary>Tests: treat breaks up to this semester as taken.</summary>
        public void DebugSkipTo(int semester) { doneSemester = semester; pendingSince = -1; }
    }
}
