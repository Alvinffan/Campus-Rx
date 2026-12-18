using UnityEngine;

namespace CampusRx.Interactions
{
    /// <summary>宿舍门禁: times, penalties and reminders for coming back to the dorm late.</summary>
    [CreateAssetMenu(fileName = "DormCurfewConfig", menuName = "Campus Rx/Interactions/Dorm Curfew Config")]
    public sealed class DormCurfewConfig : ScriptableObject
    {
        [Tooltip("CampusPlace id of the player's dorm.")]
        public string placeId = "dorm_a";
        [Tooltip("Doors lock at this hour:minute…")]
        [Range(0, 23)] public int curfewHour = 23;
        [Range(0, 59)] public int curfewMinute = 0;
        [Tooltip("…and open again at this hour.")]
        [Range(0, 12)] public int openHour = 6;
        [Tooltip("A roommate asks where you are if you are still out at this time (minutes before the curfew).")]
        [Min(0)] public int reminderMinutesBefore = 20;
        [Tooltip("Mood change when the dorm auntie has to let you in.")]
        public float moodPenalty = -3f;
        [Tooltip("Every this many late returns the counselor sends a message.")]
        [Min(1)] public int counselorEvery = 2;

        public int CurfewMinuteOfDay => curfewHour * 60 + curfewMinute;
        public bool IsLocked(int minuteOfDay) => minuteOfDay >= CurfewMinuteOfDay || minuteOfDay < openHour * 60;
    }
}
