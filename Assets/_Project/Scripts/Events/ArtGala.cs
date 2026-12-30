using CampusRx.Core;
using CampusRx.Exams;
using CampusRx.MiniGames;
using CampusRx.Phone;
using CampusRx.Quests;
using UnityEngine;

namespace CampusRx.Events
{
    /// <summary>
    /// 文艺汇演 (DESIGN.md 学期事件): once a semester, on a weekday evening of <see cref="ArtGalaConfig.weekOfSemester"/>,
    /// the club stage puts on a gala. The class monitor announces it; while it is on, the stage is dressed (banner,
    /// lights, an audience) and club members perform for a prize (<see cref="CampusRx.Interactions.ClubStage"/> asks
    /// <see cref="TryPerform"/>), everyone else can watch from the audience (<see cref="ArtGalaSeat"/>).
    /// </summary>
    public sealed class ArtGala : MonoBehaviour
    {
        [SerializeField] GameSession session;
        [SerializeField] ArtGalaConfig config;
        [SerializeField] PhoneService phone;
        [SerializeField] FinalExamService semester;
        [Tooltip("Shown only while the gala is on.")]
        [SerializeField] GameObject props;

        int announced = -1, performedDay = -1;
        bool propsShown = true;

        public ArtGalaConfig Config => config;
        public string LastPrizeKey { get; private set; }
        public int Performances { get; private set; }

        int StartWeek => semester != null ? semester.SemesterStartWeek : 1;
        int Sem => semester != null ? semester.Semester : 1;

        /// <summary>Day index of this semester's gala.</summary>
        public int GalaDay => (StartWeek + config.weekOfSemester - 2) * 7 + (int)config.day;

        public bool IsOn
        {
            get
            {
                if (session == null || session.Clock == null || config == null) return false;
                var now = session.Clock.Now;
                return now.Day == GalaDay && now.MinuteOfDay >= config.start.Minutes && now.MinuteOfDay < config.end.Minutes;
            }
        }

        public bool PerformedTonight => session != null && session.Clock != null && performedDay == session.Clock.Now.Day;

        void Update()
        {
            if (config == null || session == null || session.Clock == null) return;
            bool on = IsOn;
            if (props != null && on != propsShown) { props.SetActive(on); propsShown = on; }
            if (phone == null || announced == Sem) return;
            var at = new GameTime(GalaDay - (int)config.day + (int)config.announceDay, config.announceAt.Minutes);
            var now = session.Clock.Now;
            if (now >= at && now.Day <= GalaDay)
            {
                announced = Sem;
                phone.Post(PhoneThreads.Class, config.announceSenderKey, "gala.announce",
                    new object[] { Loc.Get("weekday." + (int)config.day), config.start.ToString(), Loc.Get("place.club_stage") });
            }
        }

        /// <summary>A club member's gala performance finished: award a prize. Returns false if it doesn't count.</summary>
        public bool TryPerform(MiniGameResult result, string clubNameKey)
        {
            if (result == null || !result.Completed || !IsOn || PerformedTonight) return false;
            performedDay = session.Clock.Now.Day;
            float ratio = result.maxScore > 0 ? (float)result.score / result.maxScore : 0f;
            int tier = config.prizeRatios.Length;
            for (int i = 0; i < config.prizeRatios.Length; i++)
                if (ratio >= config.prizeRatios[i]) { tier = i; break; }
            int money = At(config.prizeMoney, tier);
            session.ModifyStats(money: money, mood: At(config.prizeMood, tier));
            if (config.performMinutes > 0)
            {
                bool prev = session.SuppressTimeDrain;
                session.SuppressTimeDrain = true;
                session.Clock.JumpTo(session.Clock.Now.AddMinutes(config.performMinutes));
                session.SuppressTimeDrain = prev;
            }
            LastPrizeKey = "gala.prize." + tier;
            session.Toast(money > 0 ? "gala.performed_money" : "gala.performed", Loc.Get(clubNameKey), Loc.Get(LastPrizeKey), money);
            Performances++;
            QuestEvents.Raise("gala.perform");
            CampusRx.Audio.EventSfx.Play(CampusRx.Audio.EventSfx.Kind.Applause, 0.6f);
            if (tier == 0) QuestEvents.Raise("gala.first_prize");
            return true;
        }

        static T At<T>(T[] a, int i) => a != null && a.Length > 0 ? a[Mathf.Clamp(i, 0, a.Length - 1)] : default;

#if UNITY_EDITOR
        public void Configure(GameSession owner, ArtGalaConfig settings, PhoneService phoneService, FinalExamService semesterService, GameObject galaProps)
        { session = owner; config = settings; phone = phoneService; semester = semesterService; props = galaProps; }
#endif
    }
}
