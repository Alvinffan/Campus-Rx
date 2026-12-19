using CampusRx.Core;
using CampusRx.Player;
using UnityEngine;

namespace CampusRx.Interactions
{
    /// <summary>
    /// An exhibit in the 本草馆 (pharmacy museum): E shows the next fact about it as a toast. The first exhibit looked
    /// at each game day lifts the mood a little. Raises the world event "museum.visit".
    /// </summary>
    public sealed class MuseumExhibit : Interactable
    {
        [Tooltip("Localization keys of the facts, shown in turn.")]
        [SerializeField] string[] factKeys = System.Array.Empty<string>();
        [Tooltip("Mood for the first exhibit looked at on a game day.")]
        [SerializeField] float moodPerDay = 2f;

        static int visitedDay = -1;
        int next;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => visitedDay = -1;

        public override string PromptKey => "interact.museum_exhibit";

        public override bool IsAvailable(GameSession session) => factKeys != null && factKeys.Length > 0;

        public override void Interact(GameSession session)
        {
            if (factKeys == null || factKeys.Length == 0) return;
            string key = factKeys[next % factKeys.Length];
            next++;
            int day = session.Clock != null ? session.Clock.Now.Day : 0;
            if (day != visitedDay)
            {
                visitedDay = day;
                session.ModifyStats(mood: moodPerDay);
            }
            session.Toast(key);
            CampusRx.Quests.QuestEvents.Raise("museum.visit");
        }

#if UNITY_EDITOR
        public void Configure(string[] facts, float mood) { factKeys = facts; moodPerDay = mood; }
#endif
    }
}
