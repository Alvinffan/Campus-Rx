using System.Collections.Generic;
using CampusRx.Core;
using CampusRx.Phone;
using CampusRx.Quests;
using UnityEngine;

namespace CampusRx.Interactions
{
    /// <summary>
    /// 翘课点名: while you skip a class, the teacher may take the register. A roommate warns you in the dorm
    /// group chat and you pick: 找室友代答 (costs 人情值, may get caught), 马上赶过去 (reach the building before
    /// your name comes up), or 算了 (marked absent). Penalties and messages come from <see cref="RollCallConfig"/>.
    /// </summary>
    public sealed class RollCallService : MonoBehaviour
    {
        enum Choice { Waiting, Rushing }

        [SerializeField] GameSession session;
        [SerializeField] SaveService saveService;
        [SerializeField] PhoneService phone;
        [SerializeField] RollCallConfig config;
        [Tooltip("Optional: 老师们 friendly lowers the proxy caught chance, 宿舍楼 friendly halves the favour cost.")]
        [SerializeField] CampusRx.Social.ReputationService reputation;
        [Tooltip("Optional: approved sick leave (病假条) excuses the roll call.")]
        [SerializeField] CampusRx.Health.SickLeave sickLeave;

        readonly Dictionary<string, int> planned = new Dictionary<string, int>(); // courseId -> minute of day, -1 = none
        int plannedDay = -1;
        GameClock subscribedClock;

        ClassSession active;
        int activeDay;
        GameTime deadline;
        PhoneMessage question;
        Choice choice;

        public bool HasActiveRollCall => active != null;

        void OnEnable()
        {
            subscribedClock = session != null ? session.Clock : null;
            if (subscribedClock == null) return;
            subscribedClock.MinuteChanged += OnMinute;
            subscribedClock.Jumped += OnJumped;
        }

        void OnDisable()
        {
            if (subscribedClock == null) return;
            subscribedClock.MinuteChanged -= OnMinute;
            subscribedClock.Jumped -= OnJumped;
            subscribedClock = null;
        }

        void OnJumped(GameTime from, GameTime to) => OnMinute(to);

        void OnMinute(GameTime now)
        {
            if (config == null || session.Schedule == null) return;
            if (active != null)
            {
                UpdateActive(now);
                return;
            }
            if (now.Day != plannedDay)
            {
                plannedDay = now.Day;
                planned.Clear();
            }
            if (!session.Schedule.TryGetCurrent(now, out var s) || Attended(now.Day, s)) return;
            if (!planned.TryGetValue(s.courseId, out int minute))
            {
                int from = s.start.Minutes + config.earliestAfterStart;
                int to = s.end.Minutes - config.windowMinutes;
                minute = to > from && Random.value < config.chance ? Random.Range(from, to) : -1;
                planned[s.courseId] = minute;
            }
            if (minute >= 0 && now.MinuteOfDay >= minute && now.MinuteOfDay < s.end.Minutes)
            {
                planned[s.courseId] = -1;
                Trigger(s, now);
            }
        }

        /// <summary>Start a roll call for <paramref name="s"/> right now (tests, story events).</summary>
        public void Trigger(ClassSession s, GameTime now)
        {
            if (active != null || s == null) return;
            string className = Loc.Get(s.nameKey), placeName = Loc.Get("place." + s.placeId);
            if (PlayerAt(s))
            {
                session.Toast("rollcall.present", className);
                return;
            }
            if (sickLeave != null && sickLeave.Covers(now.Day))
            {
                sickLeave.MarkUsed();
                phone.Post(PhoneThreads.Dorm, config.roommateSenderKey, "leave.rollcall", new object[] { className });
                return;
            }
            active = s;
            activeDay = now.Day;
            deadline = now.AddMinutes(config.windowMinutes);
            choice = Choice.Waiting;
            var replies = new List<PhoneReply>();
            if (session.Stats.favor >= ProxyCost)
                replies.Add(new PhoneReply("rollcall.reply_proxy", ChooseProxy));
            replies.Add(new PhoneReply("rollcall.reply_rush", ChooseRush));
            replies.Add(new PhoneReply("rollcall.reply_giveup", ChooseGiveUp));
            question = phone.Post(PhoneThreads.Dorm, config.roommateSenderKey, "rollcall.alert",
                new object[] { className, placeName, config.windowMinutes }, replies.ToArray());
        }

