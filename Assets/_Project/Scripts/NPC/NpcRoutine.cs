using System;
using CampusRx.Core;
using UnityEngine;

namespace CampusRx.NPC
{
    /// <summary>
    /// A student's daily timetable of where to be (DESIGN.md: NPC 日程). The active step is the latest one whose
    /// start has passed today (or, before the first step of the day, the last step of a previous day).
    /// Resolution is a pure function of (time, NPC seed), so every NPC can recompute it each minute without state.
    /// Assets live in Assets/_Project/Data/NPC/.
    /// </summary>
    [CreateAssetMenu(fileName = "NpcRoutine", menuName = "Campus Rx/NPC Routine")]
    public sealed class NpcRoutine : ScriptableObject
    {
        [Tooltip("Chance (0-1) that an NPC skips a given class; decided once per NPC per class per day.")]
        [Range(0f, 1f)] public float classSkipChance = 0f;
        [Tooltip("AttendClass steps send the NPC to class this many game minutes before it starts.")]
        [Min(0)] public int classLeadMinutes = 30;
        [Tooltip("Any order works; ties at the same start time go to the later entry.")]
        public NpcRoutineStep[] steps = TypicalSteps();

        void Reset() => ApplyTypicalPreset();

        /// <summary>Hard-working student: breakfast, every class, library between classes, lake in the evening.</summary>
        [ContextMenu("Apply Typical Student Preset")]
        public void ApplyTypicalPreset()
        {
            classSkipChance = 0f;
            classLeadMinutes = 30;
            steps = TypicalSteps();
        }

        static NpcRoutineStep[] TypicalSteps()
        {
            return new[]
            {
                new NpcRoutineStep("sleep", 0, 0, WeekdayMask.All, NpcTargetKind.Home),
                new NpcRoutineStep("breakfast", 6, 50, WeekdayMask.Weekdays, NpcTargetKind.RandomPlace, placeIds: Canteens()),
                new NpcRoutineStep("morning_class", 7, 30, WeekdayMask.Weekdays, NpcTargetKind.AttendClass, placeId: "library", fallback: NpcTargetKind.Place),
                new NpcRoutineStep("weekend_breakfast", 8, 0, WeekdayMask.Weekend, NpcTargetKind.RandomPlace, placeIds: Canteens()),
                new NpcRoutineStep("weekend_outing", 9, 0, WeekdayMask.Weekend, NpcTargetKind.RandomPlace, placeIds: new[] { "library", "museum" }),
                new NpcRoutineStep("lunch", 11, 40, WeekdayMask.All, NpcTargetKind.RandomPlace, placeIds: Canteens()),
                new NpcRoutineStep("afternoon_class", 13, 20, WeekdayMask.Weekdays, NpcTargetKind.AttendClass, placeId: "library", fallback: NpcTargetKind.Place),
                new NpcRoutineStep("weekend_lake", 13, 20, WeekdayMask.Weekend, NpcTargetKind.Lake),
                new NpcRoutineStep("dinner", 17, 30, WeekdayMask.All, NpcTargetKind.RandomPlace, placeIds: Canteens()),
                new NpcRoutineStep("evening_lake", 18, 30, WeekdayMask.All, NpcTargetKind.Lake),
                new NpcRoutineStep("evening_study", 20, 0, WeekdayMask.Weekdays, NpcTargetKind.Place, placeId: "library"),
                new NpcRoutineStep("back_to_dorm", 21, 30, WeekdayMask.All, NpcTargetKind.Home),
            };
        }

        /// <summary>Lazy student: sleeps in, skips some classes (going back to bed or to the lake), stays out late.</summary>
        [ContextMenu("Apply Lazy Student Preset")]
        public void ApplyLazyPreset()
        {
            classSkipChance = 0.4f;
            classLeadMinutes = 15;
            steps = LazySteps();
        }

        static NpcRoutineStep[] LazySteps()
        {
            return new[]
            {
                new NpcRoutineStep("sleep", 0, 0, WeekdayMask.All, NpcTargetKind.Home),
                new NpcRoutineStep("morning_class", 7, 45, WeekdayMask.Weekdays, NpcTargetKind.AttendClass, fallback: NpcTargetKind.Home),
                new NpcRoutineStep("lunch", 11, 50, WeekdayMask.All, NpcTargetKind.RandomPlace, placeIds: Canteens()),
                new NpcRoutineStep("afternoon_class", 13, 30, WeekdayMask.Weekdays, NpcTargetKind.AttendClass, fallback: NpcTargetKind.Lake),
                new NpcRoutineStep("weekend_hangout", 13, 30, WeekdayMask.Weekend, NpcTargetKind.RandomPlace, placeIds: new[] { "gate", "museum" }, enterBuilding: false),
                new NpcRoutineStep("dinner", 18, 0, WeekdayMask.All, NpcTargetKind.RandomPlace, placeIds: Canteens()),
                new NpcRoutineStep("evening_lake", 19, 0, WeekdayMask.All, NpcTargetKind.Lake),
                new NpcRoutineStep("back_to_dorm", 22, 45, WeekdayMask.All, NpcTargetKind.Home),
            };
        }

