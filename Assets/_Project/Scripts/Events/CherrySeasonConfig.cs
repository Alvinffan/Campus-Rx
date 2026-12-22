using CampusRx.Core;
using UnityEngine;

namespace CampusRx.Events
{
    /// <summary>樱花季 (DESIGN.md 学期事件): when the cherry grove blooms, its visitors and photo spots.</summary>
    [CreateAssetMenu(fileName = "CherrySeasonConfig", menuName = "Campus Rx/Events/Cherry Season Config")]
    public sealed class CherrySeasonConfig : ScriptableObject
    {
        [Header("When")]
        [Tooltip("Semesters whose number % 2 equals this are spring semesters (the game starts in autumn: semester 1).")]
        [Range(0, 1)] public int springSemesterParity = 0;
        [Tooltip("First week of the spring semester (1 = its first week) the trees are in bloom.")]
        [Min(1)] public int fromWeekOfSemester = 1;
        [Min(1)] public int weeks = 2;

        [Header("Messages")]
        public ClockTime announceAt = new ClockTime(9, 0);
        public string announceSenderKey = "phone.sender.monitor";
        [Tooltip("Day of the season's last week the 'last chance' message comes, at announceAt.")]
        public Weekday lastChanceDay = Weekday.Saturday;

        [Header("Visitors (樱花季游客)")]
        public ClockTime visitorsFrom = new ClockTime(9, 0);
        public ClockTime visitorsUntil = new ClockTime(17, 30);
        [Tooltip("Visitors standing in the grove on weekdays (the first N); at weekends all of them come.")]
        [Min(0)] public int weekdayVisitors = 4;

        [Header("Photo spots")]
        [Tooltip("Photos can be taken between these hours (daylight).")]
        public ClockTime photoFrom = new ClockTime(7, 0);
        public ClockTime photoUntil = new ClockTime(18, 30);
        [Tooltip("Collectible set the photos go into (Photo kind).")]
        public string photoSetId = "cherry";
        [Tooltip("Extra mood for walking under the blossoms: once a day, the first time you come close.")]
        public float strollMood = 3f;
        [Min(1f)] public float strollRadius = 25f;
    }
}
