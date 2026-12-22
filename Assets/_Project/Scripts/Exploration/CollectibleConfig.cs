using System;
using UnityEngine;

namespace CampusRx.Exploration
{
    /// <summary>How a set is found: picked up with E, or discovered by walking close.</summary>
    public enum CollectibleKind
    {
        Pickup = 0,
        Discovery = 1,
        /// <summary>Photographed from the drone (DronePilot).</summary>
        Photo = 2,
    }

    [Serializable]
    public sealed class CollectibleEntry
    {
        [Tooltip("Stable id inside the set (saved). Name key: collect.<set>.<id>, fact key: collect.<set>.<id>.fact")]
        public string id;
        public CollectibleEntry(string id) { this.id = id; }
    }

    [Serializable]
    public sealed class CollectibleSet
    {
        [Tooltip("Stable set id (saved, quest Collect steps use it): pages, herbs, spots.")]
        public string id;
        public CollectibleKind kind = CollectibleKind.Pickup;
        [Tooltip("Colour of the glow / marker.")]
        public Color color = new Color(1f, 0.85f, 0.4f);
        [Tooltip("Mood for each find.")]
        public float moodPerFind = 1f;
        [Tooltip("Reward for completing the whole set.")]
        public int moneyOnComplete = 30;
        public float moodOnComplete = 5f;
        public CollectibleEntry[] entries = new CollectibleEntry[0];
        public CollectibleSet(string id, CollectibleKind kind, Color color, params string[] ids)
        {
            this.id = id; this.kind = kind; this.color = color;
            entries = Array.ConvertAll(ids, i => new CollectibleEntry(i));
        }
    }

    /// <summary>Exploration collectibles (Data/Exploration/CollectibleConfig.asset). Text in Localization/collect.csv.</summary>
    [CreateAssetMenu(menuName = "Campus Rx/Exploration/Collectible Config", fileName = "CollectibleConfig")]
    public sealed class CollectibleConfig : ScriptableObject
    {
        [Tooltip("Pickups show their prompt within this distance (m).")]
        [Min(0.5f)] public float pickupRadius = 2f;
        [Tooltip("Discovery spots count as found within this distance (m).")]
        [Min(1f)] public float discoveryRadius = 6f;
        [Tooltip("Seconds between distance checks for discovery spots.")]
        [Min(0.05f)] public float discoveryCheckInterval = 0.4f;
        [Tooltip("Pickup glow: bob height (m) and spin (deg/s).")]
        public float bobAmplitude = 0.08f;
        public float spinDegreesPerSecond = 60f;

        public CollectibleSet[] sets =
        {
            // 百草笺残页: the main story's torn recipe pages.
            new CollectibleSet("pages", CollectibleKind.Pickup, new Color(1f, 0.86f, 0.55f), "p1", "p2", "p3", "p4", "p5", "p6", "p7", "p8"),
            // 药草标本: real medicinal plants with a short fact each.
            new CollectibleSet("herbs", CollectibleKind.Pickup, new Color(0.55f, 0.95f, 0.55f),
                "jinyinhua", "bohe", "aicao", "pugongying", "cheqiancao", "yuxingcao", "zisu", "yimucao", "machixian", "xiakucao"),
            // 校园秘境: viewpoints found by walking there.
            new CollectibleSet("spots", CollectibleKind.Discovery, new Color(0.55f, 0.8f, 1f),
                "lake_pergola", "library_terrace", "sports_stand", "cherry_grove", "south_gate", "museum_garden"),
            // 航拍: landmarks photographed from the drone.
            new CollectibleSet("aerial", CollectibleKind.Photo, new Color(0.75f, 0.9f, 1f),
                "lake", "library", "sports", "cherry", "gate", "teaching", "museum"),
            // 樱花季: photo spots in the cherry grove, only while it blooms (CherrySeason).
            new CollectibleSet("cherry", CollectibleKind.Photo, new Color(1f, 0.72f, 0.82f),
                "avenue", "bench", "frame", "petals"),
        };

        public CollectibleSet Find(string setId)
        {
            if (sets == null) return null;
            foreach (var s in sets) if (s != null && s.id == setId) return s;
            return null;
        }
    }
}
