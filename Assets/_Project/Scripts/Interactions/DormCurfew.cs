using CampusRx.Core;
using CampusRx.Phone;
using CampusRx.Quests;
using UnityEngine;

namespace CampusRx.Interactions
{
    /// <summary>
    /// 宿舍门禁: shortly before the curfew a roommate asks in the dorm chat where you are; walking into the dorm while
    /// it is locked means the dorm auntie lets you in with a scolding (mood down, world event dorm.curfew), and every
    /// few late nights the counselor sends a message. Late returns are saved (SaveData.flags curfew.count=).
    /// </summary>
    public sealed class DormCurfew : MonoBehaviour
    {
        const string CountFlag = "curfew.count=";
        const float CheckSeconds = 0.4f;

        [SerializeField] GameSession session;
        [SerializeField] DormCurfewConfig config;
        [SerializeField] SaveService save;
        [SerializeField] PhoneService phone;

        CampusPlace dorm;
        bool? wasInside;
        int lateCount;
        int lastPenaltyNight = -1, lastReminderNight = -1;
        float timer;

        public int LateCount => lateCount;

        public void Configure(GameSession session, DormCurfewConfig config, SaveService save, PhoneService phone)
        {
            this.session = session; this.config = config; this.save = save; this.phone = phone;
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

        /// <summary>The night a time belongs to: after midnight still counts as the evening before.</summary>
        int Night(GameTime t) => t.MinuteOfDay < config.openHour * 60 ? t.Day - 1 : t.Day;

        void Update()
        {
            timer -= Time.deltaTime;
            if (timer > 0f || session == null || config == null || session.Clock == null || session.Player == null) return;
            timer = CheckSeconds;
            if (dorm == null && session.Campus != null)
                foreach (var p in session.Campus.Places)
                    if (p != null && p.PlaceId == config.placeId) { dorm = p; break; }
            if (dorm == null) return;

            var now = session.Clock.Now;
            int m = now.MinuteOfDay;
            bool inside = dorm.ContainsPoint(session.Player.position, 0.5f);
            bool locked = config.IsLocked(m);

            if (!inside && !locked && m >= config.CurfewMinuteOfDay - config.reminderMinutesBefore && lastReminderNight != Night(now))
            {
                lastReminderNight = Night(now);
                phone?.Post(PhoneThreads.Dorm, "phone.sender.roommate1", "curfew.reminder", new object[] { config.curfewHour, config.curfewMinute });
            }

            if (wasInside == false && inside && locked && !session.IsBusy && lastPenaltyNight != Night(now))
                LateReturn(now);
            wasInside = inside;
        }

        void LateReturn(GameTime now)
        {
            lastPenaltyNight = Night(now);
            lateCount++;
            session.ModifyStats(mood: config.moodPenalty);
            session.Toast("curfew.late");
            QuestEvents.Raise("dorm.curfew");
            if (lateCount % config.counselorEvery == 0)
                phone?.Post(PhoneThreads.Counselor, "phone.sender.counselor", "curfew.counselor", new object[] { lateCount });
        }

        void OnSaving(SaveData data)
        {
            data.flags.RemoveAll(f => f.StartsWith(CountFlag));
            data.flags.Add(CountFlag + lateCount);
        }

        void OnLoaded(SaveData data)
        {
            lateCount = 0; wasInside = null; lastPenaltyNight = -1; lastReminderNight = -1;
            if (data.flags == null) return;
            foreach (var f in data.flags)
                if (f.StartsWith(CountFlag)) int.TryParse(f.Substring(CountFlag.Length), out lateCount);
        }

        /// <summary>Tests: forget tonight's reminder / penalty and where the player was.</summary>
        public void DebugReset() { wasInside = null; lastPenaltyNight = -1; lastReminderNight = -1; timer = 0f; }
    }
}