        static string[] Canteens() => new[] { "canteen_1", "canteen_2" };

        /// <summary>
        /// Where an NPC following this routine should be at <paramref name="now"/>.
        /// <paramref name="seed"/> makes per-NPC random choices (which canteen, whether to skip) stable for the day.
        /// </summary>
        public NpcPlan Resolve(GameTime now, ClassSchedule schedule, int seed, string homeDormId)
        {
            if (!TryFindActiveStep(now, out int stepIndex, out int stepDay))
                return NpcPlan.Place(homeDormId, true, false, -1);

            var step = steps[stepIndex];
            if (step.target == NpcTargetKind.AttendClass)
            {
                if (schedule != null && TryFindClass(now, schedule, out var session, out int sessionIndex, out int classDay)
                    && !string.IsNullOrEmpty(session.placeId)
                    && Hash01(seed, classDay, 1000 + sessionIndex) >= classSkipChance)
                    return NpcPlan.Place(session.placeId, true, true, stepIndex);
                var fallback = step.fallback == NpcTargetKind.AttendClass ? NpcTargetKind.Home : step.fallback;
                return ResolveSimple(fallback, step, stepIndex, stepDay, seed, homeDormId);
            }
            return ResolveSimple(step.target, step, stepIndex, stepDay, seed, homeDormId);
        }

        static NpcPlan ResolveSimple(NpcTargetKind kind, NpcRoutineStep step, int stepIndex, int stepDay, int seed, string homeDormId)
        {
            switch (kind)
            {
                case NpcTargetKind.Place:
                    return NpcPlan.Place(step.placeId, step.enterBuilding, false, stepIndex);
                case NpcTargetKind.RandomPlace:
                    var ids = step.placeIds;
                    if (ids == null || ids.Length == 0)
                        return NpcPlan.Place(step.placeId, step.enterBuilding, false, stepIndex);
                    int pick = Mathf.Min(ids.Length - 1, (int)(Hash01(seed, stepDay, stepIndex) * ids.Length));
                    return NpcPlan.Place(ids[pick], step.enterBuilding, false, stepIndex);
                case NpcTargetKind.Lake:
                    return NpcPlan.Lake(stepIndex);
                default:
                    return NpcPlan.Place(homeDormId, true, false, stepIndex);
            }
        }

        /// <summary>Latest step that has started, looking back up to a week. <paramref name="day"/> is the day it started on.</summary>
        bool TryFindActiveStep(GameTime now, out int index, out int day)
        {
            index = -1;
            day = now.Day;
            if (steps == null || steps.Length == 0)
                return false;
            int minute = now.MinuteOfDay;
            for (int back = 0; back <= 7; back++)
            {
                int d = now.Day - back;
                var flag = (WeekdayMask)(1 << (((d % 7) + 7) % 7));
                int bestStart = -1;
                for (int i = 0; i < steps.Length; i++)
                {
                    var s = steps[i];
                    if (s == null || (s.days & flag) == 0)
                        continue;
                    int start = s.start.Minutes;
                    if (back == 0 && start > minute)
                        continue;
                    if (start >= bestStart)
                    {
                        bestStart = start;
                        index = i;
                    }
                }
                if (index >= 0)
                {
                    day = d;
                    return true;
                }
            }
            return false;
        }

        /// <summary>The class running now, or starting within <see cref="classLeadMinutes"/>.</summary>
        bool TryFindClass(GameTime now, ClassSchedule schedule, out ClassSession session, out int sessionIndex, out int classDay)
        {
            sessionIndex = -1;
            classDay = now.Day;
            if (schedule.TryGetCurrent(now, out session))
            {
                sessionIndex = Array.IndexOf(schedule.sessions, session);
                return true;
            }
            if (schedule.TryGetNext(now, out session, out var startsAt) && startsAt - now <= classLeadMinutes)
            {
                sessionIndex = Array.IndexOf(schedule.sessions, session);
                classDay = startsAt.Day;
                return true;
            }
            session = null;
            return false;
        }

        /// <summary>Deterministic pseudo-random value in [0, 1) from three ints (no allocation, no global state).</summary>
        static float Hash01(int a, int b, int c)
        {
            unchecked
            {
                uint h = (uint)a * 0x9E3779B1u;
                h ^= (uint)b * 0x85EBCA77u + 0x632BE5ABu;
                h ^= (uint)c * 0xC2B2AE3Du + 0x27D4EB2Fu;
                h ^= h >> 15;
                h *= 0x2C1B3C6Du;
                h ^= h >> 12;
                h *= 0x297A2D39u;
                h ^= h >> 15;
                return (h & 0xFFFFFFu) / 16777216f;
            }
        }
    }
}
