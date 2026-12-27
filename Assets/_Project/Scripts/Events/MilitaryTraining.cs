using CampusRx.Characters;
using CampusRx.Core;
using CampusRx.MiniGames;
using CampusRx.Phone;
using CampusRx.Quests;
using UnityEngine;

namespace CampusRx.Events
{
    /// <summary>
    /// 军训 (DESIGN.md 学期事件, 开学第一周): every evening of the first week the freshmen drill on the sports ground.
    /// The counselor announces it on the first morning, the class monitor reminds you on drill afternoons; at the
    /// formation (<see cref="DrillSpot"/>) E starts the 踢正步 march game (normal drill), and on the last day the
    /// 汇报表演 (review parade) grades the week: 优秀学员 / 合格 / 需要加练, and the camo uniform goes into the wardrobe.
    /// Skipping a drill gets you noticed. Saved as SaveData.flags "drill.*".
    /// </summary>
    public sealed class MilitaryTraining : MonoBehaviour
    {
        const string Prefix = "drill.";

        [SerializeField] GameSession session;
        [SerializeField] MilitaryTrainingConfig config;
        [SerializeField] PhoneService phone;
        [SerializeField] SaveService save;
        [Tooltip("Optional: approved sick leave (病假条) excuses a missed drill.")]
        [SerializeField] CampusRx.Health.SickLeave sickLeave;
        [Tooltip("Shown only while a drill is on (instructor and formation).")]
        [SerializeField] GameObject props;

        int attendedMask, skippedMask, remindedMask;
        bool announced;
        bool propsShown = true;

        public MilitaryTrainingConfig Config => config;
        /// <summary>0 = review not done, 1 = 优秀学员, 2 = 合格, 3 = 需要加练.</summary>
        public int ReviewGrade { get; private set; }
        public int Attended => Bits(attendedMask);
        public int Skipped => Bits(skippedMask);
        public int LastDrillDay => config != null ? config.firstDay + config.days - 1 : 0;

        static int Bits(int m) { int n = 0; while (m != 0) { n += m & 1; m >>= 1; } return n; }

        /// <summary>Index of <paramref name="day"/> in the drill week, or -1.</summary>
        public int DrillIndex(int day) => config == null || day < config.firstDay || day >= config.firstDay + config.days ? -1 : day - config.firstDay;

        public bool IsReviewDay(int day) => config != null && day == LastDrillDay;

        public bool IsOn
        {
            get
            {
                if (session == null || session.Clock == null || config == null) return false;
                var now = session.Clock.Now;
                return DrillIndex(now.Day) >= 0 && now.MinuteOfDay >= config.start.Minutes && now.MinuteOfDay < config.end.Minutes;
            }
        }

