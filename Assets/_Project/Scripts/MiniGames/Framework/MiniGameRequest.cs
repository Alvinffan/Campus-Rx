using System;

namespace CampusRx.MiniGames
{
    /// <summary>What the caller asks a mini-game to play. Passed to <see cref="MiniGameController.Begin"/>.</summary>
    [Serializable]
    public sealed class MiniGameRequest
    {
        /// <summary>Id of the <see cref="MiniGameDefinition"/> being played, e.g. class_quiz.</summary>
        public string gameId;
        /// <summary>Course the game is about (ClassSession.courseId), or empty.</summary>
        public string courseId;
        /// <summary>Localization key of the course name, for titles. Optional.</summary>
        public string courseNameKey;
        /// <summary>Game-specific difficulty; 1 = easiest. Values above a game's maximum mean "anything".</summary>
        public int difficulty = 1;
        /// <summary>Random seed so a run can be reproduced.</summary>
        public int seed;
        /// <summary>True when the mini-game scene was opened on its own in the editor (no runner, no campus).</summary>
        public bool standalone;
        /// <summary>Game-specific variant, e.g. "exam" for the class quiz's weekly test. Empty = normal.</summary>
        public string mode;
        /// <summary>Overrides the game's question / round count when above 0.</summary>
        public int questionCount;
        /// <summary>Game-specific help, e.g. questions with one wrong option crossed out.</summary>
        public int hints;

        public MiniGameRequest() { }

        public MiniGameRequest(string gameId, string courseId, string courseNameKey, int difficulty, int seed)
        {
            this.gameId = gameId;
            this.courseId = courseId;
            this.courseNameKey = courseNameKey;
            this.difficulty = difficulty;
            this.seed = seed;
        }
    }
}
