using UnityEngine;

namespace CampusRx.UI
{
    [CreateAssetMenu(fileName = "ClassReminderConfig", menuName = "Campus Rx/Class Reminder Config")]
    public sealed class ClassReminderConfig : ScriptableObject
    {
        [Tooltip("Toast a reminder when the next class starts in exactly this many in-game minutes.")]
        public int[] reminderMinutesBefore = { 60, 30, 15, 5 };
        [Tooltip("Also toast the moment a class starts.")]
        public bool announceClassStart = true;
    }
}
