using CampusRx.Core;
using UnityEngine;

namespace CampusRx.Events
{
    /// <summary>军训 (DESIGN.md 学期事件, 开学第一周): calendar, rewards and messages of the freshman drill week.</summary>
    [CreateAssetMenu(fileName = "MilitaryTrainingConfig", menuName = "Campus Rx/Events/Military Training Config")]
    public sealed class MilitaryTrainingConfig : ScriptableObject
    {
        [Header("Calendar")]
        [Tooltip("Day index of the first drill (day 0 = the first Monday).")]
        [Min(0)] public int firstDay = 0;
        [Tooltip("Drill days in a row; the last one is the 汇报表演 (review parade).")]
        [Min(1)] public int days = 5;
        public ClockTime start = new ClockTime(17, 0);
        public ClockTime end = new ClockTime(18, 30);
        [Tooltip("Game minutes a drill takes once the march game is over.")]
        [Min(0)] public int minutes = 60;
        [Tooltip("Energy needed to join.")]
        [Min(0f)] public float minEnergy = 10f;

        [Header("Messages")]
        public ClockTime announceAt = new ClockTime(10, 20);
        public string announceSenderKey = "phone.sender.counselor";
        [Tooltip("Daily reminder in the class chat on drill days (if not drilled yet).")]
        public ClockTime remindAt = new ClockTime(16, 30);
        public string remindSenderKey = "phone.sender.monitor";

        [Header("Rewards (normal drill)")]
        public float energy = -12f;
        public float mood = 3f;
        [Tooltip("Ratio of the march score needed for the instructor's praise (extra mood).")]
        [Range(0f, 1f)] public float praiseRatio = 0.85f;
        public float praiseMood = 3f;

        [Header("汇报表演 (last day)")]
        [Tooltip("Score ratios for 优秀学员 / 合格; below the second = 需要加练 (still graduates).")]
        public float[] reviewRatios = { 0.85f, 0.5f };
        public int[] reviewMoney = { 100, 30, 0 };
        public float[] reviewMood = { 10f, 5f, 2f };
        [Tooltip("Outfit items unlocked for the wardrobe when the week is over (attended the review).")]
        public string[] unlockOutfits = { "top_camo", "bottom_camo", "hat_camo" };

        [Header("Skipping")]
        [Tooltip("Mood change when the instructor notices you skipped.")]
        public float skipMood = -2f;
    }
}
