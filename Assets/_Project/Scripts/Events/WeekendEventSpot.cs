using CampusRx.Core;
using CampusRx.Interactions;
using UnityEngine;

namespace CampusRx.Events
{
    /// <summary>
    /// The place of one weekend activity: its props (screen and stools, market stalls) only stand there while it is on,
    /// and E joins it — time passes behind the blackout, mood up, a world event; the market draws a random find.
    /// Once per day.
    /// </summary>
    public sealed class WeekendEventSpot : ScriptedInteractable
    {
        [SerializeField] WeekendEvents events;
        [SerializeField] string eventId;
        [Tooltip("Shown only while the activity is on.")]
        [SerializeField] GameObject props;
        [SerializeField] GameSession sessionRef;

        int doneDay = -1;
        bool propsShown = true;

        public string EventId => eventId;
        public MarketFind LastFind { get; private set; }
        WeekendEvent Def => events != null && events.Config != null ? events.Config.Find(eventId) : null;

        public override string PromptKey => Def != null ? Def.nameKey : "weekend.join";

        public bool IsOn(GameSession session) => session != null && session.Clock != null && WeekendEventsConfig.IsOn(Def, session.Clock.Now);

        public override bool IsAvailable(GameSession session) => IsOn(session);

        void Update()
        {
            bool on = IsOn(sessionRef);
            if (props != null && on != propsShown) { props.SetActive(on); propsShown = on; }
        }

        public override void Interact(GameSession session)
        {
            var def = Def;
            if (def == null || !CanStart(session) || !IsOn(session)) return;
            if (doneDay == session.Clock.Now.Day) { session.Toast("weekend.done_today", Loc.Get(def.nameKey)); return; }
            if (session.Stats.money < def.moneyCost) { session.Toast("weekend.no_money", def.moneyCost); return; }
            RunScripted(session);
        }

        protected override void ApplyScripted(GameSession session)
        {
            var def = Def;
            var now = session.Clock.Now;
            doneDay = now.Day;
            JumpClockWithoutDrain(session, now.AddMinutes(def.minutes));
            float mood = def.mood;
            int money = -def.moneyCost;
            LastFind = def.marketFinds ? DrawFind() : null;
            if (LastFind != null)
            {
                mood += LastFind.mood;
                money += LastFind.money;
                if (LastFind.testHints > 0 && events.WeeklyTest != null) events.WeeklyTest.AddBonusHints(LastFind.testHints);
                QueueToast(def.doneKey, Loc.Get(LastFind.textKey), def.moneyCost);
            }
            else QueueToast(def.doneKey, def.minutes);
            session.ModifyStats(money: money, mood: mood, energy: def.energy);
            if (!string.IsNullOrEmpty(def.eventId)) CampusRx.Quests.QuestEvents.Raise(def.eventId);
        }

        MarketFind DrawFind()
        {
            var finds = events.Config.finds;
            float total = 0f;
            foreach (var f in finds) if (f != null) total += f.weight;
            float r = Random.value * total;
            foreach (var f in finds)
            {
                if (f == null) continue;
                r -= f.weight;
                if (r <= 0f) return f;
            }
            return finds.Length > 0 ? finds[finds.Length - 1] : null;
        }

#if UNITY_EDITOR
        public void Configure(WeekendEvents service, string id, GameObject eventProps, GameSession session)
        { events = service; eventId = id; props = eventProps; sessionRef = session; }
        public void DebugResetDay() => doneDay = -1;
#endif
    }
}
