using UnityEngine;

namespace CampusRx.MiniGames
{
    /// <summary>
    /// One mini-game: its id and the scene that contains its <see cref="MiniGameController"/>.
    /// The scene must be in Build Settings (the mini-game's editor builder adds it).
    /// </summary>
    [CreateAssetMenu(fileName = "MiniGameDefinition", menuName = "Campus Rx/Mini Games/Mini Game Definition")]
    public sealed class MiniGameDefinition : ScriptableObject
    {
        [Tooltip("Stable id, e.g. class_quiz.")]
        public string id;
        [Tooltip("Localization key of the mini-game's display name.")]
        public string nameKey;
        [Tooltip("Project path of the scene, e.g. Assets/_Project/Scenes/MiniGames/ClassQuiz.unity.")]
        public string scenePath;
    }
}
