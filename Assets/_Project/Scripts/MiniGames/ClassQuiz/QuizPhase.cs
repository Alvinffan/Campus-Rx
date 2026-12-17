namespace CampusRx.MiniGames.ClassQuiz
{
    /// <summary>Where the class quiz currently is.</summary>
    public enum QuizPhase
    {
        Idle,
        /// <summary>The teacher picks on you.</summary>
        Intro,
        /// <summary>A question is shown and the timer runs.</summary>
        Question,
        /// <summary>Right / wrong plus the explanation.</summary>
        Feedback,
        /// <summary>Score and rewards.</summary>
        Summary,
    }
}
