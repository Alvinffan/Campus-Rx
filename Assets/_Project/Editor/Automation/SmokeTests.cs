using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using CampusRx.Core;
using UnityEditor;
using UnityEngine;

namespace CampusRx.Editor.Automation
{
    /// <summary>
    /// Quick editor-side checks, runnable from the menu or EditorBridge ("call CampusRx.Editor.Automation.SmokeTests.RunAll").
    /// Each returns a short report; problems are logged as errors so the bridge counts them.
    /// </summary>
    public static class SmokeTests
    {
        const string ScriptsDir = GreyboxKit.Root + "/Scripts";
        const string LocalizationDir = GreyboxKit.Root + "/Localization";

        [MenuItem("Campus Rx/Checks/Run Smoke Tests")]
        public static void RunAllMenu() => Debug.Log("[Smoke] " + RunAll());

        public static string RunAll() => TimeLogic() + " | " + LocalizationAudit();

        public static string TimeLogic()
        {
            int failures = 0;
            void Check(bool ok, string what)
            {
                if (ok)
                    return;
                failures++;
                Debug.LogError($"[Smoke] TimeLogic failed: {what}");
            }

            var t = new GameTime(0, 7 * 60);
            Check(t.Weekday == Weekday.Monday && t.Hour == 7 && t.Minute == 0, "day 0 07:00 is Monday 07:00");
            Check(t.Next(7 * 60) == new GameTime(1, 7 * 60), "Next(07:00) at 07:00 is tomorrow");
            Check(t.Next(8 * 60) == new GameTime(0, 8 * 60), "Next(08:00) at 07:00 is today");
            Check(new GameTime(6, 0).AddMinutes(GameTime.MinutesPerDay).Weekday == Weekday.Monday, "Sunday + 1 day is Monday");
            Check(new GameTime(7, 0).Week == 2, "day 7 is week 2");

            var schedule = ScriptableObject.CreateInstance<ClassSchedule>();
            Check(schedule.TryGetNext(t, out var next, out var at) && at == new GameTime(0, 8 * 60) && next.courseId == "pharmacology",
                "Monday 07:00: next class is pharmacology at 08:00");
            Check(schedule.TryGetCurrent(new GameTime(0, 8 * 60 + 30), out var cur) && cur.courseId == "pharmacology", "Monday 08:30: in pharmacology");
            Check(!schedule.TryGetCurrent(new GameTime(0, 9 * 60 + 40), out _), "class end is exclusive");
            Check(schedule.TryGetNext(new GameTime(4, 20 * 60), out var monday, out var mondayAt) && mondayAt.Weekday == Weekday.Monday && mondayAt.Day == 7,
                "Friday evening: next class is next Monday");
            Object.DestroyImmediate(schedule);

            var config = ScriptableObject.CreateInstance<TimeConfig>();
            var periods = config.periods;
            for (int i = 1; i < periods.Length; i++)
                Check(periods[i].start.Minutes > periods[i - 1].start.Minutes, $"periods sorted at {periods[i].id}");
            Object.DestroyImmediate(config);

            return failures == 0 ? "TimeLogic OK" : $"TimeLogic: {failures} failure(s)";
        }

