using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace CampusRx.Editor.Automation
{
    /// <summary>
    /// One-click Windows (Steam) build: menu Campus Rx → Build → Windows 64-bit, or EditorBridge
    /// `call CampusRx.Editor.Automation.BuildWindows.Build`. Output: Builds/Windows/CampusRx.exe (folder not in Git).
    /// Needs the Windows Build Support module in Unity Hub; the result is written to Builds/Windows/build_report.txt.
    /// </summary>
    public static class BuildWindows
    {
        const string OutDir = "Builds/Windows";

        [MenuItem("Campus Rx/Build/Windows 64-bit")]
        public static void BuildMenu() => Build();

        public static string Build()
        {
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone, BuildTarget.StandaloneWindows64))
            {
                const string msg = "Windows Build Support is not installed: Unity Hub → Installs → 6000.7.1f1 → Add modules → Windows Build Support (Mono).";
                Debug.LogError("[Campus Rx] " + msg);
                return msg;
            }
            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled && File.Exists(s.path) && !s.path.Contains("SampleScene") && !s.path.Contains("Stage0"))
                .Select(s => s.path).ToArray();
            int campus = System.Array.FindIndex(scenes, s => s.EndsWith("/Campus.unity"));
            if (campus < 0) return "Campus.unity is not in the build settings.";
            if (campus > 0) { (scenes[0], scenes[campus]) = (scenes[campus], scenes[0]); } // the game starts in the campus

            Directory.CreateDirectory(OutDir);
            // productName / companyName are left alone: they decide Application.persistentDataPath (where saves live).
            PlayerSettings.runInBackground = true;
            var options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = Path.Combine(OutDir, "CampusRx.exe"),
                target = BuildTarget.StandaloneWindows64,
                targetGroup = BuildTargetGroup.Standalone,
                options = BuildOptions.None,
            };
            var report = BuildPipeline.BuildPlayer(options);
            var s = report.summary;
            string text = $"Windows build: {s.result}, {s.totalSize / (1024f * 1024f):0} MB, {s.totalTime.TotalMinutes:0.0} min, {s.totalErrors} errors, {s.totalWarnings} warnings\n" +
                          $"Output: {Path.GetFullPath(options.locationPathName)}\nScenes:\n  " + string.Join("\n  ", scenes);
            foreach (var step in report.steps)
                foreach (var m in step.messages)
                    if (m.type == LogType.Error || m.type == LogType.Exception) text += $"\nERROR [{step.name}] {m.content}";
            File.WriteAllText(Path.Combine(OutDir, "build_report.txt"), text);
            Debug.Log("[Campus Rx] " + text);
            return s.result == BuildResult.Succeeded ? "OK " + text : "FAILED " + text;
        }
    }
}
