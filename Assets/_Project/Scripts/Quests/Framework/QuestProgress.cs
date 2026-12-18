using System;

namespace CampusRx.Quests
{
    /// <summary>Runtime + saved state of one quest.</summary>
    [Serializable]
    public sealed class QuestProgress
    {
        public string id;
        public QuestStatus status;
        public int step;
        public int count;
    }
}
