namespace CampusRx.MiniGames
{
    /// <summary>How a mini-game ended.</summary>
    public enum MiniGameOutcome
    {
        /// <summary>Played to the end; the result's rewards apply.</summary>
        Completed,
        /// <summary>Quit, failed to load or interrupted; rewards are normally zero.</summary>
        Aborted,
    }
}
