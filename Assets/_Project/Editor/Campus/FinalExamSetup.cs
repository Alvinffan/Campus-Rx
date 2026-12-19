using CampusRx.Exams;
using CampusRx.MiniGames;
using UnityEditor;
using UnityEngine;

namespace CampusRx.Editor.Campus
{
    /// <summary>期末考试: the semester service on Game Systems and the exam desk on the first teaching-building lectern.</summary>
    internal static class FinalExamSetup
    {
        const string ConfigPath = GreyboxKit.Root + "/Data/Exams/FinalExamConfig.asset";

        public static void Build(CampusGameplayBuilder.Result systems)
        {
            var config = GreyboxKit.LoadOrCreate<FinalExamConfig>(ConfigPath);
            var service = systems.systems.GetComponent<FinalExamService>() ?? systems.systems.AddComponent<FinalExamService>();
            service.Configure(systems.session, config, Object.FindAnyObjectByType<CampusRx.Phone.PhoneService>(),
                systems.systems.GetComponent<CampusRx.Core.SaveService>());
            EditorUtility.SetDirty(service);

            var def = AssetDatabase.LoadAssetAtPath<MiniGameDefinition>(CampusRx.Editor.MiniGames.FinalExamSceneBuilder.DefinitionPath);
            if (def == null)
                Debug.LogWarning("[Campus Rx] FinalExam.asset not found: run Campus Rx/Mini Games/Build Final Exam Scene. The final exam can't be sat.");

            // The lectern of the first classroom in the exam building.
            Transform lectern = null;
            foreach (var place in Object.FindObjectsByType<CampusRx.Core.CampusPlace>(FindObjectsSortMode.None))
            {
                if (place.PlaceId != config.placeId) continue;
                foreach (var t in place.GetComponentsInChildren<Transform>(true))
                    if (t.name == "Lectern") { lectern = t; break; }
                if (lectern != null) break;
            }
            if (lectern == null) { Debug.LogWarning("[Campus Rx] Final exam: no Lectern in " + config.placeId); return; }
            var desk = lectern.GetComponent<FinalExamDesk>() ?? lectern.gameObject.AddComponent<FinalExamDesk>();
            desk.Configure(service, Object.FindAnyObjectByType<MiniGameRunner>(), def);
            // Stand on the students' side of the lectern (rows are towards +z in the room).
            var point = lectern.Find("ExamDesk_Point") ?? new GameObject("ExamDesk_Point").transform;
            point.SetParent(lectern, false);
            point.position = lectern.position + lectern.parent.forward * 1.2f;
            GreyboxKit.SetRef(desk, "interactionPoint", point);
            EditorUtility.SetDirty(desk);
        }
    }
}
