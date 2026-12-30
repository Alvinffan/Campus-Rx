using System;
using UnityEngine;

namespace CampusRx.Interactions
{
    /// <summary>One dish on a canteen menu. Text is localization keys (canteen.csv).</summary>
    [Serializable]
    public sealed class Dish
    {
        public string nameKey;
        [Tooltip("One-line description / joke under the name.")]
        public string noteKey;
        [Min(0)] public int price;
        [Min(0f)] public float energy;
        public float mood;
        [Tooltip("Meal windows serving it (MealWindow.nameKey: meal.breakfast / meal.lunch / meal.dinner).")]
        public string[] meals = { "meal.lunch", "meal.dinner" };
        [Tooltip("Canteen place ids serving it; empty = every canteen.")]
        public string[] canteens = Array.Empty<string>();
        [Tooltip("Secret menu: only after hiddenUnlockMeals meals at that canteen.")]
        public bool hidden;
    }

    /// <summary>
    /// What the canteens serve (Data/Interactions/CanteenMenu.asset): dishes per canteen and meal, the 二食堂 secret
    /// menu and the odd "黑暗料理" surprise. Used by <see cref="CanteenCounter"/>.
    /// </summary>
    [CreateAssetMenu(fileName = "CanteenMenu", menuName = "Campus Rx/Canteen Menu")]
    public sealed class CanteenMenu : ScriptableObject
    {
        public Dish[] dishes = Array.Empty<Dish>();

        [Header("Secret menu")]
        [Tooltip("Meals eaten at a canteen before its hidden dishes appear.")]
        [Min(0)] public int hiddenUnlockMeals = 5;

        [Header("黑暗料理 (random experimental dish)")]
        [Range(0f, 1f)] public float darkChance = 0.06f;
        [Tooltip("Names of the experimental dishes (one picked at random).")]
        public string[] darkDishKeys = Array.Empty<string>();
        [Tooltip("Mood change when it happens (replaces the dish's mood).")]
        public float darkMood = -6f;
        [Tooltip("Energy is multiplied by this (you still ate something).")]
        [Range(0f, 1f)] public float darkEnergyFactor = 0.6f;

        [Header("阿姨手抖 / 多给一勺 (just for fun)")]
        [Tooltip("Chance the serving auntie's hand shakes and half the meat falls back (mood change below).")]
        [Range(0f, 1f)] public float shakeChance = 0.12f;
        public float shakeMood = -1f;
        [Tooltip("Chance she gives you an extra scoop.")]
        [Range(0f, 1f)] public float extraChance = 0.06f;
        public float extraMood = 2f;
        public float extraEnergy = 5f;
        [Tooltip("Text variants: canteen.shake.0.. / canteen.extra.0.. ({0} = dish).")]
        [Min(1)] public int textVariants = 3;

        [Header("Menu look")]
        public Vector2 panelSize = new Vector2(720f, 700f);
        [Min(8)] public int titleFontSize = 36;
        [Min(8)] public int rowFontSize = 28;
        [Min(8)] public int noteFontSize = 20;
        [Min(10f)] public float rowHeight = 72f;
        public Color panelColor = new Color(0.97f, 0.95f, 0.90f, 0.97f);
        public Color headerColor = new Color(0.18f, 0.48f, 0.36f, 1f);
        public Color textColor = new Color(0.15f, 0.14f, 0.12f, 1f);
        public Color mutedColor = new Color(0.50f, 0.48f, 0.44f, 1f);
        public Color priceColor = new Color(0.80f, 0.30f, 0.18f, 1f);
        public Color selectedColor = new Color(1f, 0.85f, 0.45f, 0.55f);

        public bool Serves(Dish d, string mealKey, string canteenId)
        {
            if (d == null || d.meals == null || Array.IndexOf(d.meals, mealKey) < 0) return false;
            return d.canteens == null || d.canteens.Length == 0 || Array.IndexOf(d.canteens, canteenId) >= 0;
        }
    }
}
