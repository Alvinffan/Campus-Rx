using CampusRx.Core;
using CampusRx.Exams;
using UnityEngine;

namespace CampusRx.Events
{
    /// <summary>
    /// Shows the campus banners (CampusBannerConfig) by the calendar: freshers' week, the sports-meet week,
    /// the final-exam week and the graduation semester. Banners are built inactive by CampusBannerSetup.
    /// </summary>
    public sealed class CampusBanners : MonoBehaviour
    {
        [System.Serializable]
        public sealed class Banner
        {
            public GameObject root;
            public BannerWhen when;
            public string placeId;
        }

        [SerializeField] GameSession session;
        [SerializeField] FinalExamService exam;
        [SerializeField] SportsMeetConfig sports;
        [SerializeField] GraduationConfig graduation;
        [SerializeField] Banner[] banners = new Banner[0];

        float nextCheck;
        bool[] shown;

        public int ActiveCount { get; private set; }

        public bool IsShown(string placeId, BannerWhen when)
        {
            for (int i = 0; i < banners.Length; i++)
                if (banners[i].placeId == placeId && banners[i].when == when && banners[i].root != null) return banners[i].root.activeSelf;
            return false;
        }

        public void Configure(GameSession s, FinalExamService e, SportsMeetConfig sp, GraduationConfig g, Banner[] list)
        { session = s; exam = e; sports = sp; graduation = g; banners = list; }

        void Update()
        {
            if (session == null || session.Clock == null || Time.unscaledTime < nextCheck) return;
            nextCheck = Time.unscaledTime + 1f;
            Refresh();
        }

        /// <summary>Re-evaluates now (tests call it after moving the clock).</summary>
        public void Refresh()
        {
            if (session == null || session.Clock == null) return;
            if (shown == null || shown.Length != banners.Length) shown = new bool[banners.Length];
            int active = 0;
            for (int i = 0; i < banners.Length; i++)
            {
                var b = banners[i];
                bool on = b.root != null && Applies(b.when);
                // One banner per place: the first entry that applies wins.
                for (int j = 0; j < i && on; j++)
                    if (banners[j].placeId == b.placeId && shown[j]) on = false;
                shown[i] = on;
                if (b.root != null && b.root.activeSelf != on) b.root.SetActive(on);
                if (on) active++;
            }
            ActiveCount = active;
        }

        bool Applies(BannerWhen when)
        {
            int semester = exam != null ? exam.Semester : 1;
            int start = exam != null ? exam.SemesterStartWeek : 1;
            int week = session.Clock.Now.Day / 7 - start + 2;
            int last = graduation != null ? graduation.semestersToGraduate : 8;
            switch (when)
            {
                case BannerWhen.FreshersWeek: return week == 1 && semester % 2 == 1;
                case BannerWhen.SportsWeek: return sports != null && semester % 2 == sports.semesterParity && week == sports.weekOfSemester;
                case BannerWhen.FinalWeek: return exam != null && semester < last && week == exam.Config.semesterWeeks;
                case BannerWhen.GraduationSemester: return semester == last;
                default: return true;
            }
        }
    }
}
