using System;
using UnityEngine;

namespace CampusRx.Core
{
    /// <summary>The player's numbers (DESIGN.md: 属性). Serialised into save files as-is.</summary>
    [Serializable]
    public sealed class PlayerStats
    {
        public int credits;
        public float energy;
        public float mood;
        public int money;
        [Tooltip("人情值: goodwill with your roommates (spent on 代答到 and favours).")]
        public int favor = 50;

        public PlayerStats Clone() => (PlayerStats)MemberwiseClone();
    }
}
