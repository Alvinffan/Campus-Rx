using System;

namespace CampusRx.MiniGames
{
    /// <summary>
    /// What a mini-game hands back. The <see cref="MiniGameRunner"/> applies the stat deltas to the session;
    /// the caller decides how to show <see cref="summaryKey"/> (usually a toast).
    /// </summary>
    [Serializable]
    public sealed class MiniGameResult
    {
        public MiniGameOutcome outcome = MiniGameOutcome.Aborted;
        public int score;
        public int maxScore;
        public int creditsDelta;
        public float moodDelta;
        public float energyDelta;
        /// <summary>Localization key of a one-line summary (e.g. for a toast), or empty for none.</summary>
        public string summaryKey;
        public object[] summaryArgs = Array.Empty<object>();
        /// <summary>Game-specific outcome detail for the caller, e.g. "caught" when the final exam caught a cheat sheet.</summary>
        public string tag;

        public bool Completed => outcome == MiniGameOutcome.Completed;
        public bool HasSummary => !string.IsNullOrEmpty(summaryKey);

        /// <summary>A result with no rewards (load failure, quit, interruption).</summary>
        public static MiniGameResult Aborted() => new MiniGameResult { outcome = MiniGameOutcome.Aborted };
    }
}
