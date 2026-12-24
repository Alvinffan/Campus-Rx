using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CampusRx.Editor.Automation
{
    /// <summary>
    /// Lets a command-line agent (e.g. Claude Code) drive the open editor without clicking:
    /// write commands to Temp/EditorBridge/cmd.txt, read the outcome from Temp/EditorBridge/result.txt.
    /// Editor-only; Temp/ is never committed or built.
    ///
    /// Commands, one per line, run in order:
    ///   refresh                     AssetDatabase.Refresh (compiles changed scripts)
    ///   menu Campus Rx/Stage 1/...   run a menu item with confirmation dialogs auto-accepted
    ///   open Assets/.../X.unity      open a scene
    ///   play 20                     enter Play Mode for 20 s, then report errors/exceptions logged meanwhile
    ///   playtest 30                 like play, but runs PlaySmokeTest (plays through a school day) in the scene
    ///   perftest 90                 like play, but runs PerfProbe (frame time / batches at typical spots → perf.txt)
    ///   call Namespace.Type.Method  call a public static method (string return value is reported)
    /// </summary>
    [InitializeOnLoad]
    internal static class EditorBridge
    {
        const string Dir = "Temp/EditorBridge";
        static readonly string CmdPath = Path.Combine(Dir, "cmd.txt");
        static readonly string ResultPath = Path.Combine(Dir, "result.txt");

        const string ReportKey = "CampusRx.EditorBridge.Report";
        const string ContinueKey = "CampusRx.EditorBridge.Continue";

        static readonly Queue<string> Pending = new Queue<string>();
        static readonly List<string> CapturedErrors = new List<string>();
        static double nextPoll;
        static double playUntil = -1;
        static bool capturing;

        static bool playTestPending;
        static bool perfTestPending;
        static bool trailerPending;

        static EditorBridge()
        {
            EditorApplication.update += Tick;
            EditorApplication.playModeStateChanged += state =>
            {
                if (state == PlayModeStateChange.EnteredEditMode)
                {
                    CampusRx.UI.TitleScreen.AutomationSkip = false; // the next manual Play shows the title screen again
                    PlaySmokeTest.RestoreSaveBackup();               // the "newgame" section deletes the save; put it back
                }
                if (state != PlayModeStateChange.EnteredPlayMode)
                    return;
                if ((trailerPending || playTestPending || perfTestPending) && EditorApplication.isPaused)
                {
                    Debug.Log("[Campus Rx] EditorBridge: the editor was paused; unpausing for the automated run.");
                    EditorApplication.isPaused = false;
                }
                if (playTestPending)
                {
                    playTestPending = false;
                    PlaySmokeTest.Start();
                }
                if (trailerPending)
                {
                    trailerPending = false;
                    CampusRx.Automation.TrailerRecorder.Begin(Path.GetFullPath("Recordings/frames"));
                }
                if (perfTestPending)
                {
                    perfTestPending = false;
                    PerfProbe.Start();
                }
            };
        }

        /// <summary>Touch this file to leave play mode (works while playing, unlike cmd.txt).</summary>
        const string StopPath = "Temp/EditorBridge/stop";

        /// <summary>"playing" or "idle", rewritten when it changes, so scripts know when cmd.txt will be ignored.</summary>
        const string StatePath = "Temp/EditorBridge/state.txt";
        static int lastState = -1;

        static void Tick()
        {
            int state = EditorApplication.isPlaying ? 1 : 0;
            if (state != lastState)
            {
                lastState = state;
                try { Directory.CreateDirectory(Dir); File.WriteAllText(StatePath, state == 1 ? "playing" : "idle"); } catch (IOException) { }
            }
            if (EditorApplication.isPlaying && File.Exists(StopPath))
            {
                try { File.Delete(StopPath); } catch (IOException) { }
                Debug.Log("[Campus Rx] EditorBridge: stop file found, leaving play mode.");
                EditorApplication.isPlaying = false;
                if (playUntil > 0) playUntil = EditorApplication.timeSinceStartup; // finish the play / playtest now
                return;
            }
            if (playUntil > 0)
            {
                if (EditorApplication.timeSinceStartup < playUntil)
                    return;
                playUntil = -1;
                EditorApplication.isPlaying = false;
                StopCapture("play");
                if (Pending.Count == 0)
                    Finish();
                return;
            }
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating)
                return;

            if (Pending.Count > 0)
            {
                RunNext();
                return;
            }

            if (EditorApplication.timeSinceStartup < nextPoll)
                return;
            nextPoll = EditorApplication.timeSinceStartup + 1.0;
            if (!File.Exists(CmdPath))
                return;

            string[] lines;
            try
            {
                lines = File.ReadAllLines(CmdPath);
                File.Delete(CmdPath);
            }
            catch (IOException)
            {
                return; // still being written; try next poll
            }
            if (!SessionState.GetBool(ContinueKey, false))
                SessionState.SetString(ReportKey, $"# started {DateTime.Now:HH:mm:ss}\n");
            SessionState.SetBool(ContinueKey, false);
            foreach (var line in lines.Select(l => l.Trim()).Where(l => l.Length > 0 && !l.StartsWith("#")))
                Pending.Enqueue(line);
            if (Pending.Count == 0)
                Finish();
        }

        static void RunNext()
        {
            string line = Pending.Dequeue();
            int space = line.IndexOf(' ');
            string verb = space < 0 ? line : line.Substring(0, space);
            string arg = space < 0 ? "" : line.Substring(space + 1).Trim();
            try
            {
                switch (verb)
                {
                    case "refresh":
                        Append("refresh: ok");
                        // A recompile reloads the domain and wipes this queue: park the rest in cmd.txt.
                        if (Pending.Count > 0)
                        {
                            Directory.CreateDirectory(Dir);
                            File.WriteAllLines(CmdPath, Pending.ToArray());
                            Pending.Clear();
                            SessionState.SetBool(ContinueKey, true);
                            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                            return;
                        }
                        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                        break;
                    case "menu":
                        StartCapture();
                        GreyboxKit.Unattended = true;
                        bool ran = EditorApplication.ExecuteMenuItem(arg);
                        GreyboxKit.Unattended = false;
                        StopCapture($"menu {arg}" + (ran ? "" : " (menu item not found)"));
                        break;
                    case "open":
                        EditorSceneManager.OpenScene(arg, OpenSceneMode.Single);
                        Append($"open {arg}: ok");
                        break;
                    case "play":
                        float seconds = float.TryParse(arg, out var s) ? s : 10f;
                        StartCapture();
                        playUntil = EditorApplication.timeSinceStartup + seconds + 2.0; // + time to enter play mode
                        CampusRx.UI.TitleScreen.AutomationSkip = true; // automated runs go straight into the game
                        EditorApplication.isPlaying = true;
                        return; // Finish() runs after play stops
                    case "playtest":
                        // "playtest <seconds> [section,section]": optional sections run only those (PlaySmokeTest.RunOnly).
                        var testArgs = (arg ?? "").Split(new[] { ' ' }, 2, StringSplitOptions.RemoveEmptyEntries);
                        float testSeconds = testArgs.Length > 0 && float.TryParse(testArgs[0], out var ts) ? ts : 30f;
                        PlaySmokeTest.OnlySections = testArgs.Length > 1 ? testArgs[1].Split(',') : null;
                        StartCapture();
                        playTestPending = true;
                        playUntil = EditorApplication.timeSinceStartup + testSeconds + 2.0;
                        CampusRx.UI.TitleScreen.AutomationSkip = true; // automated runs go straight into the game
                        EditorApplication.isPlaying = true;
                        return;
                    case "trailer":
                        // "trailer <max seconds> [shot,shot]": promo footage frames into Recordings/frames (TrailerRecorder).
                        var trArgs = (arg ?? "").Split(new[] { ' ' }, 2, StringSplitOptions.RemoveEmptyEntries);
                        float trSeconds = trArgs.Length > 0 && float.TryParse(trArgs[0], out var trs) ? trs : 3600f;
                        string trOnly = trArgs.Length > 1 ? trArgs[1].Trim() : null;
                        CampusRx.Automation.TrailerRecorder.StillsOnly = trOnly != null && trOnly.StartsWith("stills");
                        if (CampusRx.Automation.TrailerRecorder.StillsOnly) trOnly = trOnly.Length > 7 ? trOnly.Substring(7) : null; // "stills" or "stills:shot,shot"
                        CampusRx.Automation.TrailerRecorder.Only = string.IsNullOrEmpty(trOnly) ? null : trOnly;
                        StartCapture();
                        trailerPending = true;
                        playUntil = EditorApplication.timeSinceStartup + trSeconds + 2.0;
                        CampusRx.UI.TitleScreen.AutomationSkip = true; // automated runs go straight into the game
                        EditorApplication.isPlaying = true;
                        return;
                    case "perftest":
                        float perfSeconds = float.TryParse(arg, out var ps) ? ps : 90f;
                        StartCapture();
                        perfTestPending = true;
                        playUntil = EditorApplication.timeSinceStartup + perfSeconds + 2.0;
                        CampusRx.UI.TitleScreen.AutomationSkip = true; // automated runs go straight into the game
                        EditorApplication.isPlaying = true;
                        return;
                    case "call":
                        StartCapture();
                        object value = CallStatic(arg);
                        StopCapture($"call {arg}" + (value != null ? $" -> {value}" : ""));
                        break;
                    default:
                        Append($"unknown command: {line}");
                        break;
                }
            }
            catch (Exception e)
            {
                GreyboxKit.Unattended = false;
                if (capturing)
                    StopCapture(line);
                Append($"{line}: EXCEPTION {e.GetType().Name}: {e.Message}\n{e.StackTrace}");
            }
            if (Pending.Count == 0 && playUntil < 0)
                Finish();
        }

        static object CallStatic(string fullName)
        {
            int dot = fullName.LastIndexOf('.');
            string typeName = fullName.Substring(0, dot), methodName = fullName.Substring(dot + 1);
            var type = AppDomain.CurrentDomain.GetAssemblies()
                .Select(a => a.GetType(typeName, false))
                .FirstOrDefault(t => t != null);
            if (type == null)
                throw new ArgumentException($"type not found: {typeName}");
            var method = type.GetMethod(methodName, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static, null, Type.EmptyTypes, null);
            if (method == null)
                throw new ArgumentException($"static method not found: {fullName}");
            return method.Invoke(null, null);
        }

        static void StartCapture()
        {
            CapturedErrors.Clear();
            if (!capturing)
                Application.logMessageReceived += OnLog;
            capturing = true;
        }

        static void StopCapture(string label)
        {
            if (capturing)
                Application.logMessageReceived -= OnLog;
            capturing = false;
            Append(CapturedErrors.Count == 0
                ? $"{label}: ok"
                : $"{label}: {CapturedErrors.Count} error(s)\n" + string.Join("\n", CapturedErrors.Take(30)));
        }

        static void Append(string line) =>
            SessionState.SetString(ReportKey, SessionState.GetString(ReportKey, "") + line + "\n");

        static void OnLog(string message, string stackTrace, LogType type)
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
                CapturedErrors.Add($"  [{type}] {message}\n    {stackTrace?.Split('\n').FirstOrDefault()}");
            else if (message.StartsWith("[Campus Rx]") || message.StartsWith("[Smoke]"))
                Append("  log: " + message);
        }

        static void Finish()
        {
            Append($"# finished {DateTime.Now:HH:mm:ss}");
            Directory.CreateDirectory(Dir);
            File.WriteAllText(ResultPath, SessionState.GetString(ReportKey, ""));
            SessionState.SetString(ReportKey, "");
        }
    }
}
