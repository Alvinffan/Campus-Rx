using CampusRx.Core;
using UnityEngine;

namespace CampusRx.NPC
{
    /// <summary>
    /// Chatting with students (DESIGN.md: 交互与对话): pause / reward / daily limit numbers, which lines fit which
    /// context, the name list and the speech bubble look. Asset lives in Assets/_Project/Data/NPC/; assigned to
    /// <see cref="NpcSpawner"/>. Defaults are complete, so a fresh CreateInstance works as-is.
    /// </summary>
    [CreateAssetMenu(fileName = "NpcTalkConfig", menuName = "Campus Rx/NPC Talk Config")]
    public sealed class NpcTalkConfig : ScriptableObject
    {
        [Header("Interaction")]
        [Tooltip("Real seconds the NPC stops walking after being talked to.")]
        [Min(0f)] public float pauseSeconds = 4.5f;
        [Tooltip("Degrees per second while turning to face the player.")]
        [Min(1f)] public float turnDegreesPerSecond = 540f;

        [Header("Reward")]
        [Tooltip("Mood gained per rewarded chat.")]
        public float moodPerTalk = 2f;
        [Tooltip("Rewarded chats per NPC per in-game day; after that the NPC says a LimitReached line and gives nothing.")]
        [Min(0)] public int rewardedTalksPerNpcPerDay = 2;

        [Header("Context")]
        [Tooltip("Routines with classSkipChance at or above this count as lazy (LazySkipping lines).")]
        [Range(0f, 1f)] public float lazySkipChanceThreshold = 0.2f;
        [Tooltip("Player energy at or below this triggers PlayerTired lines.")]
        [Min(0f)] public float playerTiredEnergy = 25f;
        public ClockTime earlyMorningStart = new ClockTime(5, 0);
        public ClockTime earlyMorningEnd = new ClockTime(8, 0);
        [Tooltip("May wrap past midnight (e.g. 22:30 - 05:00).")]
        public ClockTime lateNightStart = new ClockTime(22, 30);
        public ClockTime lateNightEnd = new ClockTime(5, 0);
        [Tooltip("Place ids where the NPC is eating (Eating lines).")]
        public string[] canteenPlaceIds = { "canteen_1", "canteen_2" };
        [Tooltip("Place ids where the NPC is studying (Studying lines).")]
        public string[] studyPlaceIds = { "library" };

        [Header("Names")]
        [Tooltip("string.Format pattern for name keys in npc.csv; {0} = 1-based index.")]
        public string nameKeyFormat = "npc.name.{0:000}";
        [Tooltip("How many name keys exist (npc.name.001 ... ). Names are unique while the population is no larger.")]
        [Min(1)] public int nameCount = 40;
        [Tooltip("Bubble text, {0} = name, {1} = line.")]
        public string bubbleFormatKey = "npc.talk.bubble";

        [Header("Bubble")]
        [Tooltip("Real seconds the bubble stays fully visible.")]
        [Min(0.1f)] public float bubbleSeconds = 4f;
        [Min(0.01f)] public float bubbleFadeSeconds = 0.5f;
        [Tooltip("Height of the bubble's bottom above the NPC's feet, metres.")]
        [Min(0f)] public float bubbleHeight = 2.15f;
        [Tooltip("Hidden beyond this camera distance, metres.")]
        [Min(1f)] public float bubbleMaxDistance = 30f;
        public Vector2 referenceResolution = new Vector2(1920f, 1080f);
        [Range(0f, 1f)] public float matchWidthOrHeight = 0.5f;
        [Tooltip("Below the HUD (HudStyle.sortingOrder 100) so toasts and prompts stay on top.")]
        public int sortingOrder = 90;
        [Tooltip("OS fonts tried in order (CJK first).")]
        public string[] fontNames = { "PingFang SC", "Hiragino Sans GB", "Microsoft YaHei", "Noto Sans CJK SC", "Arial Unicode MS", "Arial" };
        [Min(8)] public int fontSize = 26;
        [Tooltip("Text wraps beyond this width (reference pixels).")]
        [Min(50f)] public float maxTextWidth = 480f;
        public Vector2 padding = new Vector2(18f, 10f);
        public Color backColor = new Color(1f, 1f, 1f, 0.92f);
        public Color textColor = new Color(0.12f, 0.12f, 0.16f, 1f);

        [Header("Lines")]
        public NpcTalkLineSet[] lineSets = DefaultLineSets();

        public bool IsLazy(NpcRoutine routine) => routine != null && routine.classSkipChance >= lazySkipChanceThreshold;

        public static bool InRange(int minuteOfDay, ClockTime start, ClockTime end)
        {
            int s = start.Minutes, e = end.Minutes;
            return s <= e ? minuteOfDay >= s && minuteOfDay < e : minuteOfDay >= s || minuteOfDay < e;
        }

        [ContextMenu("Reset Lines To Defaults")]
        void ResetLines() => lineSets = DefaultLineSets();

        static NpcTalkLineSet[] DefaultLineSets()
        {
            return new[]
            {
                new NpcTalkLineSet(NpcTalkContext.Greeting, 0.3f, Keys("greeting", 3)),
                new NpcTalkLineSet(NpcTalkContext.Repeat, 0.6f, Keys("repeat", 3)),
                new NpcTalkLineSet(NpcTalkContext.LimitReached, 1f, Keys("limit", 3)),
                new NpcTalkLineSet(NpcTalkContext.GoingToClass, 1f, Keys("going_to_class", 4)),
                new NpcTalkLineSet(NpcTalkContext.InClass, 1f, Keys("in_class", 3)),
                new NpcTalkLineSet(NpcTalkContext.Eating, 1f, Keys("eating", 4)),
                new NpcTalkLineSet(NpcTalkContext.Lake, 1f, Keys("lake", 4)),
                new NpcTalkLineSet(NpcTalkContext.GoingHome, 1f, Keys("going_home", 3)),
                new NpcTalkLineSet(NpcTalkContext.Studying, 1f, Keys("studying", 3)),
                new NpcTalkLineSet(NpcTalkContext.HangingOut, 1f, Keys("hanging_out", 4)),
                new NpcTalkLineSet(NpcTalkContext.EarlyMorning, 0.5f, Keys("early_morning", 3)),
                new NpcTalkLineSet(NpcTalkContext.LateNight, 0.6f, Keys("late_night", 3)),
                new NpcTalkLineSet(NpcTalkContext.LazySkipping, 0.8f, Keys("lazy_skip", 4)),
                new NpcTalkLineSet(NpcTalkContext.PlayerTired, 0.7f, Keys("player_tired", 3)),
            };
        }

        static string[] Keys(string context, int count)
        {
            var keys = new string[count];
            for (int i = 0; i < count; i++)
                keys[i] = "npc.line." + context + "." + (i + 1).ToString("00");
            return keys;
        }
    }
}
