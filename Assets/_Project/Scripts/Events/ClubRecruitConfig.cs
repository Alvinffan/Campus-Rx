using System;
using CampusRx.Core;
using UnityEngine;

namespace CampusRx.Events
{
    /// <summary>
    /// 社团招新 · 百团大战: the recruitment fair (booths outside 二食堂 on a Sunday early in autumn semesters) and the
    /// weekly activities of the clubs you join. Club text: recruit.csv (club.&lt;id&gt;.* keys).
    /// </summary>
    [CreateAssetMenu(menuName = "Campus Rx/Events/Club Recruit Config", fileName = "ClubRecruitConfig")]
    public sealed class ClubRecruitConfig : ScriptableObject
    {
        [Header("Fair (百团大战)")]
        [Min(1)] public int weekOfSemester = 1;
        public Weekday day = Weekday.Sunday;
        public ClockTime start = new ClockTime(9, 0);
        public ClockTime end = new ClockTime(16, 0);
        [Tooltip("Held in semesters where semester % 2 == this (1 = autumn).")]
        [Range(0, 1)] public int semesterParity = 1;
        [Tooltip("The monitor mentions the fair in the class chat the evening before.")]
        public ClockTime announceAt = new ClockTime(20, 0);
        [Tooltip("Mood from the sweets / flyer at a booth (first visit).")]
        public float flyerMood = 1f;
        public float joinMood = 3f;

        [Header("Weekly activities")]
        public ClockTime inviteAt = new ClockTime(18, 0);
        public ClockTime activityAt = new ClockTime(19, 0);
        [Tooltip("Still joins if free within this many minutes after the start.")]
        [Min(0)] public int lateMinutes = 60;
        [Min(0)] public int activityMinutes = 90;
        public float activityMood = 6f;
        public float activityEnergy = -6f;
        [Tooltip("Activity texts per club: club.<id>.act.<n>.invite / .done.")]
        [Min(1)] public int activityVariants = 3;

        public Club[] clubs =
        {
            new Club("band", true, Weekday.Monday, new Color(0.85f, 0.30f, 0.35f), "senpai_piano"),
            new Club("dub", true, Weekday.Monday, new Color(0.55f, 0.35f, 0.80f), "stage_gown"),
            new Club("photo", false, Weekday.Tuesday, new Color(0.20f, 0.22f, 0.26f), "visitor_a"),
            new Club("tcm", false, Weekday.Wednesday, new Color(0.35f, 0.58f, 0.30f), "student_sample"),
            new Club("volunteer", false, Weekday.Thursday, new Color(0.90f, 0.45f, 0.15f), "visitor_b"),
            new Club("debate", false, Weekday.Monday, new Color(0.18f, 0.32f, 0.62f), "visitor_c"),
            new Club("anime", false, Weekday.Friday, new Color(0.95f, 0.55f, 0.70f), "visitor_d"),
            new Club("skate", false, Weekday.Saturday, new Color(0.20f, 0.65f, 0.75f), "campus"),
        };

        public Club Find(string id)
        {
            if (clubs == null) return null;
            foreach (var c in clubs) if (c != null && c.id == id) return c;
            return null;
        }

        [Serializable]
        public sealed class Club
        {
            public string id;
            [Tooltip("Music / dubbing: joining here joins the club stage (no weekly invites; perform at the stage).")]
            public bool stageClub;
            public Weekday activityDay;
            public Color color = Color.white;
            [Tooltip("Character preset of the recruiter at the booth (OutfitCatalog).")]
            public string recruiterPreset = "campus";

            public Club() { }
            public Club(string id, bool stage, Weekday day, Color color, string preset)
            { this.id = id; stageClub = stage; activityDay = day; this.color = color; recruiterPreset = preset; }
        }
    }
}
