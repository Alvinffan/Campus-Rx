using CampusRx.Core;
using UnityEngine;

namespace CampusRx.Wildlife
{
    /// <summary>Numbers and looks for campus animals: the 镜湖 black swans and the campus cats.</summary>
    [CreateAssetMenu(fileName = "WildlifeConfig", menuName = "Campus Rx/Wildlife Config")]
    public sealed class WildlifeConfig : ScriptableObject
    {
        [Header("Swans (镜湖)")]
        [Min(0)] public int swanFamilies = 2;
        [Min(0)] public int cygnetsPerFamily = 4;
        [Min(0)] public int extraAdultSwans = 2;
        [Min(0.1f)] public float swimSpeed = 0.45f;
        [Min(0.1f)] public float swanWalkSpeed = 0.35f;
        [Min(1f)] public float swanTurnRate = 70f;
        [Tooltip("Gap between a cygnet and the swan in front of it, metres.")]
        [Min(0.2f)] public float cygnetSpacing = 0.55f;
        [Tooltip("Keep this far from the shore while swimming, metres.")]
        [Min(0f)] public float shoreMargin = 1.2f;
        [Tooltip("Swans paddle away when the player is closer than this, metres.")]
        [Min(0f)] public float swanShyRadius = 1.5f;
        [Tooltip("Chance per real second that an idle family goes for a walk on land (daytime only).")]
        [Range(0f, 0.05f)] public float shoreWalkChancePerSecond = 0.004f;
        public ClockTime shoreWalkFrom = new ClockTime(7, 0);
        public ClockTime shoreWalkUntil = new ClockTime(18, 0);
        [Tooltip("Mood from watching the swans (once per game day).")]
        public float swanWatchMood = 2f;
        [Tooltip("Shop item (Consumable) used to feed the swans.")]
        public string swanFeedItemId = "swan_feed";
        [Tooltip("Mood the first time you feed them on a game day.")]
        public float swanFeedMood = 4f;
        [Tooltip("Players within this distance get the 'family on the road' toast.")]
        [Min(0f)] public float walkToastRadius = 35f;
        public Material swanBody, swanBeak, cygnetBody;

        [Header("Koi (锦鲤) in every lake and river")]
        [Tooltip("Fish per 100 m² of water.")]
        [Min(0f)] public float koiPerHundredSquareMetres = 0.5f;
        [Min(0)] public int koiMinPerWater = 4;
        [Min(0)] public int koiMaxPerWater = 40;
        [Min(0.05f)] public float koiSpeed = 0.5f;
        [Min(0.1f)] public float koiFleeSpeed = 2.4f;
        [Min(0f)] public float koiFleeRadius = 3.5f;
        [Min(10f)] public float koiTurnRate = 60f;
        [Min(0.3f)] public float koiShoreLookAhead = 1.4f;
        [Tooltip("Depth below the surface (min, max) in metres.")]
        public Vector2 koiDepth = new Vector2(0.08f, 0.3f);
        [Tooltip("Fish length (min, max) in metres.")]
        public Vector2 koiLength = new Vector2(0.4f, 0.7f);
        public Material[] koiMaterials;

        [Header("Cats")]
        [Min(0)] public int catCount = 10;
        [Min(0.1f)] public float catWalkSpeed = 0.9f;
        [Min(0.1f)] public float catFleeSpeed = 4f;
        [Tooltip("Cats wander within this radius of where they spawned, metres.")]
        [Min(1f)] public float catHomeRadius = 14f;
        public Vector2 catIdleSeconds = new Vector2(6f, 22f);
        [Tooltip("Chance a cat naps instead of idling (higher around noon).")]
        [Range(0f, 1f)] public float catNapChance = 0.3f;
        [Tooltip("A sprinting player within this distance scares cats off, metres.")]
        [Min(0f)] public float catScareRadius = 4f;
        [Tooltip("Chance a shy cat bolts when you try to pet it.")]
        [Range(0f, 1f)] public float shyCatBoltChance = 0.5f;
        [Tooltip("After running off, a cat settles and won't run again for this many real seconds, so you can always catch up and pet it.")]
        [Min(0f)] public float catCalmSeconds = 30f;
        [Tooltip("A walking player this close makes a wandering cat stop, sit and look at them (easy to pet), metres.")]
        [Min(0f)] public float catCuriousRadius = 3.5f;
        [Tooltip("How far a startled cat runs, metres.")]
        [Min(1f)] public float catFleeDistance = 6f;
        [Range(0f, 1f)] public float shyCatFraction = 0.3f;
        [Tooltip("Mood from petting a cat (each cat once per game day).")]
        public float petMood = 3f;
        [Tooltip("How long a petted cat sits purring, seconds.")]
        [Min(0f)] public float purrSeconds = 4f;
        [Tooltip("Localization keys cat.name.01 .. cat.name.NN")]
        [Min(1)] public int catNameCount = 18;
        [Tooltip("Per name (cat.name.01 first): the coat it needs, matched against the coat material name (e.g. Orange → M_Cat_Orange). Empty = any coat. Stops a white cat being called 大橘.")]
        public string[] catNameCoats = { "Orange", "Black", "White", "Tabby", "", "White", "Black", "", "", "", "Orange", "", "Grey", "Grey", "White", "Black", "Orange", "" };
        public Material[] catCoats;
        public Material catDetail;
    }
}