        void UpdateActive(GameTime now)
        {
            if (Attended(activeDay, active) || (choice == Choice.Rushing && PlayerAt(active)))
            {
                MadeIt();
                return;
            }
            if (now >= deadline || now.Day != activeDay)
                Absent();
        }

        int ProxyCost => reputation != null && reputation.Config != null && reputation.IsFriendly("dorm")
            ? Mathf.CeilToInt(config.proxyFavorCost * reputation.Config.dormProxyCostMultiplier) : config.proxyFavorCost;
        float CaughtChance => reputation != null && reputation.Config != null && reputation.IsFriendly("staff")
            ? config.proxyCaughtChance * reputation.Config.staffCaughtMultiplier : config.proxyCaughtChance;

        void ChooseProxy()
        {
            if (active == null) return;
            string className = Loc.Get(active.nameKey);
            if (Random.value < CaughtChance)
            {
                QuestEvents.Raise("rollcall.caught");
                session.ModifyStats(credits: -config.caughtCreditPenalty, mood: -config.caughtMoodPenalty, favor: -ProxyCost);
                phone.Post(PhoneThreads.Dorm, config.roommateSenderKey, "rollcall.proxy_caught");
                phone.Post(PhoneThreads.Counselor, "phone.sender.counselor", "rollcall.counselor_caught", new object[] { className, config.caughtCreditPenalty });
            }
            else
            {
                session.ModifyStats(favor: -ProxyCost);
                phone.Post(PhoneThreads.Dorm, config.roommateSenderKey, "rollcall.proxy_ok", new object[] { ProxyCost });
            }
            Clear();
        }

        void ChooseRush()
        {
            if (active == null) return;
            choice = Choice.Rushing;
            session.Toast("rollcall.rush_toast", config.windowMinutes, Loc.Get("place." + active.placeId));
        }

        void ChooseGiveUp() => Absent();

        void MadeIt()
        {
            phone.Expire(question);
            session.ModifyStats(mood: config.madeItMood);
            session.Toast("rollcall.made_it", Loc.Get(active.nameKey));
            phone.Post(PhoneThreads.Dorm, config.roommateSenderKey, "rollcall.made_it_chat");
            Clear();
        }

        void Absent()
        {
            if (active == null) return;
            phone.Expire(question);
            QuestEvents.Raise("class.skip");
            session.ModifyStats(credits: -config.absenceCreditPenalty, mood: -config.absenceMoodPenalty);
            phone.Post(PhoneThreads.Counselor, "phone.sender.counselor", "rollcall.counselor_absent",
                new object[] { Loc.Get(active.nameKey), config.absenceCreditPenalty });
            Clear();
        }

        void Clear()
        {
            active = null;
            question = null;
        }

        bool Attended(int day, ClassSession s) => saveService != null && saveService.Attendance.Has(day, s.courseId);

        bool PlayerAt(ClassSession s)
        {
            if (session.Player == null || session.Campus == null || !session.Campus.TryGet(s.placeId, out var place)) return false;
            Vector3 d = session.Player.position - place.Inside;
            d.y = 0f;
            return d.sqrMagnitude <= config.arriveRadius * config.arriveRadius;
        }

#if UNITY_EDITOR
        public void Configure(GameSession owner, SaveService save, PhoneService phoneService, RollCallConfig settings)
        {
            session = owner; saveService = save; phone = phoneService; config = settings;
        }
#endif
    }
}
