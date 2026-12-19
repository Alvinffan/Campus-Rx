using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using CampusRx.Core;
using Unity.Profiling;
using UnityEngine;

namespace CampusRx.Editor.Automation
{
    /// <summary>
    /// Performance probe (EditorBridge <c>perftest 90</c>): in Play Mode, stands the player at typical spots
    /// (dorm, library, lake, canteen, classroom, sports ground, gate at night), turns the view through four
    /// directions and samples PlayerLoop / main-thread time, batches, SetPass calls, triangles and GC
    /// allocation per frame. Writes a table to the log and Temp/EditorBridge/perf.txt, plus scene counts.
    /// Editor numbers are pessimistic (editor overhead) but good for spotting hot spots and comparing runs.
    /// </summary>
    internal sealed class PerfProbe
    {
        GameSession session;
        readonly Stack<IEnumerator> stack = new Stack<IEnumerator>();
        double resumeAt;
        readonly StringBuilder report = new StringBuilder();

        ProfilerRecorder playerLoop, mainThread, batches, setPass, tris, gcAlloc, drawCalls;

        public static void Start()
        {
            Application.runInBackground = true;
            Debug.Log("[Campus Rx] Perf probe started.");
            var probe = new PerfProbe();
            probe.stack.Push(probe.Run());
            UnityEditor.EditorApplication.update += probe.Step;
        }

        void Step()
        {
            if (!Application.isPlaying || stack.Count == 0)
            {
                UnityEditor.EditorApplication.update -= Step;
                Dispose();
                return;
            }
            if (UnityEditor.EditorApplication.timeSinceStartup < resumeAt)
                return;
            var top = stack.Peek();
            bool more;
            try { more = top.MoveNext(); }
            catch (System.Exception e)
            {
                Debug.LogError($"[Campus Rx] Perf probe failed: {e}");
                stack.Clear();
                return;
            }
            if (!more) { stack.Pop(); return; }
            if (top.Current is IEnumerator nested) stack.Push(nested);
            else if (top.Current is float seconds) resumeAt = UnityEditor.EditorApplication.timeSinceStartup + seconds;
        }

        void Dispose()
        {
            playerLoop.Dispose(); mainThread.Dispose(); batches.Dispose(); setPass.Dispose();
            tris.Dispose(); gcAlloc.Dispose(); drawCalls.Dispose();
        }

        IEnumerator Run()
        {
            yield return 3f;
            session = Object.FindAnyObjectByType<GameSession>();
            if (session == null)
            {
                Debug.LogError("[Campus Rx] Perf probe: no GameSession (open Campus.unity).");
                yield break;
            }
            playerLoop = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "PlayerLoop", 600);
            mainThread = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "Main Thread", 600);
            batches = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Batches Count", 600);
            setPass = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count", 600);
            drawCalls = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count", 600);
            tris = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count", 600);
            gcAlloc = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame", 600);

            SceneCounts();
            Debug.Log("[Campus Rx] Perf probe: scene counted, sampling spots.");
            report.AppendLine($"{"spot",-22} {"loop ms",8} {"p95",6} {"main",6} {"batch",6} {"setpass",7} {"draws",6} {"tris k",7} {"GC B/f",7}");

            session.Clock.SetTime(new GameTime(session.Clock.Now.Day, 10 * 60));
            yield return 1f;
            foreach (var (id, inside) in new[] { ("dorm_a", false), ("library", false), ("canteen_1", true), ("teaching", true), ("sports_ground", false), ("club_stage", false), ("lab", false) })
                if (session.Campus.TryGet(id, out var place))
                    yield return Sample(id + (inside ? " (in)" : ""), inside ? place.Inside : place.Entrance, place.transform.position);
            // Wide view across the lake from the library entrance, high up (worst case for draw distance).
            if (session.Campus.TryGet("library", out var lib))
                yield return Sample("library (high)", lib.Entrance + Vector3.up * 25f, lib.transform.position);
            // Night: street lamps on.
            session.Clock.SetTime(new GameTime(session.Clock.Now.Day, 21 * 60));
            yield return 1.5f;
            if (session.Campus.TryGet("gate", out var gate))
                yield return Sample("gate (21:00)", gate.Entrance, gate.transform.position);
            if (session.Campus.TryGet("dorm_a", out var dorm))
                yield return Sample("dorm_a (21:00)", dorm.Entrance, dorm.transform.position);

