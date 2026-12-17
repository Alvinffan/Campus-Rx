using System;
using CampusRx.Core;
using UnityEngine;

namespace CampusRx.Interactions
{
    /// <summary>A canteen opening window (breakfast / lunch / dinner) and what a meal costs and gives.</summary>
    [Serializable]
    public sealed class MealWindow
    {
        [Tooltip("Localization key for the meal name, e.g. meal.lunch.")]
        public string nameKey;
        [Tooltip("Counter opens at this time (inclusive).")]
        public ClockTime open;
        [Tooltip("Counter closes at this time (exclusive).")]
        public ClockTime close;
        [Tooltip("Price in yuan.")]
        [Min(0)] public int price;
        [Tooltip("Energy restored by the meal.")]
        [Min(0f)] public float energy;
        [Tooltip("Mood gained from the meal.")]
        public float mood;

        public MealWindow(string nameKey, ClockTime open, ClockTime close, int price, float energy, float mood)
        {
            this.nameKey = nameKey;
            this.open = open;
            this.close = close;
            this.price = price;
            this.energy = energy;
            this.mood = mood;
        }

        public bool IsOpenAt(int minuteOfDay) => minuteOfDay >= open.Minutes && minuteOfDay < close.Minutes;
    }
}
