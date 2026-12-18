using System.Collections.Generic;
using UnityEngine;

namespace CampusRx.Characters
{
    /// <summary>Outfit items unlocked beyond the starter set (bought in the shop); the wardrobe lists them too.</summary>
    public static class OutfitUnlocks
    {
        static readonly HashSet<string> Ids = new HashSet<string>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Ids.Clear(); // domain reload is disabled in this project

        public static bool Has(string id) => id != null && Ids.Contains(id);
        public static void Add(string id) { if (!string.IsNullOrEmpty(id)) Ids.Add(id); }
        public static void Clear() => Ids.Clear();
    }
}
