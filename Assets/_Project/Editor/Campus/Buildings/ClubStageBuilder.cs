using System.Collections.Generic;
using CampusRx.Interactions;
using CampusRx.MiniGames;
using UnityEditor;
using UnityEngine;

namespace CampusRx.Editor.Campus
{
    /// <summary>
    /// 社团舞台: an outdoor club stage on open ground near a building (OsmCampusConfig.clubStageNearBuilding),
    /// facing it across a clear audience area. Raised deck with front steps, a dark back wall with a red
    /// 「社团之夜」 banner, a lighting truss, speakers and a microphone. Two <see cref="ClubStage"/> spots:
    /// centre stage (music club) and the microphone (dubbing club). Root local +Z faces the audience.
    /// </summary>
    internal static class ClubStageBuilder
    {
        public sealed class Placed
        {
            public Transform root;
            public List<Vector2> footprint;
            public Transform bandSpot, dubSpot;
        }

        const float DeckHeight = 0.9f;
        static readonly int[] Rejects = new int[4];
        const string SignKey = "club.stage.sign";

        public static Placed Build(Transform env, BuildingSpec near, OsmCampusConfig config, List<List<Vector2>> footprints,
            List<(List<Vector2> pts, float width)> roads, List<List<Vector2>> water, List<Vector2> boundary)
        {
            Vector2 fwd = new Vector2(Mathf.Sin(near.yaw * Mathf.Deg2Rad), Mathf.Cos(near.yaw * Mathf.Deg2Rad));
            Vector2 door = near.position + fwd * (near.size.y * 0.5f);
            Vector2 size = config.clubStageSize;
            System.Array.Clear(Rejects, 0, Rejects.Length);
            float best = float.MaxValue;
            Vector2 bestPos = default, bestFacing = default;
            for (float r = config.clubStageDistance.x; r <= config.clubStageDistance.y; r += 2f)
                for (int a = 0; a < 48; a++)
                {
                    float ang = a * 7.5f * Mathf.Deg2Rad;
                    Vector2 dir = new Vector2(Mathf.Sin(ang), Mathf.Cos(ang));
                    Vector2 c = door + dir * r;
                    Vector2 facing = (door - c).normalized; // audience between the stage and the building
                    float cost = r + (1f - Vector2.Dot(dir, fwd)) * 12f; // prefer in front of the door
                    if (cost >= best || !IsFree(c, facing, size, config.clubStageClearance, footprints, roads, water, boundary))
                        continue;
                    best = cost;
                    bestPos = c;
                    bestFacing = facing;
                }
            if (best == float.MaxValue)
            {
                Debug.LogWarning($"[Campus Rx] Club stage: no free spot near '{near.id}' (rejected: boundary {Rejects[0]}, buildings {Rejects[1]}, water {Rejects[2]}, roads {Rejects[3]}). Widen OsmCampusConfig.clubStageDistance.");
                return null;
            }

            var root = new GameObject("ClubStage").transform;
            root.SetParent(env);
            root.position = new Vector3(bestPos.x, 0f, bestPos.y);
            root.rotation = Quaternion.LookRotation(new Vector3(bestFacing.x, 0f, bestFacing.y));
            var placed = new Placed { root = root, footprint = Rect(bestPos, bestFacing, size, config.clubStageClearance, 1f) };
            BuildGeometry(root, size, placed);
            Debug.Log($"[Campus Rx] Club stage placed {Vector2.Distance(bestPos, door):0} m from the door of '{near.id}'.");
            return placed;
        }

        /// <summary>Stage rectangle extended forwards by the audience clearance (and a margin all round).</summary>
        internal static List<Vector2> Rect(Vector2 c, Vector2 facing, Vector2 size, float clearance, float margin)
        {
            Vector2 right = new Vector2(facing.y, -facing.x);
            float hw = size.x * 0.5f + margin, back = size.y * 0.5f + margin, front = size.y * 0.5f + clearance + margin;
            return new List<Vector2>
            {
                c - right * hw - facing * back, c + right * hw - facing * back,
                c + right * hw + facing * front, c - right * hw + facing * front,
            };
        }

