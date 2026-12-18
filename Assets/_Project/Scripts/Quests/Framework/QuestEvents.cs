using System;
using UnityEngine;

namespace CampusRx.Quests
{
    /// <summary>
    /// Tiny event bus so world scripts can report things quests may care about without knowing about quests:
    /// <c>QuestEvents.Raise("cat.pet")</c>. Ids used so far: cat.pet, dorm.trash, class.attend, club.<id>.join, club.<id>.perform.
    /// </summary>
    public static class QuestEvents
    {
        public static event Action<string> Raised;

        public static void Raise(string eventId) => Raised?.Invoke(eventId);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Raised = null; // domain reload is disabled in this project
    }
}
