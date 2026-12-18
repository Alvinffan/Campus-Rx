using System;
using UnityEngine;

namespace CampusRx.Core
{
    [Serializable]
    public sealed class ClassSession
    {
        [Tooltip("Stable id, e.g. pharmacology.")]
        public string courseId;
        [Tooltip("Localization key for the course name, e.g. course.pharmacology.")]
        public string nameKey;
        [Tooltip("CampusPlace id where the class is held, e.g. teaching or lab.")]
        public string placeId;
        public WeekdayMask days = WeekdayMask.Weekdays;
        public ClockTime start;
        public ClockTime end;

        public ClassSession(string courseId, string nameKey, string placeId, WeekdayMask days, ClockTime start, ClockTime end)
        {
            this.courseId = courseId;
            this.nameKey = nameKey;
            this.placeId = placeId;
            this.days = days;
            this.start = start;
            this.end = end;
        }

        public bool IsOn(Weekday day) => (days & (WeekdayMask)(1 << (int)day)) != 0;
        public GameTime StartOn(int day) => new GameTime(day, start.Minutes);
        public GameTime EndOn(int day) => new GameTime(day, end.Minutes);
    }

    /// <summary>The weekly timetable (课表). Same every week for now.</summary>
    [CreateAssetMenu(fileName = "ClassSchedule", menuName = "Campus Rx/Class Schedule")]
    public sealed class ClassSchedule : ScriptableObject
    {
        public ClassSession[] sessions =
        {
            new ClassSession("pharmacology", "course.pharmacology", "teaching", WeekdayMask.Monday | WeekdayMask.Wednesday | WeekdayMask.Friday, new ClockTime(8, 0), new ClockTime(9, 40)),
            new ClassSession("organic_chem", "course.organic_chem", "teaching", WeekdayMask.Tuesday | WeekdayMask.Thursday, new ClockTime(8, 0), new ClockTime(9, 40)),
            new ClassSession("tcm_basics", "course.tcm_basics", "teaching", WeekdayMask.Monday | WeekdayMask.Wednesday, new ClockTime(14, 0), new ClockTime(15, 40)),
            new ClassSession("pharmaceutics_lab", "course.pharmaceutics_lab", "lab", WeekdayMask.Tuesday | WeekdayMask.Thursday, new ClockTime(14, 0), new ClockTime(16, 30)),
            new ClassSession("english", "course.english", "teaching", WeekdayMask.Friday, new ClockTime(10, 0), new ClockTime(11, 30)),
            new ClassSession("pharmacology_lab", "course.pharmacology_lab", "lab", WeekdayMask.Friday, new ClockTime(14, 0), new ClockTime(16, 30)),
        };

        /// <summary>The class running at <paramref name="time"/> (start inclusive, end exclusive).</summary>
        public bool TryGetCurrent(GameTime time, out ClassSession session)
        {
            int minute = time.MinuteOfDay;
            foreach (var s in sessions)
            {
                if (s.IsOn(time.Weekday) && minute >= s.start.Minutes && minute < s.end.Minutes)
                {
                    session = s;
                    return true;
                }
            }
            session = null;
            return false;
        }

        /// <summary>The next class starting strictly after <paramref name="time"/>, searching up to a week ahead.</summary>
        public bool TryGetNext(GameTime time, out ClassSession session, out GameTime startsAt)
        {
            session = null;
            startsAt = default;
            for (int d = 0; d <= 7; d++)
            {
                int day = time.Day + d;
                var weekday = (Weekday)(day % 7);
                foreach (var s in sessions)
                {
                    if (!s.IsOn(weekday))
                        continue;
                    var start = s.StartOn(day);
                    if (start <= time || (session != null && start >= startsAt))
                        continue;
                    session = s;
                    startsAt = start;
                }
                if (session != null)
                    return true;
            }
            return false;
        }
    }
}
