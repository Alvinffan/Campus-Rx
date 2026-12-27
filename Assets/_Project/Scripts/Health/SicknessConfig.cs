using System;
using CampusRx.Core;
using UnityEngine;

namespace CampusRx.Health
{
    /// <summary>One bill line at the campus clinic (name key in health.csv, price in yuan).</summary>
    [Serializable]
    public sealed class ClinicBillItem
    {
        public string nameKey;
        [Min(0f)] public float price;
        public ClinicBillItem(string nameKey, float price) { this.nameKey = nameKey; this.price = price; }
    }

    /// <summary>An illness: what it costs you every game hour, what it turns into if ignored, and what the clinic bills.</summary>
    [Serializable]
    public sealed class Illness
    {
        public string id;
        [Tooltip("Shown in the HUD and the bill: health.illness.<id>.")]
        public string nameKey;
        [Tooltip("Per game hour while ill (negative = drain).")]
        public float energyPerHour = -1.5f, moodPerHour = -0.8f;
        public bool noSprint = true;
        [Tooltip("Id of the illness this becomes when not treated (empty = none).")]
        public string worsensTo;
        [Min(1)] public int worsenAfterDays = 2;
        [Tooltip("Gets better on its own after this many days (0 = only the clinic helps).")]
        [Min(0)] public int selfHealDays = 0;
        [Tooltip("The doctor's advice: health.doctor.<id>.")]
        public string doctorKey;
        [Tooltip("病假条: days of sick leave the doctor writes (from the visit day; 0 = none).")]
        [Min(0)] public int sickLeaveDays = 1;
        public ClinicBillItem[] bill = new ClinicBillItem[0];
    }

    /// <summary>
    /// 生病 + 校医院: what makes you ill, how illnesses hurt and worsen, the clinic's hours and how the bill is paid
    /// (医保统筹 + 学校补助, you pay the rest). Data/Health/SicknessConfig.asset; strings health.csv.
    /// </summary>
    [CreateAssetMenu(menuName = "Campus Rx/Health/Sickness Config", fileName = "SicknessConfig")]
    public sealed class SicknessConfig : ScriptableObject
    {
        public Illness[] illnesses = new Illness[0];

        [Header("Getting ill")]
        [Tooltip("Game minutes outdoors in the rain without an umbrella before a chance of a cold.")]
        [Min(1)] public int soakedMinutes = 40;
        [Range(0f, 1f)] public float soakedColdChance = 0.6f;
        [Tooltip("Chance of a cold after an all-nighter (world event midterm.allnighter).")]
        [Range(0f, 1f)] public float allNighterColdChance = 0.35f;
        [Tooltip("Energy at or below this for lowEnergyMinutes → chance of a cold.")]
        public float lowEnergy = 15f;
        [Min(1)] public int lowEnergyMinutes = 180;
        [Range(0f, 1f)] public float lowEnergyColdChance = 0.4f;
        [Tooltip("Daily chance of catching the flu going round (checked each morning).")]
        [Range(0f, 1f)] public float dailyFluChance = 0.015f;
        [Tooltip("Chance of a stomach bug after 黑暗料理 (world event canteen.dark).")]
        [Range(0f, 1f)] public float darkFoodStomachChance = 0.5f;
        [Tooltip("No new illness for this many days after getting better.")]
        [Min(0)] public int immuneDays = 3;
        [Tooltip("Days at the start of a new game when you can't get ill (the first week is busy enough).")]
        [Min(0)] public int graceDays = 2;

        [Header("Clinic (校医院)")]
        public ClockTime open = new ClockTime(8, 0);
        public ClockTime close = new ClockTime(17, 30);
        [Min(0f)] public float registrationFee = 10f;
        [Tooltip("挂号费 outside opening hours (急诊).")]
        [Min(0f)] public float emergencyFee = 25f;
        [Min(1)] public int visitMinutes = 50;
        [Tooltip("Share of the bill paid by student medical insurance (医保统筹).")]
        [Range(0f, 1f)] public float insuranceRate = 0.9f;
        [Tooltip("Share of what is left that the school's student medical subsidy (学校补助) covers.")]
        [Range(0f, 1f)] public float subsidyRate = 0.55f;
        [Tooltip("Mood after being seen (relief).")]
        public float moodAfterVisit = 4f;

        public Illness Find(string id) => Array.Find(illnesses, i => i.id == id);
        public bool IsOpenAt(int minuteOfDay) => minuteOfDay >= open.Minutes && minuteOfDay < close.Minutes;
    }
}
