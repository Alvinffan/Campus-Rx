using CampusRx.Core;
using UnityEditor;
using UnityEngine;

namespace CampusRx.Editor.Campus
{
    /// <summary>
    /// Registers extra, non-enterable <see cref="CampusPlace"/>s (club stage, sports ground) after the main places
    /// exist, so they get a label on the phone map and can be quest / navigation targets. Name key: place.&lt;id&gt;.
    /// </summary>
    internal static class MapPlaces
    {
        public static CampusPlace Add(CampusGameplayBuilder.Result systems, string id, Transform host)
        {
            if (systems == null || host == null)
                return null;
            var place = host.gameObject.AddComponent<CampusPlace>();
            place.Configure(id, host, null, false, Vector2.zero);
            EditorUtility.SetDirty(place);
            systems.places[id] = place;
            systems.directory.Configure(new System.Collections.Generic.List<CampusPlace>(systems.places.Values).ToArray());
            EditorUtility.SetDirty(systems.directory);
            return place;
        }
    }
}
