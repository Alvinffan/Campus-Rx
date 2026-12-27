using System.Linq;
using CampusRx.Events;
using UnityEditor;
using UnityEngine;

namespace CampusRx.Editor.Campus
{
    /// <summary>交材料费 / 宿舍电费: config (created once, then edited in the Inspector), the service and the player's room lights.</summary>
    internal static class FeeSetup
    {
        const string ConfigPath = GreyboxKit.Root + "/Data/Events/FeeConfig.asset";

        public static void Build(CampusGameplayBuilder.Result systems)
        {
            var config = GreyboxKit.LoadOrCreate<FeeConfig>(ConfigPath);
            // The player's room: its two ceiling lights are the ones nearest the player's own desk.
            var desk = Object.FindAnyObjectByType<AllNighterDesk>();
            Light[] lights = new Light[0];
            if (desk != null) lights = RoomLights(desk.transform);
            if (lights.Length == 0) Debug.LogWarning("[Campus Rx] FeeSetup: player's room lights not found (power cuts will not darken the room).");
            var fees = systems.systems.GetComponent<FeeCollections>() ?? systems.systems.AddComponent<FeeCollections>();
            fees.Configure(systems.session, config, Object.FindAnyObjectByType<CampusRx.Phone.PhoneService>(),
                systems.systems.GetComponent<CampusRx.Core.SaveService>(), Object.FindAnyObjectByType<CampusRx.Exams.FinalExamService>(), lights);
            EditorUtility.SetDirty(fees);
            Debug.Log($"[Campus Rx] Fees: {lights.Length} room lights wired for power cuts.");
        }

        /// <summary>The ceiling lights of the room this object is in: the nearest ancestor with Room_Light children.</summary>
        public static Light[] RoomLights(Transform inside)
        {
            for (var t = inside; t != null; t = t.parent)
            {
                var found = t.Cast<Transform>().Where(c => c.name == "Room_Light").Select(c => c.GetComponent<Light>()).Where(l => l != null).ToArray();
                if (found.Length > 0) return found;
            }
            return new Light[0];
        }
    }
}