        internal static bool IsFree(Vector2 c, Vector2 facing, Vector2 size, float clearance, List<List<Vector2>> footprints,
            List<(List<Vector2> pts, float width)> roads, List<List<Vector2>> water, List<Vector2> boundary)
        {
            var rect = Rect(c, facing, size, clearance, 1.5f);
            // Sample a 5 x 5 grid over the rectangle.
            for (int i = 0; i <= 4; i++)
                for (int j = 0; j <= 4; j++)
                {
                    Vector2 p = Vector2.Lerp(Vector2.Lerp(rect[0], rect[1], i / 4f), Vector2.Lerp(rect[3], rect[2], i / 4f), j / 4f);
                    if (!PolygonUtil.Contains(boundary, p) || PolygonUtil.DistanceToOutline(boundary, p) < 4f)
                    { Rejects[0]++; return false; }
                    foreach (var f in footprints)
                        if (PolygonUtil.Contains(f, p) || PolygonUtil.DistanceToOutline(f, p) < 1.5f)
                        { Rejects[1]++; return false; }
                    foreach (var w in water)
                        if (PolygonUtil.Contains(w, p) || PolygonUtil.DistanceToOutline(w, p) < 3f)
                        { Rejects[2]++; return false; }
                    foreach (var (pts, width) in roads)
                        for (int k = 1; k < pts.Count; k++)
                            if (PolygonUtil.DistanceToSegment(p, pts[k - 1], pts[k]) < width * 0.5f + 0.8f)
                            { Rejects[3]++; return false; }
                }
            return true;
        }

        static void BuildGeometry(Transform root, Vector2 size, Placed placed)
        {
            var deck = GreyboxKit.LoadOrCreateMaterial("M_Stage_Deck", new Color(0.30f, 0.25f, 0.22f));
            var skirt = GreyboxKit.LoadOrCreateMaterial("M_Stage_Skirt", new Color(0.10f, 0.10f, 0.12f));
            var back = GreyboxKit.LoadOrCreateMaterial("M_Stage_Back", new Color(0.12f, 0.15f, 0.24f));
            var banner = GreyboxKit.LoadOrCreateMaterial("M_Stage_Banner", new Color(0.62f, 0.12f, 0.15f));
            var metal = GreyboxKit.LoadOrCreateMaterial("M_Stage_Metal", new Color(0.62f, 0.63f, 0.65f));
            var black = GreyboxKit.LoadOrCreateMaterial("M_Stage_Speaker", new Color(0.07f, 0.07f, 0.08f));
            var lamp = GreyboxKit.LoadOrCreateMaterial("M_Stage_Lamp", new Color(1f, 0.93f, 0.75f));
            float w = size.x, d = size.y, hw = w * 0.5f, hd = d * 0.5f;

            GreyboxKit.LocalBlock(root, "Deck", new Vector3(0f, DeckHeight - 0.05f, 0f), new Vector3(w, 0.1f, d), deck);
            GreyboxKit.LocalBlock(root, "Skirt", new Vector3(0f, (DeckHeight - 0.1f) * 0.5f, 0f), new Vector3(w - 0.1f, DeckHeight - 0.1f, d - 0.1f), skirt);
            // Front steps (centre), three risers of 0.3 m.
            for (int k = 1; k <= 3; k++)
            {
                float h = 0.3f * k;
                float z = hd + (3 - k + 0.5f) * 0.4f;
                GreyboxKit.LocalBlock(root, $"Step_{k}", new Vector3(0f, h * 0.5f, z), new Vector3(3.2f, h, 0.4f), k == 3 ? deck : skirt);
            }
            // Back wall + banner + sign.
            GreyboxKit.LocalBlock(root, "BackWall", new Vector3(0f, DeckHeight + 2.4f, -hd + 0.15f), new Vector3(w, 4.8f, 0.3f), back);
            GreyboxKit.LocalBlock(root, "Banner", new Vector3(0f, DeckHeight + 3.4f, -hd + 0.32f), new Vector3(w * 0.68f, 1.3f, 0.04f), banner, collider: false);
            var sign = new GameObject("Stage_Sign");
            sign.transform.SetParent(root, false);
            sign.transform.localPosition = new Vector3(0f, DeckHeight + 3.4f, -hd + 0.35f);
            sign.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            sign.AddComponent<TextMesh>();
            var ws = sign.AddComponent<CampusRx.UI.WorldSign>();
            var so = new SerializedObject(ws);
            so.FindProperty("textKey").stringValue = SignKey;
            so.FindProperty("shader").objectReferenceValue = Shader.Find("CampusRx/WorldText");
            so.FindProperty("letterHeight").floatValue = 0.75f;
            so.FindProperty("color").colorValue = new Color(1f, 0.92f, 0.70f);
            so.ApplyModifiedPropertiesWithoutUndo();

            // Lighting truss: two towers and a beam over the front edge, with lamps.
            float trussH = DeckHeight + 5.6f;
            foreach (float sx in new[] { -1f, 1f })
                GreyboxKit.LocalBlock(root, sx < 0 ? "Truss_L" : "Truss_R", new Vector3(sx * (hw - 0.2f), trussH * 0.5f, hd - 0.4f), new Vector3(0.3f, trussH, 0.3f), metal);
            GreyboxKit.LocalBlock(root, "Truss_Beam", new Vector3(0f, trussH, hd - 0.4f), new Vector3(w, 0.3f, 0.3f), metal, collider: false);
            for (int i = 0; i < 6; i++)
            {
                float x = Mathf.Lerp(-hw + 1.2f, hw - 1.2f, i / 5f);
                GreyboxKit.LocalBlock(root, $"Lamp_{i}", new Vector3(x, trussH - 0.35f, hd - 0.4f), new Vector3(0.28f, 0.4f, 0.28f), black, collider: false);
                GreyboxKit.LocalBlock(root, $"Lamp_{i}_Lens", new Vector3(x, trussH - 0.56f, hd - 0.4f), new Vector3(0.22f, 0.03f, 0.22f), lamp, collider: false);
            }
            // Speakers at the front corners, an amp and a keyboard at the back.
            foreach (float sx in new[] { -1f, 1f })
            {
                GreyboxKit.LocalBlock(root, sx < 0 ? "Speaker_L" : "Speaker_R", new Vector3(sx * (hw - 0.6f), DeckHeight + 0.75f, hd - 0.6f), new Vector3(0.75f, 1.5f, 0.6f), black);
            }
            GreyboxKit.LocalBlock(root, "Amp", new Vector3(-2.2f, DeckHeight + 0.4f, -hd + 1.0f), new Vector3(1.0f, 0.8f, 0.5f), black);
            GreyboxKit.LocalBlock(root, "Keyboard", new Vector3(2.0f, DeckHeight + 0.85f, -hd + 1.3f), new Vector3(1.3f, 0.08f, 0.35f), black, collider: false);
            GreyboxKit.LocalBlock(root, "Keyboard_Stand", new Vector3(2.0f, DeckHeight + 0.42f, -hd + 1.3f), new Vector3(0.9f, 0.8f, 0.06f), metal, collider: false);

            // Microphone (dubbing club spot) at stage right.
            var mic = new Vector3(hw - 1.8f, DeckHeight, hd - 1.4f);
            GreyboxKit.LocalBlock(root, "Mic_Base", mic + new Vector3(0f, 0.02f, 0f), new Vector3(0.35f, 0.04f, 0.35f), black, collider: false);
            GreyboxKit.LocalBlock(root, "Mic_Pole", mic + new Vector3(0f, 0.75f, 0f), new Vector3(0.03f, 1.5f, 0.03f), metal, collider: false);
            GreyboxKit.LocalBlock(root, "Mic_Head", mic + new Vector3(0f, 1.55f, 0.08f), new Vector3(0.07f, 0.07f, 0.16f), black, collider: false);

            placed.bandSpot = Spot(root, "ClubSpot_Band", new Vector3(-0.8f, DeckHeight, 0.2f));
            placed.dubSpot = Spot(root, "ClubSpot_Dub", mic + new Vector3(0f, 0f, 0.6f));
        }

