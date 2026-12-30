using CampusRx.NPC;
using UnityEditor;
using UnityEngine;

namespace CampusRx.Editor.Campus
{
    /// <summary>NPC topical chat (npc.topic.*): wired to weather, the week's events, sickness and the semester.</summary>
    internal static class NpcTopicsSetup
    {
        public static void Build(CampusGameplayBuilder.Result systems)
        {
            var go = systems.systems;
            var topics = go.GetComponent<NpcTopics>() ?? go.AddComponent<NpcTopics>();
            topics.Configure(systems.session,
                Object.FindAnyObjectByType<CampusRx.Weather.WeatherService>(),
                Object.FindAnyObjectByType<CampusRx.Events.MidtermWeek>(),
                Object.FindAnyObjectByType<CampusRx.Events.CherrySeason>(),
                Object.FindAnyObjectByType<CampusRx.Events.SportsMeet>(),
                Object.FindAnyObjectByType<CampusRx.Events.ClubRecruit>(),
                Object.FindAnyObjectByType<CampusRx.Exams.FinalExamService>(),
                Object.FindAnyObjectByType<CampusRx.Health.SicknessService>());
            EditorUtility.SetDirty(topics);
        }
    }
}
