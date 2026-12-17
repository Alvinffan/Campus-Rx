using CampusRx.Core;
using UnityEngine;

namespace CampusRx.Interactions
{
    /// <summary>
    /// A seat in a classroom (博学楼) or lab: attend the class scheduled here now (or starting soon),
    /// skipping to its end for credits. Each class (day + course) can be attended once.
    /// </summary>
    public sealed class ClassroomSeat : ScriptedInteractable
    {
        [Tooltip("CampusPlace id whose classes this seat attends: teaching or lab.")]
        [SerializeField] string placeId = "teaching";
        [Tooltip("Keeps the attended-class log (and saves it).")]
        [SerializeField] SaveService saveService;

        ClassSession pendingClass;
        int pendingDay;
        bool pendingLate;

        public string PlaceId => placeId;
        public override string PromptKey => "interact.attend_class";

        public override void Interact(GameSession session)
        {
            if (!CanStart(session))
                return;
            if (session.Schedule == null || session.Schedule.sessions == null)
            {
                Debug.LogError($"[Campus Rx] ClassroomSeat '{name}': session has no ClassSchedule.", this);
                return;
            }

            var now = session.Clock.Now;
            var current = FindJoinable(session.Schedule, now, out ClassSession alreadyAttended);
            if (current != null)
            {
                pendingClass = current;
                pendingDay = now.Day;
                pendingLate = now.MinuteOfDay > current.start.Minutes + Balance.lateGraceMinutes;
                RunScripted(session);
                return;
            }
            if (alreadyAttended != null)
            {
                session.Toast("toast.class_already", Loc.Get(alreadyAttended.nameKey));
                return;
            }
            ToastNoClass(session, now);
        }

        /// <summary>A class at this place today that can be joined now and hasn't been attended yet.</summary>
        ClassSession FindJoinable(ClassSchedule schedule, GameTime now, out ClassSession alreadyAttended)
        {
            alreadyAttended = null;
            int minute = now.MinuteOfDay;
            foreach (var s in schedule.sessions)
            {
                if (s == null || s.placeId != placeId || !s.IsOn(now.Weekday))
                    continue;
                if (minute < s.start.Minutes - Balance.earlyArrivalMinutes || minute >= s.end.Minutes)
                    continue;
                if (saveService != null && saveService.Attendance.Has(now.Day, s.courseId))
                {
                    alreadyAttended = s;
                    continue;
                }
                return s;
            }
            return null;
        }

        void ToastNoClass(GameSession session, GameTime now)
        {
            ClassSession next = null;
            GameTime nextStart = default;
            for (int d = 0; d <= 7 && next == null; d++)
            {
                int day = now.Day + d;
                var weekday = (Weekday)(day % 7);
                foreach (var s in session.Schedule.sessions)
                {
                    if (s == null || s.placeId != placeId || !s.IsOn(weekday))
                        continue;
                    var start = s.StartOn(day);
                    if (start <= now || (next != null && start >= nextStart))
                        continue;
                    next = s;
                    nextStart = start;
                }
            }

            if (next == null)
                session.Toast("toast.class_none");
            else if (nextStart.Day == now.Day)
                session.Toast("toast.class_none_next_today", Loc.Get(next.nameKey), nextStart.Hour, nextStart.Minute);
            else
                session.Toast("toast.class_none_next", Loc.Get(next.nameKey), WeekdayName(nextStart.Weekday), nextStart.Hour, nextStart.Minute);
        }

        protected override void ApplyScripted(GameSession session)
        {
            var course = pendingClass;
            pendingClass = null;
            if (course == null)
                return;
            var balance = Balance;

            JumpClockWithoutDrain(session, course.EndOn(pendingDay));
            int credits = pendingLate
                ? Mathf.RoundToInt(balance.classCredits * balance.lateCreditMultiplier)
                : balance.classCredits;
            session.ModifyStats(credits: credits, energy: -balance.classEnergyCost, mood: balance.classMoodChange);
            if (saveService != null)
                saveService.Attendance.Add(pendingDay, course.courseId);
            else
                Debug.LogWarning($"[Campus Rx] ClassroomSeat '{name}' has no SaveService; attendance is not tracked.", this);

            QueueToast(pendingLate ? "toast.class_done_late" : "toast.class_done", Loc.Get(course.nameKey), credits);
        }
    }
}