            // Write the frame table now: the GC hunt below is slow and may outlast the play time.
            System.IO.File.WriteAllText("Temp/EditorBridge/perf.txt", report + "(GC hunt still running...)\n");
            yield return GcHunt();

            string text = report.ToString();
            Debug.Log("[Campus Rx] Perf probe results:\n" + text);
            System.IO.File.WriteAllText("Temp/EditorBridge/perf.txt", text);
            UnityEditor.EditorApplication.isPlaying = false;
        }

        long worstGc = -1;
        Vector3 worstGcSpot;
        string worstGcLabel = "?";

        IEnumerator Sample(string label, Vector3 at, Vector3 lookAt)
        {
            var loop = new List<double>();
            var main = new List<double>();
            long b = 0, sp = 0, dc = 0, tr = 0, gc = 0;
            int n = 0;
            Vector3 to = lookAt - at; to.y = 0f;
            float baseYaw = to.sqrMagnitude > 0.01f ? Quaternion.LookRotation(to).eulerAngles.y : 0f;
            for (int dir = 0; dir < 4; dir++)
            {
                session.TeleportPlayer(at + Vector3.up * 0.05f, baseYaw + dir * 90f);
                yield return 0.8f; // let streaming, LOD and the camera settle
                for (int f = 0; f < 30; f++)
                {
                    yield return 0.02f;
                    if (playerLoop.Valid && playerLoop.LastValue > 0) loop.Add(playerLoop.LastValue * 1e-6);
                    if (mainThread.Valid && mainThread.LastValue > 0) main.Add(mainThread.LastValue * 1e-6);
                    b = System.Math.Max(b, batches.LastValue);
                    sp = System.Math.Max(sp, setPass.LastValue);
                    dc = System.Math.Max(dc, drawCalls.LastValue);
                    tr = System.Math.Max(tr, tris.LastValue);
                    gc += gcAlloc.LastValue;
                    n++;
                }
            }
            if (dc > 1500) Breakdown(label);
            loop.Sort(); main.Sort();
            double avg = loop.Count > 0 ? loop.Average() : -1, p95 = loop.Count > 0 ? loop[(int)(loop.Count * 0.95f)] : -1;
            double mavg = main.Count > 0 ? main.Average() : -1;
            Debug.Log($"[Campus Rx] Perf probe: sampled {label}.");
            report.AppendLine($"{label,-22} {avg,8:0.0} {p95,6:0.0} {mavg,6:0.0} {b,6} {sp,7} {dc,6} {tr / 1000,7} {gc / System.Math.Max(1, n),7}");
            if (gc / System.Math.Max(1, n) > worstGc) { worstGc = gc / System.Math.Max(1, n); worstGcSpot = at; worstGcLabel = label; }
        }

        /// <summary>Visible renderers (camera frustum, this direction) grouped by the top two levels of their hierarchy.</summary>
        void Breakdown(string label)
        {
            var cam = Camera.main;
            if (cam == null) return;
            var planes = GeometryUtility.CalculateFrustumPlanes(cam);
            var groups = new Dictionary<string, (int count, long tris)>();
            foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude))
            {
                if (r == null || !r.enabled || !GeometryUtility.TestPlanesAABB(planes, r.bounds)) continue;
                var t = r.transform;
                var path = new List<string>();
                while (t != null) { path.Insert(0, t.name); t = t.parent; }
                string key = path.Count > 2 ? path[0] + "/" + path[1] + "/" + path[2] : string.Join("/", path);
                long tri = r.TryGetComponent<MeshFilter>(out var mf) && mf.sharedMesh != null ? mf.sharedMesh.triangles.Length / 3 : 0;
                groups.TryGetValue(key, out var g);
                groups[key] = (g.count + r.sharedMaterials.Length, g.tris + tri);
            }
            report.AppendLine($"  breakdown for {label} (visible renderers x materials, triangles):");
            foreach (var kv in groups.OrderByDescending(x => x.Value.count).Take(10))
                report.AppendLine($"    {kv.Value.count,6}  {kv.Value.tris / 1000,6}k  {kv.Key}");
        }

        /// <summary>Disables each runtime script type in turn and reports how much per-frame GC allocation drops.</summary>
        IEnumerator GcHunt()
        {
            session.Clock.SetTime(new GameTime(session.Clock.Now.Day, 10 * 60));
            session.TeleportPlayer(worstGcSpot + Vector3.up * 0.05f, 0f);
            report.AppendLine($"GC hunt at {worstGcLabel}");
            yield return 1f;
            double baseline = 0;
            yield return MeasureGc(v => baseline = v);
            report.AppendLine($"GC hunt: baseline {baseline:0} B/frame (editor overhead included)");
            var types = Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Exclude)
                .Where(m => m != null && m.enabled && m.GetType().Assembly.GetName().Name == "CampusRx.Runtime")
                .GroupBy(m => m.GetType()).ToList();
            var results = new List<(string, double)>();
            float started = Time.realtimeSinceStartup;
            foreach (var g in types)
            {
                if (g.Key == typeof(GameSession)) continue;
                if (Time.realtimeSinceStartup - started > 150f)
                {
                    report.AppendLine($"    (GC hunt stopped after 150 s, next type was {g.Key.Name}; Time.timeScale {Time.timeScale})");
                    break;
                }
                Debug.Log($"[Campus Rx] Perf probe: GC hunt {g.Key.Name}");
                var list = g.ToList();
                foreach (var m in list) m.enabled = false;
                yield return 0.1f;
                double v = 0;
                yield return MeasureGc(x => v = x);
                foreach (var m in list) if (m != null) m.enabled = true;
                results.Add(($"{g.Key.Name} x{list.Count}", baseline - v));
                yield return 0.1f;
            }
            foreach (var (name, drop) in results.OrderByDescending(r => r.Item2).Take(8))
                report.AppendLine($"    {drop,8:0} B/frame less without {name}");
        }

        IEnumerator MeasureGc(System.Action<double> done)
        {
            long sum = 0; int n = 0;
            for (int f = 0; f < 40; f++)
            {
                yield return 0.02f;
                sum += gcAlloc.LastValue; n++;
            }
            done(sum / (double)n);
        }

        void SceneCounts()
        {
            var renderers = Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude);
            int shadowCasters = renderers.Count(r => r != null && r.enabled && r.shadowCastingMode != UnityEngine.Rendering.ShadowCastingMode.Off);
            long triangles = 0;
            foreach (var mf in Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Exclude))
            {
                // GetComponent + Unity null check: invisible walls keep a MeshFilter whose renderer was removed.
                var r = mf.GetComponent<Renderer>();
                if (mf.sharedMesh == null || r == null || !r.enabled) continue;
                for (int sm = 0; sm < mf.sharedMesh.subMeshCount; sm++) triangles += (long)mf.sharedMesh.GetIndexCount(sm) / 3;
            }
            var lights = Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude);
            int realtime = lights.Count(l => l.enabled && l.lightmapBakeType != LightmapBakeType.Baked);
            int shadowLights = lights.Count(l => l.enabled && l.shadows != LightShadows.None);
            var materials = new HashSet<Material>();
            foreach (var r in renderers) foreach (var m in r.sharedMaterials) if (m != null) materials.Add(m);
            int animators = Object.FindObjectsByType<Animator>(FindObjectsInactive.Exclude).Length;
            int behaviours = Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Exclude).Length;
            report.AppendLine($"Scene: {renderers.Length} renderers ({shadowCasters} cast shadows), {triangles / 1000}k triangles in scene, " +
                              $"{materials.Count} materials, {lights.Length} lights ({realtime} realtime, {shadowLights} with shadows), " +
                              $"{animators} animators, {behaviours} MonoBehaviours.");
            var qs = QualitySettings.renderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset
                     ?? UnityEngine.Rendering.GraphicsSettings.defaultRenderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;
            if (qs != null)
                report.AppendLine($"URP ({qs.name}, quality '{QualitySettings.names[QualitySettings.GetQualityLevel()]}'): shadow distance {qs.shadowDistance}, cascades {qs.shadowCascadeCount}, additional lights {qs.maxAdditionalLightsCount}, " +
                                  $"render scale {qs.renderScale}, MSAA {qs.msaaSampleCount}, SRP batcher {qs.useSRPBatcher}.");
            report.AppendLine($"Screen {Screen.width}x{Screen.height}, vSync {QualitySettings.vSyncCount}, target {Application.targetFrameRate}.");
        }
    }
}
