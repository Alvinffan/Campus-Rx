using System;
using UnityEngine;

namespace CampusRx.MiniGames.Lab
{
    public enum LabStepKind
    {
        /// <summary>Hold to add (powder on the balance, liquid into a flask or burette), then confirm the reading.</summary>
        Measure,
        /// <summary>Pick the right operation out of three.</summary>
        Choose,
    }

    /// <summary>One step of an experiment. Text keys live in Localization/lab.csv.</summary>
    [Serializable]
    public sealed class LabStep
    {
        public LabStepKind kind = LabStepKind.Measure;
        [Tooltip("What the step asks for, e.g. lab.saline.weigh.")]
        public string promptKey;

        [Header("Measure")]
        [Tooltip("Unit label key, e.g. lab.unit_g.")]
        public string unitKey = "lab.unit_g";
        [Tooltip("Full scale of the gauge; going past it spills and ends the step.")]
        public float max = 2f;
        public float target = 0.9f;
        [Tooltip("Within this of the target: perfect (2 points).")]
        public float tolerance = 0.03f;
        [Tooltip("Within this: acceptable (1 point).")]
        public float okTolerance = 0.1f;
        [Tooltip("Units per second at the start of a hold (a tap adds a pinch).")]
        public float rateSlow = 0.15f;
        [Tooltip("Units per second after holding for accelSeconds.")]
        public float rateFast = 0.9f;
        [Min(0.05f)] public float accelSeconds = 1.2f;
        [Range(0, 3)] public int decimals = 2;
        [Tooltip("Show the target band on the gauge (off for titration: watch the colour instead).")]
        public bool showTarget = true;
        [Tooltip("The vessel colour turns towards cueColor as the value nears the target (titration endpoint).")]
        public bool colorCue;
        [Tooltip("Value from which the colour starts to change.")]
        public float cueFrom;
        public Color cueColor = new Color(0.95f, 0.45f, 0.70f, 1f);

        [Header("Choose")]
        public string[] optionKeys = new string[3];
        [Range(0, 2)] public int correctIndex;
        [Tooltip("Shown after answering (why the right option is right).")]
        public string explainKey;
    }

    /// <summary>One lab experiment: a few steps for a course (ClassSession.courseId).</summary>
    [Serializable]
    public sealed class LabExperiment
    {
        public string id;
        [Tooltip("Course this experiment belongs to (e.g. pharmaceutics_lab); empty = any course.")]
        public string courseId;
        public string titleKey;
        [Tooltip("The teacher's briefing before the first step.")]
        public string introKey;
        public LabStep[] steps = Array.Empty<LabStep>();
    }
}
