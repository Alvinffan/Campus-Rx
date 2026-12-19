using CampusRx.Core;
using UnityEngine;

namespace CampusRx.Exams
{
    /// <summary>毕业 (DESIGN.md 毕业季): when the thesis semester comes, how the thesis is written and judged, the ceremony.</summary>
    [CreateAssetMenu(menuName = "Campus Rx/Exams/Graduation Config", fileName = "GraduationConfig")]
    public sealed class GraduationConfig : ScriptableObject
    {
        [Header("Calendar")]
        [Tooltip("The thesis semester: its final exam is replaced by the thesis defence (大学四年 = 8).")]
        [Min(1)] public int semestersToGraduate = 8;
        [Tooltip("The supervisor sends a thesis topic on this weekday of the thesis semester's first week.")]
        public Weekday topicDay = Weekday.Monday;
        public ClockTime topicAt = new ClockTime(9, 0);
        [Tooltip("The defence is on the semester's exam day (FinalExamConfig times); missing or failing it moves it a week.")]
        [Min(1)] public int retryAfterDays = 7;
        [Tooltip("Ceremony this many days after a passed defence, at this time.")]
        [Min(1)] public int ceremonyAfterDays = 1;
        public ClockTime ceremonyAt = new ClockTime(10, 0);

        [Header("Thesis topic (随机拼题目: thesis.subject.N × thesis.object.N × thesis.angle.N)")]
        [Min(1)] public int subjects = 12;
        [Min(1)] public int objects = 10;
        [Min(1)] public int angles = 8;
        [Tooltip("How many times 换一个 can draw a new topic.")]
        [Min(0)] public int rerolls = 5;

        [Header("Writing and judging")]
        [Tooltip("Library study and lab classes in the thesis semester each add one; full marks at this.")]
        [Min(1)] public int writingTarget = 5;
        [Range(0f, 1f)] public float defenceWeight = 0.6f;
        [Tooltip("Lowest score (0–100) for 优 / 良 / 中 / 及格; below fails.")]
        public int[] gradeFloors = { 85, 75, 65, 55 };
        public float ceremonyMood = 20f;
    }
}
