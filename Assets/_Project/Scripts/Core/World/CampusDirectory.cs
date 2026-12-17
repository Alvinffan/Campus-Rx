using System.Collections.Generic;
using UnityEngine;

namespace CampusRx.Core
{
    /// <summary>All <see cref="CampusPlace"/>s in the scene, looked up by id (dorm_a, teaching, canteen_1, lab, gate ...).</summary>
    public sealed class CampusDirectory : MonoBehaviour
    {
        [SerializeField] CampusPlace[] places;

        Dictionary<string, CampusPlace> byId;

        public IReadOnlyList<CampusPlace> Places => places;

        public bool TryGet(string placeId, out CampusPlace place)
        {
            if (byId == null)
            {
                byId = new Dictionary<string, CampusPlace>();
                foreach (var p in places)
                    if (p != null && !string.IsNullOrEmpty(p.PlaceId))
                        byId[p.PlaceId] = p;
            }
            if (!string.IsNullOrEmpty(placeId) && byId.TryGetValue(placeId, out place))
                return true;
            place = null;
            return false;
        }

#if UNITY_EDITOR
        public void Configure(CampusPlace[] allPlaces)
        {
            places = allPlaces;
            byId = null;
        }
#endif
    }
}
