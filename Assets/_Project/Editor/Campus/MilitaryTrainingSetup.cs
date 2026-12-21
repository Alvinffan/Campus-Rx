using CampusRx.Events;
using CampusRx.MiniGames;
using UnityEditor;
using UnityEngine;

namespace CampusRx.Editor.Campus
{
    /// <summary>
    /// 军训: the service on Game Systems and the drill ground on the sports pitch (the half away from the 露天电影
    /// screen): an instructor in camo facing a formation of cadets with a gap in the front row where the player falls
    /// in (<see cref="DrillSpot"/>). The formation only stands there while a drill is on. Needs the March scene
    /// (Campus Rx → Mini Games → Build March Scene). Text: drill.csv.
    /// </summary>
    internal static class MilitaryTrainingSetup
    {
        const string ConfigPath = GreyboxKit.Root + "/Data/Events/MilitaryTrainingConfig.asset";

        public static void Build(Transform env, CampusGameplayBuilder.Result systems)
        {
            var config = GreyboxKit.LoadOrCreate<MilitaryTrainingConfig>(ConfigPath);
            var def = AssetDatabase.LoadAssetAtPath<MiniGameDefinition>(CampusRx.Editor.MiniGames.MarchSceneBuilder.DefinitionPath);
            if (def == null) Debug.LogWarning("[Campus Rx] Military training: no March mini-game; run Campus Rx → Mini Games → Build March Scene first.");

            var track = env.Find("SportsGround/Track");
            if (track == null || !track.TryGetComponent<Renderer>(out var tr))
            {
                Debug.LogWarning("[Campus Rx] Military training: no sports ground track; 军训 not placed.");
                return;
            }
            var b = tr.bounds;
            var centre = Ground(new Vector3(b.center.x, 0f, b.center.z));
            var along = b.extents.x >= b.extents.z ? Vector3.right : Vector3.forward;
            float half = Mathf.Max(b.extents.x, b.extents.z);
            var side = Vector3.Cross(Vector3.up, along);

            var root = new GameObject("MilitaryTraining").transform;
            root.SetParent(env, false);
            // Formation on the far half from the movie screen; cadets face +along (towards the instructor).
            var front = Ground(centre - along * half * 0.22f);
            root.position = front;
            root.rotation = Quaternion.LookRotation(along);
            var props = new GameObject("Drill_Props").transform;
            props.SetParent(root, false);

            GreyboxKit.PlaceCharacter(props, "Drill_Instructor", new Vector3(0f, 0f, 5.5f), 180f, "drill_instructor");
            var rng = new System.Random(81);
            const int rows = 3, cols = 6;
            for (int r = 0; r < rows; r++)
                for (int c = 0; c < cols; c++)
                {
                    float x = (c - (cols - 1) * 0.5f) * 1.6f;
                    if (r == 0 && (c == 2 || c == 3)) continue; // the player's place, front centre
                    string preset = (r + c) % 2 == 0 ? "cadet_m" : "cadet_f";
                    GreyboxKit.PlaceCharacter(props, "Drill_Cadet_" + r + "_" + c,
                        new Vector3(x + (float)(rng.NextDouble() - 0.5) * 0.12f, 0f, -r * 1.8f), (float)(rng.NextDouble() - 0.5) * 6f, preset);
                }
            // A red pennant on a pole marks the drill ground.
            var pole = GreyboxKit.LoadOrCreateMaterial("M_Drill_Pole", new Color(0.82f, 0.82f, 0.84f));
            var flag = GreyboxKit.LoadOrCreateMaterial("M_Drill_Flag", new Color(0.80f, 0.12f, 0.12f));
            GreyboxKit.LocalBlock(props, "Drill_Pole", new Vector3(6.2f, 2f, 5.5f), new Vector3(0.08f, 4f, 0.08f), pole, collider: false);
            GreyboxKit.LocalBlock(props, "Drill_Flag", new Vector3(6.75f, 3.6f, 5.5f), new Vector3(1.0f, 0.62f, 0.03f), flag, collider: false);

            var spotGo = new GameObject("Drill_FallIn");
            spotGo.transform.SetParent(props, false);
            spotGo.transform.localPosition = new Vector3(0f, 0.05f, 0f);
            var spot = spotGo.AddComponent<DrillSpot>();

            var service = systems.systems.GetComponent<MilitaryTraining>() ?? systems.systems.AddComponent<MilitaryTraining>();
            service.Configure(systems.session, config, Object.FindAnyObjectByType<CampusRx.Phone.PhoneService>(),
                systems.systems.GetComponent<CampusRx.Core.SaveService>(), props.gameObject);
            EditorUtility.SetDirty(service);
            spot.Configure(service, systems.systems.GetComponent<MiniGameRunner>(), def);
            EditorUtility.SetDirty(spot);
            props.gameObject.SetActive(false);

            var mapPoint = new GameObject("MapPlace_Drill").transform;
            mapPoint.SetParent(root, false);
            MapPlaces.Add(systems, "drill", mapPoint);
        }

        static Vector3 Ground(Vector3 p)
        {
            if (Physics.Raycast(new Vector3(p.x, 60f, p.z), Vector3.down, out var hit, 120f)) return new Vector3(p.x, hit.point.y, p.z);
            return new Vector3(p.x, 0f, p.z);
        }
    }
}