        /// <summary>
        /// Every localization key referenced in code (Loc.Get / Toast / PromptKey / *Key string literals)
        /// or in config assets (nameKey fields) must exist in a CSV, with text for every language.
        /// </summary>
        public static string LocalizationAudit()
        {
            // Load tables.
            var tables = AssetDatabase.FindAssets("t:TextAsset", new[] { LocalizationDir })
                .Select(AssetDatabase.GUIDToAssetPath).Where(p => p.EndsWith(".csv")).ToList();
            var keys = new Dictionary<string, string[]>();
            string[] header = null;
            var problems = new List<string>();
            foreach (var path in tables)
            {
                var lines = File.ReadAllLines(path);
                if (lines.Length == 0)
                    continue;
                var h = SplitCsvLine(lines[0]);
                header ??= h;
                if (!h.SequenceEqual(header))
                    problems.Add($"{Path.GetFileName(path)} header differs: {string.Join(",", h)}");
                foreach (var line in lines.Skip(1))
                {
                    if (string.IsNullOrWhiteSpace(line) || line.StartsWith("#"))
                        continue;
                    var cells = SplitCsvLine(line);
                    if (keys.ContainsKey(cells[0]))
                        problems.Add($"duplicate key {cells[0]} ({Path.GetFileName(path)})");
                    keys[cells[0]] = cells;
                    for (int c = 1; c < h.Length; c++)
                        if (c >= cells.Length || string.IsNullOrWhiteSpace(cells[c]))
                            problems.Add($"{cells[0]} has no {h[c]} text ({Path.GetFileName(path)})");
                }
            }

            // Keys referenced in code.
            var used = new HashSet<string>();
            var patterns = new[]
            {
                new Regex(@"Loc\.(?:Get|Has)\(\s*""([a-z0-9_.]+)"""),
                new Regex(@"\.Toast\(\s*""([a-z0-9_.]+)"""),
                new Regex(@"Toast\(\s*""([a-z0-9_.]+)"""),
                new Regex(@"(?:Key|key)\s*(?:=>|=)\s*""([a-z0-9_]+\.[a-z0-9_.]+)"""),
                new Regex(@"""([a-z0-9_]+\.[a-z0-9_.]+)""\s*\)?\s*;\s*//\s*loc"),
            };
            foreach (var file in Directory.GetFiles(ScriptsDir, "*.cs", SearchOption.AllDirectories))
            {
                // Ignore comments (doc examples) and PlayerPrefs keys.
                string text = string.Join("\n", File.ReadAllLines(file)
                    .Where(l => !l.TrimStart().StartsWith("//") && !l.Contains("PrefKey")));
                foreach (var re in patterns)
                    foreach (Match m in re.Matches(text))
                        used.Add(m.Groups[1].Value);
            }
            // Keys referenced by config assets (any serialized field ending in Key).
            foreach (var guid in AssetDatabase.FindAssets("t:ScriptableObject", new[] { GreyboxKit.Root + "/Data" }))
            {
                var asset = AssetDatabase.LoadAssetAtPath<ScriptableObject>(AssetDatabase.GUIDToAssetPath(guid));
                if (asset == null)
                    continue;
                var it = new SerializedObject(asset).GetIterator();
                while (it.Next(true))
                    if (it.propertyType == SerializedPropertyType.String && it.name.EndsWith("Key") && !string.IsNullOrEmpty(it.stringValue))
                        used.Add(it.stringValue);
            }
            foreach (var key in used.OrderBy(k => k))
                if (!keys.ContainsKey(key) && !key.EndsWith("."))
                    problems.Add($"missing key: {key}");

            foreach (var p in problems)
                Debug.LogError($"[Smoke] Localization: {p}");
            var sb = new StringBuilder($"Localization: {keys.Count} keys in {tables.Count} tables, {used.Count} referenced");
            sb.Append(problems.Count == 0 ? ", OK" : $", {problems.Count} problem(s)");
            return sb.ToString();
        }

        static string[] SplitCsvLine(string line)
        {
            var cells = new List<string>();
            var field = new StringBuilder();
            bool quoted = false;
            for (int i = 0; i < line.Length; i++)
            {
                char ch = line[i];
                if (quoted)
                {
                    if (ch == '"' && i + 1 < line.Length && line[i + 1] == '"') { field.Append('"'); i++; }
                    else if (ch == '"') quoted = false;
                    else field.Append(ch);
                }
                else if (ch == '"') quoted = true;
                else if (ch == ',') { cells.Add(field.ToString()); field.Clear(); }
                else field.Append(ch);
            }
            cells.Add(field.ToString());
            return cells.Select(c => c.Trim()).ToArray();
        }
    }
}
