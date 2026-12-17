using CampusRx.Core;
using UnityEngine;

namespace CampusRx.Interactions
{
    /// <summary>A canteen serving counter (打饭窗口): open at meal times, costs money, restores energy and mood.</summary>
    public sealed class CanteenCounter : ScriptedInteractable
    {
        MealWindow pendingMeal;

        public override string PromptKey => "interact.eat";

        public override void Interact(GameSession session)
        {
            if (!CanStart(session))
                return;
            var meals = Balance.meals;
            if (meals == null || meals.Length == 0)
            {
                Debug.LogError($"[Campus Rx] CanteenCounter '{name}': InteractionBalance has no meal windows.", this);
                return;
            }

            var now = session.Clock.Now;
            var meal = FindOpen(meals, now.MinuteOfDay);
            if (meal == null)
            {
                ToastClosed(session, meals, now.MinuteOfDay);
                return;
            }
            if (session.Stats.money < meal.price)
            {
                session.Toast("toast.canteen_no_money", meal.price, session.Stats.money);
                return;
            }
            pendingMeal = meal;
            RunScripted(session);
        }

        static MealWindow FindOpen(MealWindow[] meals, int minuteOfDay)
        {
            foreach (var m in meals)
                if (m != null && m.IsOpenAt(minuteOfDay))
                    return m;
            return null;
        }

        static void ToastClosed(GameSession session, MealWindow[] meals, int minuteOfDay)
        {
            // Next window opening later today, else the earliest one tomorrow.
            MealWindow laterToday = null, earliest = null;
            foreach (var m in meals)
            {
                if (m == null)
                    continue;
                if (earliest == null || m.open.Minutes < earliest.open.Minutes)
                    earliest = m;
                if (m.open.Minutes > minuteOfDay && (laterToday == null || m.open.Minutes < laterToday.open.Minutes))
                    laterToday = m;
            }
            var next = laterToday ?? earliest;
            if (next == null)
                session.Toast("toast.canteen_closed");
            else
                session.Toast(laterToday != null ? "toast.canteen_closed_next" : "toast.canteen_closed_tomorrow",
                    Loc.Get(next.nameKey), next.open.hour, next.open.minute);
        }

        protected override void ApplyScripted(GameSession session)
        {
            var meal = pendingMeal;
            pendingMeal = null;
            if (meal == null)
                return;
            // Re-check money: something may have changed during the fade.
            if (session.Stats.money < meal.price)
            {
                QueueToast("toast.canteen_no_money", meal.price, session.Stats.money);
                return;
            }
            JumpClockWithoutDrain(session, session.Clock.Now.AddMinutes(Balance.mealMinutes));
            session.ModifyStats(money: -meal.price, energy: meal.energy, mood: meal.mood);
            QueueToast("toast.ate", Loc.Get(meal.nameKey), meal.price);
        }
    }
}
