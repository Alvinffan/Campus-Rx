using UnityEngine;

namespace CampusRx.Tutorial
{
    /// <summary>Tuning for the first-day tutorial (<see cref="TutorialGuide"/>).</summary>
    [CreateAssetMenu(menuName = "Campus Rx/Tutorial Config", fileName = "TutorialConfig")]
    public sealed class TutorialConfig : ScriptableObject
    {
        [Tooltip("Turn the tutorial off entirely.")]
        public bool enabled = true;
        [Tooltip("Metres the player must walk to finish the Move step.")]
        [Min(0.5f)] public float moveDistance = 4f;
        [Tooltip("Seconds to wait after a step before showing the next hint.")]
        [Min(0f)] public float stepDelay = 0.8f;
        [Tooltip("Seconds the final 'done' hint stays up.")]
        [Min(0.5f)] public float doneSeconds = 6f;

        [Header("Hint panel")]
        [Tooltip("Screen anchor of the panel (0,1 = top left, under the stats; toasts use the top centre).")]
        public Vector2 panelAnchor = new Vector2(0f, 1f);
        public Vector2 panelPosition = new Vector2(24f, -300f);
        public Vector2 panelSize = new Vector2(640f, 110f);
        public int titleFontSize = 22;
        public int bodyFontSize = 30;
        public Color panelColor = new Color(0.08f, 0.10f, 0.12f, 0.72f);
        public Color titleColor = new Color(1f, 0.82f, 0.42f, 1f);
        public Color bodyColor = Color.white;
        [Min(0.05f)] public float fadeSeconds = 0.35f;
    }
}
