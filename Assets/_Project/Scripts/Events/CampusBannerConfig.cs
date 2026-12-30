using UnityEngine;

namespace CampusRx.Events
{
    /// <summary>When a campus banner (红色横幅) is up.</summary>
    public enum BannerWhen
    {
        FreshersWeek,       // week 1 of an autumn semester
        SportsWeek,         // the sports-meet week (SportsMeetConfig)
        FinalWeek,          // the last week of a semester with a final exam
        GraduationSemester, // the last semester
        Always,
    }

    /// <summary>Red cloth banners strung across the door paths, shown by the school calendar.</summary>
    [CreateAssetMenu(menuName = "Campus Rx/Events/Campus Banner Config", fileName = "CampusBannerConfig")]
    public sealed class CampusBannerConfig : ScriptableObject
    {
        [System.Serializable]
        public sealed class Entry
        {
            public string id;
            [Tooltip("Localization key of the slogan (banners.csv).")]
            public string textKey;
            public BannerWhen when;
            [Tooltip("CampusPlace ids: one banner across each place's door path. When two entries share a place, the first one that applies is shown.")]
            public string[] placeIds;
        }

        public Entry[] entries =
        {
            new Entry { id = "freshers", textKey = "banner.freshers", when = BannerWhen.FreshersWeek, placeIds = new[] { "gate", "dorm_a", "canteen_2" } },
            new Entry { id = "sports", textKey = "banner.sports", when = BannerWhen.SportsWeek, placeIds = new[] { "canteen_2", "teaching" } },
            new Entry { id = "exam", textKey = "banner.exam", when = BannerWhen.FinalWeek, placeIds = new[] { "teaching", "library", "canteen_2" } },
            new Entry { id = "grad", textKey = "banner.grad", when = BannerWhen.GraduationSemester, placeIds = new[] { "gate", "library", "teaching" } },
        };

        [Header("Look (used when the campus is generated)")]
        [Tooltip("Distance from the door along its path, banner width and height (m), bottom edge height.")]
        public float distanceFromDoor = 8f;
        public float width = 9.5f;
        public float height = 0.95f;
        public float bottom = 2.7f;
        public float letterHeight = 0.5f;
        public Color cloth = new Color(0.72f, 0.08f, 0.08f);
        public Color text = new Color(1f, 0.87f, 0.38f);
    }
}
