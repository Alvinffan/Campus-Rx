namespace CampusRx.Quests
{
    /// <summary>How a quest step is completed.</summary>
    public enum QuestStepKind
    {
        /// <summary>Go to a campus place and use the quest marker there (E).</summary>
        InteractAtPlace = 0,
        /// <summary>Something happens in the world <see cref="QuestStep.count"/> times (see <see cref="QuestEvents"/>).</summary>
        Event = 1,
    }
}
