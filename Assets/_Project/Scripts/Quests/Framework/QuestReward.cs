using System;
using UnityEngine;

namespace CampusRx.Quests
{
    /// <summary>What finishing a quest gives (applied through GameSession.ModifyStats).</summary>
    [Serializable]
    public sealed class QuestReward
    {
        public int credits;
        public int money;
        public float mood;
        public float energy;
        [Tooltip("人情值")] public int favor;
    }
}
