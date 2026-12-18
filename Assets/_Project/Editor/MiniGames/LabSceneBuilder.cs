using CampusRx.MiniGames.Lab;
using UnityEditor;
using UnityEngine;

namespace CampusRx.Editor.MiniGames
{
    /// <summary>
    /// Menu: Campus Rx > Mini Games > Build Lab Scene. Generates Scenes/MiniGames/Lab.unity with the
    /// <see cref="LabController"/>, Data/MiniGames/Lab/LabConfig.asset (experiments seeded only when the list is
    /// empty, so Inspector edits stay) and the definition. Lab benches in 博济实验楼 run it during lab classes.
    /// Text: Localization/lab.csv.
    /// </summary>
    public static class LabSceneBuilder
    {
        public const string GameId = "lab_experiment";
        public const string ScenePath = GreyboxKit.Root + "/Scenes/MiniGames/Lab.unity";
        public const string DataDir = GreyboxKit.Root + "/Data/MiniGames/Lab";
        public const string DefinitionPath = DataDir + "/LabExperiment.asset";
        public const string ConfigPath = DataDir + "/LabConfig.asset";

        [MenuItem("Campus Rx/Mini Games/Build Lab Scene")]
        public static void Build()
        {
            var config = GreyboxKit.LoadOrCreate<LabConfig>(ConfigPath);
            if (config.experiments == null || config.experiments.Length == 0)
            {
                config.experiments = Seed();
                EditorUtility.SetDirty(config);
                AssetDatabase.SaveAssets();
            }
            else
            {
                // Experiments added to the code later are appended once (by id); Inspector edits to the others stay.
                var list = new System.Collections.Generic.List<LabExperiment>(config.experiments);
                foreach (var e in Seed())
                    if (list.TrueForAll(x => x == null || x.id != e.id)) list.Add(e);
                if (list.Count != config.experiments.Length)
                {
                    config.experiments = list.ToArray();
                    EditorUtility.SetDirty(config);
                    AssetDatabase.SaveAssets();
                }
            }
            MiniGameSceneKit.Build<LabController>(ScenePath, "LabExperiment", DefinitionPath, GameId, "minigame.lab_experiment.name",
                c => GreyboxKit.SetRef(c, "config", GreyboxKit.LoadOrCreate<LabConfig>(ConfigPath))); // reload: NewScene unloads assets
            Debug.Log("[Campus Rx] Lab scene built.");
        }

        /// <summary>Re-seed the experiments from code (overwrites Inspector edits).</summary>
        [MenuItem("Campus Rx/Mini Games/Reset Lab Experiments To Defaults")]
        public static void ResetExperiments()
        {
            var config = GreyboxKit.LoadOrCreate<LabConfig>(ConfigPath);
            config.experiments = Seed();
            EditorUtility.SetDirty(config);
            AssetDatabase.SaveAssets();
        }

        const string Course = "pharmaceutics_lab";
        const string PharmacologyCourse = "pharmacology_lab";

        static LabExperiment[] Seed() => new[]
        {
            new LabExperiment
            {
                id = "saline", courseId = Course, titleKey = "lab.saline.title", introKey = "lab.saline.intro",
                steps = new[]
                {
                    Measure("lab.saline.weigh", "lab.unit_g", max: 2f, target: 0.90f, tol: 0.02f, ok: 0.06f, slow: 0.12f, fast: 0.8f, decimals: 2),
                    Choose("lab.saline.dissolve", 0, "lab.saline.dissolve.explain", "lab.saline.dissolve.a", "lab.saline.dissolve.b", "lab.saline.dissolve.c"),
                    Measure("lab.saline.fill", "lab.unit_ml", max: 120f, target: 100f, tol: 0.8f, ok: 3f, slow: 3f, fast: 30f, decimals: 1),
                    Choose("lab.saline.mix", 1, "lab.saline.mix.explain", "lab.saline.mix.a", "lab.saline.mix.b", "lab.saline.mix.c"),
                },
            },
            new LabExperiment
            {
                id = "titration", courseId = Course, titleKey = "lab.titr.title", introKey = "lab.titr.intro",
                steps = new[]
                {
                    Choose("lab.titr.indicator", 1, "lab.titr.indicator.explain", "lab.titr.indicator.a", "lab.titr.indicator.b", "lab.titr.indicator.c"),
                    Cue(Measure("lab.titr.drip", "lab.unit_ml", max: 40f, target: 22.40f, tol: 0.10f, ok: 0.5f, slow: 0.3f, fast: 6f, decimals: 2), 19f),
                    Choose("lab.titr.read", 0, "lab.titr.read.explain", "lab.titr.read.a", "lab.titr.read.b", "lab.titr.read.c"),
                },
            },
            new LabExperiment
            {
                id = "tlc", courseId = Course, titleKey = "lab.tlc.title", introKey = "lab.tlc.intro",
                steps = new[]
                {
                    Choose("lab.tlc.spot", 0, "lab.tlc.spot.explain", "lab.tlc.spot.a", "lab.tlc.spot.b", "lab.tlc.spot.c"),
                    Measure("lab.tlc.develop", "lab.unit_cm", max: 10f, target: 8.0f, tol: 0.15f, ok: 0.5f, slow: 0.25f, fast: 1.5f, decimals: 1),
                    Choose("lab.tlc.view", 1, "lab.tlc.view.explain", "lab.tlc.view.a", "lab.tlc.view.b", "lab.tlc.view.c"),
                },
            },
            // 药理学实验: mouse oral gavage, done on a simulation model (teaching procedure only, no harm shown).
            new LabExperiment
            {
                id = "gavage", courseId = PharmacologyCourse, titleKey = "lab.gav.title", introKey = "lab.gav.intro",
                steps = new[]
                {
                    Choose("lab.gav.prep", 2, "lab.gav.prep.explain", "lab.gav.prep.a", "lab.gav.prep.b", "lab.gav.prep.c"),
                    Choose("lab.gav.hold", 0, "lab.gav.hold.explain", "lab.gav.hold.a", "lab.gav.hold.b", "lab.gav.hold.c"),
                    Measure("lab.gav.weigh", "lab.unit_g", max: 40f, target: 22.0f, tol: 0.3f, ok: 1.0f, slow: 0.8f, fast: 8f, decimals: 1),
                    Measure("lab.gav.dose", "lab.unit_ml", max: 1f, target: 0.22f, tol: 0.01f, ok: 0.04f, slow: 0.03f, fast: 0.25f, decimals: 2),
                    Choose("lab.gav.insert", 1, "lab.gav.insert.explain", "lab.gav.insert.a", "lab.gav.insert.b", "lab.gav.insert.c"),
                    Choose("lab.gav.after", 0, "lab.gav.after.explain", "lab.gav.after.a", "lab.gav.after.b", "lab.gav.after.c"),
                },
            },
        };

        static LabStep Measure(string prompt, string unit, float max, float target, float tol, float ok, float slow, float fast, int decimals) =>
            new LabStep
            {
                kind = LabStepKind.Measure, promptKey = prompt, unitKey = unit, max = max, target = target,
                tolerance = tol, okTolerance = ok, rateSlow = slow, rateFast = fast, decimals = decimals, showTarget = true,
            };

        static LabStep Cue(LabStep s, float from)
        {
            s.colorCue = true;
            s.cueFrom = from;
            s.showTarget = false;
            return s;
        }

        static LabStep Choose(string prompt, int correct, string explain, params string[] options) =>
            new LabStep { kind = LabStepKind.Choose, promptKey = prompt, optionKeys = options, correctIndex = correct, explainKey = explain };
    }
}
