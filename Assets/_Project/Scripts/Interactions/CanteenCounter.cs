using System.Collections.Generic;
using CampusRx.Core;
using UnityEngine;

namespace CampusRx.Interactions
{
    /// <summary>
    /// A canteen serving counter (打饭窗口): open at meal times. With a <see cref="CanteenMenu"/> and a menu view it
    /// shows that canteen's dishes for the current meal (each with its own price, energy and mood; a secret menu after
    /// enough visits; now and then a 黑暗料理 surprise). Without them it serves the plain meal from InteractionBalance.
    /// </summary>
    public sealed class CanteenCounter : ScriptedInteractable
    {
        [Tooltip("Place id of this canteen (canteen_1, canteen_2) for per-canteen dishes.")]
        [SerializeField] string canteenId;
        [SerializeField] CanteenMenu menu;
        [SerializeField] CampusRx.UI.CanteenMenuView menuView;
        [SerializeField] SaveService save;
        [Tooltip("The line in front of this window (食堂排队); optional.")]
        [SerializeField] CanteenQueue queue;

        /// <summary>Meals eaten per canteen id (saved in SaveData.canteenMeals) — unlocks secret menus.</summary>
        static readonly Dictionary<string, int> MealsEaten = new Dictionary<string, int>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => MealsEaten.Clear();

        MealWindow pendingMeal;
        Dish pendingDish;

        public string CanteenId => canteenId;
        public CanteenQueue Queue => queue;

        /// <summary>True if a meal window is open at this minute of the day.</summary>
        public bool IsOpenAt(int minuteOfDay) => Balance != null && Balance.meals != null && FindOpen(Balance.meals, minuteOfDay) != null;
        public static int MealsAt(string id) => id != null && MealsEaten.TryGetValue(id, out var n) ? n : 0;

        protected override void OnEnable()
        {
            base.OnEnable();
            if (save == null) return;
            save.Saving += OnSaving;
            save.Loaded += OnLoaded;
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            if (save == null) return;
            save.Saving -= OnSaving;
            save.Loaded -= OnLoaded;
        }

        void OnSaving(SaveData data)
        {
            data.canteenMeals.Clear();
            foreach (var kv in MealsEaten)
                data.canteenMeals.Add(kv.Key + "=" + kv.Value);
        }

        void OnLoaded(SaveData data)
        {
            MealsEaten.Clear();
            if (data.canteenMeals == null) return;
            foreach (var entry in data.canteenMeals)
            {
                int eq = entry.IndexOf('=');
                if (eq > 0 && int.TryParse(entry.Substring(eq + 1), out int n))
                    MealsEaten[entry.Substring(0, eq)] = n;
            }
        }

        /// <summary>Dishes this counter serves for <paramref name="meal"/> right now (secret ones only once unlocked).</summary>
        public List<Dish> DishesFor(MealWindow meal)
        {
            var list = new List<Dish>();
            if (menu == null || menu.dishes == null || meal == null) return list;
            bool unlocked = MealsAt(canteenId) >= menu.hiddenUnlockMeals;
            foreach (var d in menu.dishes)
                if (menu.Serves(d, meal.nameKey, canteenId) && (!d.hidden || unlocked))
                    list.Add(d);
            return list;
        }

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
            if (queue != null && queue.BlocksCounter(session))
                return;
            var dishes = menuView != null ? DishesFor(meal) : null;
            if (dishes != null && dishes.Count > 0)
            {
                menuView.Open(meal.nameKey, dishes, dish =>
                {
                    if (dish == null) return;
                    pendingMeal = meal;
                    pendingDish = dish;
                    RunScripted(session);
                });
                return;
            }
            if (session.Stats.money < meal.price)
            {
                session.Toast("toast.canteen_no_money", meal.price, session.Stats.money);
                return;
            }
            pendingMeal = meal;
            pendingDish = null;
            RunScripted(session);
        }

        void ServeDish(GameSession session, Dish dish)
        {
            if (session.Stats.money < dish.price)
            {
                QueueToast("toast.canteen_no_money", dish.price, session.Stats.money);
                return;
            }
            JumpClockWithoutDrain(session, session.Clock.Now.AddMinutes(Balance.mealMinutes));
            if (!string.IsNullOrEmpty(canteenId))
                MealsEaten[canteenId] = MealsAt(canteenId) + 1;
            bool dark = menu.darkDishKeys != null && menu.darkDishKeys.Length > 0 && Random.value < menu.darkChance;
            if (dark)
            {
                string darkName = Loc.Get(menu.darkDishKeys[Random.Range(0, menu.darkDishKeys.Length)]);
                session.ModifyStats(money: -dish.price, energy: dish.energy * menu.darkEnergyFactor, mood: menu.darkMood);
                QueueToast("canteen.dark", Loc.Get(dish.nameKey), darkName);
                CampusRx.Quests.QuestEvents.Raise("canteen.dark");
            }
            else
            {
                bool justUnlocked = menu.hiddenUnlockMeals > 0 && MealsAt(canteenId) == menu.hiddenUnlockMeals && HasHidden();
                float roll = Random.value;
                int variant = Random.Range(0, Mathf.Max(1, menu.textVariants));
                if (!justUnlocked && roll < menu.shakeChance)
                {
                    session.ModifyStats(money: -dish.price, energy: dish.energy, mood: dish.mood + menu.shakeMood);
                    QueueToast("canteen.shake." + variant, Loc.Get(dish.nameKey), dish.price);
                    CampusRx.Quests.QuestEvents.Raise("canteen.shake");
                }
                else if (!justUnlocked && roll < menu.shakeChance + menu.extraChance)
                {
                    session.ModifyStats(money: -dish.price, energy: dish.energy + menu.extraEnergy, mood: dish.mood + menu.extraMood);
                    QueueToast("canteen.extra." + variant, Loc.Get(dish.nameKey), dish.price);
                    CampusRx.Quests.QuestEvents.Raise("canteen.extra");
                }
                else
                {
                    session.ModifyStats(money: -dish.price, energy: dish.energy, mood: dish.mood);
                    QueueToast(justUnlocked ? "canteen.ate_unlocked" : "toast.ate", Loc.Get(dish.nameKey), dish.price);
                }
            }
            CampusRx.Quests.QuestEvents.Raise("canteen.eat");
        }

        bool HasHidden()
        {
            foreach (var d in menu.dishes)
                if (d != null && d.hidden && (d.canteens == null || d.canteens.Length == 0 || System.Array.IndexOf(d.canteens, canteenId) >= 0))
                    return true;
            return false;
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
            var dish = pendingDish;
            pendingMeal = null;
            pendingDish = null;
            if (meal == null)
                return;
            if (dish != null)
            {
                ServeDish(session, dish);
                return;
            }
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

#if UNITY_EDITOR
        public void Configure(string id, CanteenMenu dishes, CampusRx.UI.CanteenMenuView view, SaveService saveService)
        {
            canteenId = id; menu = dishes; menuView = view; save = saveService;
        }

        public void SetQueue(CanteenQueue line) => queue = line;

        /// <summary>Playtest hook: pretend this many meals were eaten here.</summary>
        public static void DebugSetMeals(string id, int n) => MealsEaten[id] = n;
#endif
    }
}
