using UnityEngine;

namespace CampusRx.Editor.Campus
{
    /// <summary>Library (图书馆) and the pharmacy museum beside it (药学博物馆), Reference/图书馆*.</summary>
    internal static class LibraryBuilding
    {
        /// <summary>Outside of the library or museum. Return false to keep the default windowed facade shell.</summary>
        public static bool BuildExterior(ExteriorContext ctx) => false;

        /// <summary>EditorBridge: call CampusRx.Editor.Campus.LibraryBuilding.Preview → Temp/EditorBridge/preview/library_*.png</summary>
        public static void Preview() => CampusRx.Editor.Automation.PreviewKit.Orbit(CampusRx.Editor.Automation.PreviewKit.Begin("library", interior: false), "library");

        /// <summary>Inside (none yet). Building-local: +Z = door wall, origin = ground-floor centre.</summary>
        public static void BuildInterior(InteriorContext ctx) { }
    }
}
