using CampusRx.Core;
using CampusRx.Interactions;
using CampusRx.Phone;
using CampusRx.Quests;
using UnityEngine;

namespace CampusRx.Events
{
    /// <summary>
    /// 通宵复习 at your own dorm desk: late at night (<see cref="MidtermWeekConfig.allNighterFromHour"/> until
    /// <see cref="MidtermWeekConfig.allNighterUntilHour"/>) E crams until dawn behind the blackout — counts as several
    /// library study sessions (周测 hints, 期末 revision, thesis progress), costs a lot of energy and some mood, and a
    /// roommate grumbles about the desk lamp in the dorm chat. Once a night.
    /// </summary>
    public sealed class AllNighterDesk : ScriptedInteractable
    {
        [SerializeField] MidtermWeek midterm;
        [SerializeField] PhoneService phone;

        int lastNight = -1;

        public int Nights { get; private set; }
        MidtermWeekConfig C => midterm != null ? midterm.Config : null;

        public override string PromptKey => "midterm.allnighter";

        /// <summary>Night index: the evening's day (after midnight counts as the previous day's night).</summary>
        static int NightOf(GameTime t, int untilHour) => t.Hour < 12 ? t.Day - 1 : t.Day;

        public bool IsNightNow(GameSession s)
        {
            var c = C;
            if (c == null || s == null || s.Clock == null) return false;
            int h = s.Clock.Now.Hour;
            return h >= c.allNighterFromHour || h < c.allNighterUntilHour;
        }

        public override bool IsAvailable(GameSession s) => IsNightNow(s);

        public override void Interact(GameSession s)
        {
            var c = C;
            if (c == null || !CanStart(s) || !IsNightNow(s)) return;
            if (lastNight == NightOf(s.Clock.Now, c.allNighterUntilHour)) { s.Toast("midterm.allnighter_again"); return; }
            if (s.Stats.energy < c.allNighterMinEnergy) { s.Toast("midterm.allnighter_tired"); return; }
            RunScripted(s);
        }

        protected override void ApplyScripted(GameSession s)
        {
            var c = C;
            var now = s.Clock.Now;
            lastNight = NightOf(now, c.allNighterUntilHour);
            var end = new GameTime(lastNight + 1, c.allNighterEndsAt.Minutes);
            if (end > now) JumpClockWithoutDrain(s, end);
            s.ModifyStats(energy: c.allNighterEnergy, mood: c.allNighterMood);
            for (int i = 0; i < c.allNighterStudySessions; i++) QuestEvents.Raise("library.study");
            QuestEvents.Raise("midterm.allnighter");
            Nights++;
            QueueToast(midterm.IsMidtermNow ? "midterm.allnighter_done_week" : "midterm.allnighter_done", c.allNighterStudySessions);
            if (phone != null) phone.Post(PhoneThreads.Dorm, "phone.sender.roommate1", "midterm.allnighter_roommate");
        }

#if UNITY_EDITOR
        public void Configure(MidtermWeek service, PhoneService phoneService) { midterm = service; phone = phoneService; }
        public void DebugReset() { lastNight = -1; }
#endif
    }
}