        public bool DrilledToday
        {
            get
            {
                if (session == null || session.Clock == null) return false;
                int i = DrillIndex(session.Clock.Now.Day);
                return i >= 0 && (attendedMask & (1 << i)) != 0;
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
            bool on = IsOn;
            if (props != null && on != propsShown) { props.SetActive(on); propsShown = on; }
            // The shop's load clears outfit unlocks: keep the uniform once the week is done.
            if (ReviewGrade > 0 && config.unlockOutfits.Length > 0 && !OutfitUnlocks.Has(config.unlockOutfits[0]))
                foreach (var id in config.unlockOutfits) OutfitUnlocks.Add(id);

            var now = session.Clock.Now;
            int i = DrillIndex(now.Day);
            if (i < 0 || phone == null) return;
            int bit = 1 << i;
            if (!announced && now.MinuteOfDay >= config.announceAt.Minutes)
            {
                announced = true;
                phone.Post(PhoneThreads.Counselor, config.announceSenderKey, "drill.announce",
                    new object[] { config.start.ToString(), Loc.Get("weekday." + (int)(Weekday)(LastDrillDay % 7)) });
            }
            if ((attendedMask & bit) == 0 && (remindedMask & bit) == 0 && now.MinuteOfDay >= config.remindAt.Minutes && now.MinuteOfDay < config.end.Minutes)
            {
                remindedMask |= bit;
                phone.Post(PhoneThreads.Class, config.remindSenderKey, IsReviewDay(now.Day) ? "drill.remind_review" : "drill.remind",
                    new object[] { config.start.ToString() });
            }
            if ((attendedMask & bit) == 0 && (skippedMask & bit) == 0 && now.MinuteOfDay >= config.end.Minutes)
            {
                skippedMask |= bit;
                if (sickLeave != null && sickLeave.Covers(now.Day))
                {
                    sickLeave.MarkUsed();
                    phone.Post(PhoneThreads.Class, config.remindSenderKey, "leave.drill");
                    return;
                }
                session.ModifyStats(mood: config.skipMood, notify: false);
                phone.Post(PhoneThreads.Class, config.remindSenderKey, IsReviewDay(now.Day) ? "drill.skipped_review" : "drill.skipped");
                QuestEvents.Raise("drill.skip");
            }
        }

        /// <summary>The march game for today's drill is over: apply rewards. Returns false if it doesn't count.</summary>
        public bool Finish(MiniGameResult result)
        {
            if (result == null || !result.Completed || !IsOn || DrilledToday) return false;
            var now = session.Clock.Now;
            attendedMask |= 1 << DrillIndex(now.Day);
            float ratio = result.maxScore > 0 ? (float)result.score / result.maxScore : 0f;
            bool review = IsReviewDay(now.Day);
            if (config.minutes > 0)
            {
                bool prev = session.SuppressTimeDrain;
                session.SuppressTimeDrain = true;
                session.Clock.JumpTo(now.AddMinutes(config.minutes));
                session.SuppressTimeDrain = prev;
            }
            QuestEvents.Raise("drill.attend");
            if (!review)
            {
                bool praised = ratio >= config.praiseRatio;
                session.ModifyStats(energy: config.energy, mood: config.mood + (praised ? config.praiseMood : 0f));
                session.Toast(praised ? "drill.done_praised" : "drill.done", Attended, config.days);
                return true;
            }
            int tier = config.reviewRatios.Length;
            for (int k = 0; k < config.reviewRatios.Length; k++)
                if (ratio >= config.reviewRatios[k]) { tier = k; break; }
            ReviewGrade = tier + 1;
            int money = At(config.reviewMoney, tier);
            session.ModifyStats(energy: config.energy, mood: At(config.reviewMood, tier), money: money);
            foreach (var id in config.unlockOutfits) OutfitUnlocks.Add(id);
            session.Toast("drill.review_done", Loc.Get("drill.grade." + tier), money);
            if (phone != null)
                phone.Post(PhoneThreads.Counselor, config.announceSenderKey, "drill.review_message",
                    new object[] { Loc.Get("drill.grade." + tier), Attended, config.days });
            QuestEvents.Raise("drill.graduate");
            if (tier == 0) QuestEvents.Raise("drill.honor");
            return true;
        }

        static T At<T>(T[] a, int i) => a != null && a.Length > 0 ? a[Mathf.Clamp(i, 0, a.Length - 1)] : default;

        void OnSaving(SaveData data)
        {
            data.flags.RemoveAll(f => f.StartsWith(Prefix));
            data.flags.Add(Prefix + "attended=" + attendedMask);
            data.flags.Add(Prefix + "skipped=" + skippedMask);
            data.flags.Add(Prefix + "reminded=" + remindedMask);
            data.flags.Add(Prefix + "grade=" + ReviewGrade);
            data.flags.Add(Prefix + "announced=" + (announced ? 1 : 0));
        }

        void OnLoaded(SaveData data)
        {
            attendedMask = skippedMask = remindedMask = 0;
            ReviewGrade = 0;
            bool any = false;
            announced = false;
            if (data.flags != null)
                foreach (var f in data.flags)
                {
                    if (!f.StartsWith(Prefix)) continue;
                    int eq = f.LastIndexOf('=');
                    if (eq < 0 || !int.TryParse(f.Substring(eq + 1), out int v)) continue;
                    any = true;
                    switch (f.Substring(Prefix.Length, eq - Prefix.Length))
                    {
                        case "attended": attendedMask = v; break;
                        case "skipped": skippedMask = v; break;
                        case "reminded": remindedMask = v; break;
                        case "grade": ReviewGrade = v; break;
                        case "announced": announced = v != 0; break;
                    }
                }
            // A save from before 军训 existed: if its clock is already in the drill week, don't nag about the past.
            if (!any && session != null && session.Clock != null && DrillIndex(session.Clock.Now.Day) < 0 && session.Clock.Now.Day > LastDrillDay)
                announced = true;
        }

#if UNITY_EDITOR
        public void Configure(GameSession owner, MilitaryTrainingConfig settings, PhoneService phoneService, SaveService saveService, GameObject drillProps)
        { session = owner; config = settings; phone = phoneService; save = saveService; props = drillProps; }
        public void DebugReset() { attendedMask = skippedMask = remindedMask = 0; ReviewGrade = 0; announced = false; }
#endif
    }
}
