using CampusRx.Core;
using UnityEngine;

namespace CampusRx.Events
{
    /// <summary>阳光长跑: the semester running requirement tracked by the phone app (乐跑) — windows, target and rewards.</summary>
    [CreateAssetMenu(menuName = "Campus Rx/Events/Sun Run Config", fileName = "SunRunConfig")]
    public sealed class SunRunConfig : ScriptableObject
    {
        [Tooltip("Running counts in these windows (morning and evening).")]
        public ClockTime morningFrom = new ClockTime(6, 0);
        public ClockTime morningTo = new ClockTime(8, 0);
        public ClockTime eveningFrom = new ClockTime(16, 0);
        public ClockTime eveningTo = new ClockTime(21, 30);
        [Tooltip("Only movement at least this fast counts (m/s; walk 2.2, sprint 5).")]
        public float minSpeed = 3.6f;
        [Tooltip("The campus is compressed (positionScale 0.42): shown km = game km × this.")]
        public float distanceScale = 2.4f;
        [Tooltip("Shown km needed per semester.")]
        public float targetKm = 12f;
        [Tooltip("A toast every this many shown km.")]
        public float stepKm = 1f;
        [Tooltip("Announcement (class chat) in the semester's first week on this weekday / time; reminder in reminderWeek if under half.")]
        public Weekday announceDay = Weekday.Tuesday;
        public ClockTime announceAt = new ClockTime(12, 15);
        [Min(1)] public int reminderWeek = 3;
        [Tooltip("Missing the target costs this many credits (体育成绩); reaching it gives mood.")]
        public int failCredits = 1;
        public float passMood = 5f;
    }
}
