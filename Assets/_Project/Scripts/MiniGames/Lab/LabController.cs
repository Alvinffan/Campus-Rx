using System;
using System.Collections.Generic;
using CampusRx.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CampusRx.MiniGames.Lab
{
    /// <summary>
    /// 药剂实验: the teacher briefs an experiment for the course, then each step is either a measurement
    /// (hold Space / gamepad A to add powder or liquid — the longer you hold, the faster it pours; Enter / gamepad X
    /// to read off; past full scale it spills) or a choice of the right operation (1–3 / d-pad up, right, down).
    /// Perfect step = 2 points, acceptable = 1. Rewards come from <see cref="LabConfig"/>.
    /// </summary>
    public sealed class LabController : MiniGameController
    {
        enum Phase { Idle, Intro, Step, Feedback, Summary }
        enum Grade { Miss, Ok, Perfect }

        [SerializeField] LabConfig config;
        [Header("Standalone testing")]
        [SerializeField] string standaloneCourseId = "pharmaceutics_lab";
        [SerializeField] string standaloneCourseNameKey = "course.pharmaceutics_lab";

        readonly List<LabExperiment> candidates = new List<LabExperiment>();
        LabView view;
        bool subscribed;
        Phase phase = Phase.Idle;
        float phaseTime;
        LabExperiment experiment;
        int stepIndex;
        float value;
        float holdTime;
        bool spilled;
        int chosen;
        Grade grade;
        int points;
        int perfectSteps;
        float shownValue = -1f;

        /// <summary>For tests: current phase name.</summary>
        public string PhaseName => phase.ToString();
        public int StepIndex => stepIndex;
        public LabExperiment Experiment => experiment;

        protected override MiniGameRequest CreateStandaloneRequest() =>
            new MiniGameRequest(null, standaloneCourseId, standaloneCourseNameKey, 1, Environment.TickCount) { standalone = true };

        protected override void OnBegin(MiniGameRequest request)
        {
            if (config == null || config.experiments == null || config.experiments.Length == 0)
            {
                Debug.LogError($"[Campus Rx] {nameof(LabController)} on '{name}' needs a LabConfig with experiments.", this);
                Complete(MiniGameResult.Aborted());
                return;
            }
            candidates.Clear();
            foreach (var e in config.experiments)
                if (e != null && e.steps != null && e.steps.Length > 0 &&
                    (string.IsNullOrEmpty(e.courseId) || e.courseId == request.courseId))
                    candidates.Add(e);
            if (candidates.Count == 0)
                foreach (var e in config.experiments)
                    if (e != null && e.steps != null && e.steps.Length > 0)
                        candidates.Add(e);
            var rng = new System.Random(request.seed);
            experiment = candidates[rng.Next(candidates.Count)];
            candidates.Clear();

            points = 0;
            perfectSteps = 0;
            view ??= new LabView(transform, config);
            view.SetVisible(true);
            if (!subscribed)
            {
                Loc.LanguageChanged += Render;
                subscribed = true;
            }
            Enter(Phase.Intro);
        }

        protected override void OnEnd()
        {
            phase = Phase.Idle;
            view?.SetVisible(false);
            Unsubscribe();
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
            Unsubscribe();
            view?.Destroy();
            view = null;
        }

        void Unsubscribe()
        {
            if (!subscribed)
                return;
            Loc.LanguageChanged -= Render;
            subscribed = false;
        }

        LabStep Step => experiment.steps[stepIndex];
        int MaxPoints => experiment.steps.Length * 2;

        // ------------------------------------------------------------------ flow

        void Update()
        {
            if (phase == Phase.Idle)
                return;
            float dt = Time.unscaledDeltaTime;
            phaseTime += dt;
            bool unlocked = phaseTime >= config.inputLockSeconds;

            switch (phase)
            {
                case Phase.Intro:
                    if (phaseTime >= config.introSeconds || (unlocked && ContinuePressed()))
                        StartStep(0);
                    break;
                case Phase.Step:
                    if (Step.kind == LabStepKind.Measure)
                        UpdateMeasure(dt, unlocked);
                    else if (unlocked)
                    {
                        int slot = ReadChoice();
                        if (slot >= 0)
                            Choose(slot);
                    }
                    break;
                case Phase.Feedback:
                    if (phaseTime >= config.feedbackSeconds || (unlocked && ContinuePressed()))
                    {
                        if (stepIndex + 1 < experiment.steps.Length)
                            StartStep(stepIndex + 1);
                        else
                            Enter(Phase.Summary);
                    }
                    break;
                case Phase.Summary:
                    if (phaseTime >= config.summarySeconds || (unlocked && ContinuePressed()))
                        Finish();
                    break;
            }
        }

        void Enter(Phase next)
        {
            phase = next;
            phaseTime = 0f;
            Render();
        }

        void StartStep(int index)
        {
            stepIndex = index;
            value = 0f;
            holdTime = 0f;
            spilled = false;
            chosen = -1;
            shownValue = -1f;
            Enter(Phase.Step);
        }

        void UpdateMeasure(float dt, bool unlocked)
        {
            var s = Step;
            if (unlocked && AddPressedThisFrame())
                value += s.rateSlow * 0.12f; // a tap adds a pinch
            if (unlocked && AddHeld())
            {
                holdTime += dt;
                value += Mathf.Lerp(s.rateSlow, s.rateFast, Mathf.Clamp01(holdTime / s.accelSeconds)) * dt;
            }
            else
            {
                holdTime = 0f;
            }

            if (value >= s.max)
            {
                value = s.max;
                spilled = true;
                Judge();
                return;
            }
            if (unlocked && value > 0f && ConfirmPressed())
            {
                Judge();
                return;
            }
            RenderLevel();
        }

        /// <summary>Test hook: set the reading and confirm (no input needed).</summary>
        public void DebugMeasure(float reading)
        {
            if (phase != Phase.Step || Step.kind != LabStepKind.Measure)
                return;
            value = Mathf.Min(reading, Step.max);
            Judge();
        }

        /// <summary>Test hook: answer a choice step.</summary>
        public void DebugChoose(int slot)
        {
            if (phase == Phase.Step && Step.kind == LabStepKind.Choose)
                Choose(slot);
        }

        /// <summary>Test hook: skip the current intro / feedback / summary.</summary>
        public void DebugContinue() => phaseTime = 1e6f;

        void Judge()
        {
            var s = Step;
            float err = Mathf.Abs(value - s.target);
            grade = spilled ? Grade.Miss : err <= s.tolerance ? Grade.Perfect : err <= s.okTolerance ? Grade.Ok : Grade.Miss;
            Score();
        }

        void Choose(int slot)
        {
            chosen = slot;
            grade = slot == Step.correctIndex ? Grade.Perfect : Grade.Miss;
            Score();
        }

        void Score()
        {
            points += (int)grade;
            if (grade == Grade.Perfect)
                perfectSteps++;
            Enter(Phase.Feedback);
        }

        void Finish()
        {
            float mood = points * config.moodPerPoint;
            if (perfectSteps == experiment.steps.Length)
                mood += config.moodPerfectBonus;
            else if (points * 2 < MaxPoints)
                mood += config.moodPoorPenalty;
            int credits = points * config.creditsPerPoint;
            Complete(new MiniGameResult
            {
                outcome = MiniGameOutcome.Completed,
                score = points,
                maxScore = MaxPoints,
                creditsDelta = credits,
                moodDelta = mood,
                energyDelta = -config.energyCost,
                summaryKey = "lab.result_toast",
                summaryArgs = new object[] { Loc.Get(experiment.titleKey), points, MaxPoints, credits },
            });
        }

        // ------------------------------------------------------------------ input

        static bool AddHeld()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.spaceKey.isPressed) return true;
            var pad = Gamepad.current;
            return pad != null && (pad.buttonSouth.isPressed || pad.rightTrigger.ReadValue() > 0.3f);
        }

        static bool AddPressedThisFrame()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.spaceKey.wasPressedThisFrame) return true;
            var pad = Gamepad.current;
            return pad != null && pad.buttonSouth.wasPressedThisFrame;
        }

        static bool ConfirmPressed()
        {
            var kb = Keyboard.current;
            if (kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.fKey.wasPressedThisFrame))
                return true;
            var pad = Gamepad.current;
            return pad != null && pad.buttonWest.wasPressedThisFrame;
        }

        static bool ContinuePressed()
        {
            var kb = Keyboard.current;
            if (kb != null && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame))
                return true;
            var pad = Gamepad.current;
            return pad != null && pad.buttonSouth.wasPressedThisFrame;
        }

        static int ReadChoice()
        {
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame) return 0;
                if (kb.digit2Key.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame) return 1;
                if (kb.digit3Key.wasPressedThisFrame || kb.numpad3Key.wasPressedThisFrame) return 2;
            }
            var pad = Gamepad.current;
            if (pad != null)
            {
                if (pad.dpad.up.wasPressedThisFrame || pad.buttonNorth.wasPressedThisFrame) return 0;
                if (pad.dpad.right.wasPressedThisFrame || pad.buttonEast.wasPressedThisFrame) return 1;
                if (pad.dpad.down.wasPressedThisFrame || pad.buttonSouth.wasPressedThisFrame) return 2;
            }
            return -1;
        }

        // ------------------------------------------------------------------ view

        void RenderLevel()
        {
            var s = Step;
            float shown = (float)Math.Round(value, s.decimals);
            if (Mathf.Approximately(shown, shownValue))
                return;
            shownValue = shown;
            view.Reading.text = Loc.Get("lab.reading", shown.ToString("F" + s.decimals), Loc.Get(s.unitKey));
            view.SetLevel(value / s.max, LiquidColor(s));
        }

        Color LiquidColor(LabStep s)
        {
            if (!s.colorCue)
                return config.gaugeFillColor;
            // Faint blush from cueFrom, snapping to full colour at the endpoint (as with phenolphthalein).
            float t = Mathf.InverseLerp(s.cueFrom, s.target, value);
            Color c = Color.Lerp(config.vesselColor, s.cueColor, t * t * 0.45f);
            return value >= s.target - s.tolerance * 0.5f ? s.cueColor : c;
        }

        void Render()
        {
            if (view == null || phase == Phase.Idle)
                return;
            string title = Loc.Get(experiment.titleKey);
            int total = experiment.steps.Length;
            switch (phase)
            {
                case Phase.Intro:
                    view.Title.text = Loc.Get("lab.title", title);
                    view.Body.text = Loc.Get(experiment.introKey);
                    view.ShowMeasure(false);
                    view.ShowOptions(false);
                    view.Feedback.text = "";
                    view.Hint.text = Loc.Get("lab.hint_continue");
                    break;

                case Phase.Step:
                case Phase.Feedback:
                    RenderStep(title, total);
                    break;

                case Phase.Summary:
                    view.Title.text = Loc.Get("lab.title_summary", title);
                    view.ShowMeasure(false);
                    view.ShowOptions(false);
                    view.Body.text = Loc.Get("lab.summary_score", points, MaxPoints) + "\n" +
                                     Loc.Get("lab.summary_rewards", points * config.creditsPerPoint);
                    string comment = perfectSteps == total ? "lab.comment_perfect"
                        : points * 2 >= MaxPoints ? "lab.comment_good" : "lab.comment_poor";
                    view.Feedback.color = config.accentColor;
                    view.Feedback.text = Loc.Get(comment);
                    view.Hint.text = Loc.Get("lab.hint_finish");
                    break;
            }
        }

        void RenderStep(string title, int total)
        {
            var s = Step;
            bool feedback = phase == Phase.Feedback;
            view.Title.text = Loc.Get("lab.title_step", title, stepIndex + 1, total);
            view.Body.text = Loc.Get(s.promptKey);
            bool measure = s.kind == LabStepKind.Measure;
            view.ShowMeasure(measure);
            view.ShowOptions(!measure);

            if (measure)
            {
                view.SetTarget(s.showTarget || feedback, (s.target - s.okTolerance) / s.max, (s.target + s.okTolerance) / s.max);
                shownValue = -1f;
                RenderLevel();
            }
            else
            {
                for (int i = 0; i < view.Options.Length; i++)
                {
                    string key = s.optionKeys != null && i < s.optionKeys.Length ? s.optionKeys[i] : null;
                    view.Options[i].gameObject.SetActive(!string.IsNullOrEmpty(key));
                    if (string.IsNullOrEmpty(key))
                        continue;
                    view.Options[i].text = Loc.Get("lab.option", i + 1, Loc.Get(key));
                    view.Options[i].color = !feedback ? config.textColor
                        : i == s.correctIndex ? config.goodColor
                        : i == chosen ? config.badColor : config.dimColor;
                }
            }

            if (!feedback)
            {
                view.Feedback.text = "";
                view.Hint.text = Loc.Get(measure ? "lab.hint_measure" : "lab.hint_choose");
                return;
            }

            string verdict;
            if (measure)
            {
                string target = s.target.ToString("F" + s.decimals) + Loc.Get(s.unitKey);
                verdict = spilled ? Loc.Get("lab.spilled", target)
                    : grade == Grade.Perfect ? Loc.Get("lab.measure_perfect")
                    : grade == Grade.Ok ? Loc.Get("lab.measure_ok", target)
                    : Loc.Get("lab.measure_miss", target);
            }
            else
            {
                verdict = grade == Grade.Perfect ? Loc.Get("lab.choose_right") : Loc.Get("lab.choose_wrong");
                if (!string.IsNullOrEmpty(s.explainKey))
                    verdict += "\n" + Loc.Get(s.explainKey);
            }
            view.Feedback.color = grade == Grade.Perfect ? config.goodColor : grade == Grade.Ok ? config.okColor : config.badColor;
            view.Feedback.text = verdict;
            view.Hint.text = Loc.Get(stepIndex + 1 < total ? "lab.hint_next" : "lab.hint_continue");
        }
    }
}
