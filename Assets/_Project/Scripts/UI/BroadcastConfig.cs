using CampusRx.Core;
using UnityEngine;

namespace CampusRx.UI
{
    /// <summary>校园广播站 timing, lines and look (Data/Core/BroadcastConfig.asset).</summary>
    [CreateAssetMenu(fileName = "BroadcastConfig", menuName = "Campus Rx/Broadcast Config")]
    public sealed class BroadcastConfig : ScriptableObject
    {
        [System.Serializable]
        public sealed class Slot
        {
            public ClockTime time = new ClockTime(7, 30);
            [Tooltip("Opening line, e.g. broadcast.open.morning.")]
            public string openerKey;
            [Tooltip("Mention the next class (morning).")]
            public bool nextClass;
            [Tooltip("Recommend a dish (noon).")]
            public bool canteenTip;
            [Tooltip("Club stage tonight (evening).")]
            public bool clubTip;
        }

        public Slot[] slots =
        {
            new Slot { time = new ClockTime(7, 30), openerKey = "broadcast.open.morning", nextClass = true },
            new Slot { time = new ClockTime(12, 10), openerKey = "broadcast.open.noon", canteenTip = true },
            new Slot { time = new ClockTime(18, 0), openerKey = "broadcast.open.evening", clubTip = true },
        };
        [Tooltip("Campus news lines; one random per broadcast.")]
        public string[] newsKeys = System.Array.Empty<string>();
        public string closerKey = "broadcast.close";
        [Tooltip("At most this many open-quest hints per broadcast.")]
        [Min(0)] public int maxQuestHints = 1;
        [Tooltip("Seconds each line stays on screen (game time scale).")]
        [Min(0.5f)] public float secondsPerLine = 4.5f;
        [Tooltip("If the player is busy (class, sleep) when it starts, wait up to this many seconds, else skip.")]
        [Min(0f)] public float maxDelaySeconds = 30f;
        public AudioClip jingleClip;
        [Range(0f, 1f)] public float jingleVolume = 0.45f;

        [Header("Look")]
        public Vector2 position = new Vector2(0f, 210f);
        public Vector2 size = new Vector2(1100f, 64f);
        [Min(8)] public int fontSize = 28;
        public Color backColor = new Color(0.10f, 0.20f, 0.30f, 0.78f);
        public Color labelColor = new Color(1f, 0.82f, 0.42f, 1f);
        public Color textColor = Color.white;
    }
}
