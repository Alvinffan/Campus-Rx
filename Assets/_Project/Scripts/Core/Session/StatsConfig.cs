using UnityEngine;

namespace CampusRx.Core
{
    [CreateAssetMenu(fileName = "StatsConfig", menuName = "Campus Rx/Stats Config")]
    public sealed class StatsConfig : ScriptableObject
    {
        [Header("New game")]
        [Min(0)] public int startCredits = 0;
        [Min(0f)] public float startEnergy = 80f;
        [Min(0f)] public float startMood = 70f;
        [Min(0)] public int startMoney = 200;
        [Min(0)] public int startFavor = 50;

        [Header("Limits")]
        [Min(1f)] public float maxEnergy = 100f;
        [Min(1f)] public float maxMood = 100f;
        [Min(1)] public int maxFavor = 100;

        [Header("Over time")]
        [Tooltip("Energy lost per in-game hour while awake (also applied across time jumps).")]
        [Min(0f)] public float energyDrainPerHour = 3f;
        [Tooltip("Below this energy the player is warned to eat or sleep.")]
        [Min(0f)] public float lowEnergyWarning = 20f;

        public PlayerStats CreateStartingStats() => new PlayerStats
        {
            credits = startCredits,
            energy = startEnergy,
            mood = startMood,
            money = startMoney,
            favor = startFavor,
        };
    }
}
