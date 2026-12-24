using UnityEngine;

namespace CampusRx.UI
{
    /// <summary>Title screen / main menu (TitleScreen): camera move over the campus behind the menu, colours and sizes.</summary>
    [CreateAssetMenu(menuName = "Campus Rx/UI/Title Config")]
    public sealed class TitleConfig : ScriptableObject
    {
        [Tooltip("Show the title screen when the game starts (also in the editor's Play mode; automated runs always skip it).")]
        public bool showTitle = true;
        [Tooltip("Play the prologue (开场动画) on a new game.")]
        public bool playPrologue = true;

        [Header("Camera (relative to the pivot, e.g. the library seen across the lake)")]
        [Min(5f)] public float cameraDistance = 78f;
        [Min(0f)] public float cameraHeight = 9f;
        [Tooltip("Sideways drift either side of the centre (metres).")]
        [Min(0f)] public float cameraSway = 16f;
        [Tooltip("Seconds for one slow side-to-side drift.")]
        [Min(5f)] public float swayPeriod = 70f;
        public float lookHeight = 11f;

        [Header("Look")]
        public Color accent = new Color(1f, 0.55f, 0.68f, 1f);
        public Color panelTint = new Color(0.04f, 0.05f, 0.08f, 0.62f);
        public Color itemColor = new Color(1f, 1f, 1f, 0.75f);
        public Color selectedColor = Color.white;
        [Min(8)] public int logoFontSize = 110;
        [Min(8)] public int subtitleFontSize = 34;
        [Min(8)] public int itemFontSize = 40;
        [Min(8)] public int footerFontSize = 20;
        public string version = "v0.9";
    }
}