        static Transform Spot(Transform root, string name, Vector3 local)
        {
            var t = new GameObject(name).transform;
            t.SetParent(root, false);
            t.localPosition = local;
            return t;
        }

        /// <summary>Add the two club interactables (needs the gameplay systems: runner, save).</summary>
        public static void Wire(Placed placed, CampusGameplayBuilder.Result systems)
        {
            var config = GreyboxKit.LoadOrCreate<ClubConfig>(GreyboxKit.Root + "/Data/Interactions/ClubConfig.asset");
            var game = AssetDatabase.LoadAssetAtPath<MiniGameDefinition>(CampusRx.Editor.MiniGames.RhythmSceneBuilder.DefinitionPath);
            if (game == null)
                Debug.LogWarning("[Campus Rx] Rhythm.asset not found: run Campus Rx/Mini Games/Build Rhythm Scene, then rebuild the campus.");
            var runner = systems.systems.GetComponent<MiniGameRunner>();
            var save = systems.systems.GetComponent<CampusRx.Core.SaveService>();
            foreach (var (spot, club) in new[] { (placed.bandSpot, "band"), (placed.dubSpot, "dub") })
            {
                var stage = spot.gameObject.AddComponent<ClubStage>();
                CampusStage2Content.SetString(stage, "clubId", club);
                GreyboxKit.SetRef(stage, "config", config);
                GreyboxKit.SetRef(stage, "runner", runner);
                GreyboxKit.SetRef(stage, "game", game);
                GreyboxKit.SetRef(stage, "save", save);
            }
            // Phone-map label at the audience side of the stage.
            var mapPoint = new GameObject("MapPlace_ClubStage").transform;
            mapPoint.SetParent(placed.root, false);
            mapPoint.localPosition = new Vector3(0f, 0f, 6f);
            MapPlaces.Add(systems, "club_stage", mapPoint);
        }
    }
}
