using System;
using System.Collections.Generic;
using CampusRx.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CampusRx.MiniGames.ClassQuiz
{
    /// <summary>
    /// 课堂提问: the teacher picks on you, then N multiple-choice questions for the current course, each with a
    /// real-time timer. Keys 1–4 (or gamepad d-pad / face buttons by direction: up, right, down, left) answer;
    /// Space / Enter / gamepad south continue. Rewards come from <see cref="QuizConfig"/>.
    /// </summary>
    public sealed class QuizController : MiniGameController
    {
        [SerializeField] QuizConfig config;
        [SerializeField] QuestionBank bank;

        [Header("Standalone testing")]
        [SerializeField] string standaloneCourseId = "pharmacology";
        [SerializeField] string standaloneCourseNameKey = "course.pharmacology";
        [Min(1)] [SerializeField] int standaloneDifficulty = 3;

        readonly List<QuizQuestion> pool = new List<QuizQuestion>();
        readonly List<QuizQuestion> picked = new List<QuizQuestion>();
        readonly int[] optionOrder = new int[QuizQuestion.OptionCount];

        System.Random rng;
        QuizView view;
        bool subscribed;
        QuizPhase phase = QuizPhase.Idle;
        float phaseTime;
        int questionIndex;
        int correctSlot;
        int chosenSlot;
        int correctCount;
        int shownSecond;
        string introKey;
        string courseName;

        int earnedCredits;
        float earnedMood;
        int eliminatedSlot = -1;

        bool Exam => Request != null && Request.mode == "exam";

        public QuizPhase Phase => phase;
        /// <summary>Tests: the right answer's slot and the crossed-out slot (-1 = none) of the current question.</summary>
        public int DebugCorrectSlot => correctSlot;
        public int DebugEliminatedSlot => eliminatedSlot;
        public int QuestionCount => picked.Count;

        protected override MiniGameRequest CreateStandaloneRequest() =>
            new MiniGameRequest(null, standaloneCourseId, standaloneCourseNameKey, standaloneDifficulty, Environment.TickCount)
            {
                standalone = true,
            };

        protected override void OnBegin(MiniGameRequest request)
        {
            if (config == null || bank == null)
            {
                Debug.LogError($"[Campus Rx] {nameof(QuizController)} on '{name}' needs Config and Bank assigned.", this);
                Complete(MiniGameResult.Aborted());
                return;
            }

            rng = new System.Random(request.seed);
            PickQuestions(request);
            if (picked.Count == 0)
            {
                Debug.LogWarning($"[Campus Rx] Class quiz: no questions for course '{request.courseId}'.", this);
                Complete(new MiniGameResult { outcome = MiniGameOutcome.Completed, summaryKey = "quiz.result_none" });
                return;
            }

            correctCount = 0;
            earnedCredits = 0;
            earnedMood = 0f;
            var intros = config.teacherIntroKeys;
            introKey = intros != null && intros.Length > 0 ? intros[rng.Next(intros.Length)] : null;

            view ??= new QuizView(transform, config);
            view.SetVisible(true);
            if (!subscribed)
            {
                Loc.LanguageChanged += Render;
                subscribed = true;
            }
            Enter(QuizPhase.Intro);
        }

        protected override void OnEnd()
        {
            phase = QuizPhase.Idle;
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

        // ------------------------------------------------------------------ flow

        void Update()
        {
            if (phase == QuizPhase.Idle)
                return;
            phaseTime += Time.unscaledDeltaTime;
            bool unlocked = phaseTime >= config.inputLockSeconds;

            switch (phase)
            {
                case QuizPhase.Intro:
                    if (phaseTime >= config.introSeconds || (unlocked && ContinuePressed()))
                        StartQuestion(0);
                    break;

                case QuizPhase.Question:
                {
                    float remaining = config.secondsPerQuestion - phaseTime;
                    int slot = unlocked ? ReadAnswer() : -1;
                    if (slot >= 0 && slot != eliminatedSlot)
                        Answer(slot);
                    else if (remaining <= 0f)
                        Answer(-1);
                    else
                        UpdateTimer(remaining);
                    break;
                }

                case QuizPhase.Feedback:
                    if (phaseTime >= config.feedbackSeconds || (unlocked && ContinuePressed()))
                    {
                        if (questionIndex + 1 < picked.Count)
                            StartQuestion(questionIndex + 1);
                        else
                            EnterSummary();
                    }
                    break;

                case QuizPhase.Summary:
                    if (phaseTime >= config.summarySeconds || (unlocked && ContinuePressed()))
                        Finish();
                    break;
            }
        }

        void Enter(QuizPhase next)
        {
            phase = next;
            phaseTime = 0f;
            Render();
        }

        void StartQuestion(int index)
        {
            questionIndex = index;
            chosenSlot = -1;
            for (int i = 0; i < optionOrder.Length; i++)
                optionOrder[i] = i;
            if (config.shuffleOptions)
            {
                for (int i = optionOrder.Length - 1; i > 0; i--)
                {
                    int j = rng.Next(i + 1);
                    (optionOrder[i], optionOrder[j]) = (optionOrder[j], optionOrder[i]);
                }
            }
            int correct = picked[index].correctIndex;
            correctSlot = Array.IndexOf(optionOrder, correct);
            eliminatedSlot = -1;
            if (Request != null && index < Request.hints)
            {
                int pick = rng.Next(QuizQuestion.OptionCount - 1);
                eliminatedSlot = pick >= correctSlot ? pick + 1 : pick;
            }
            shownSecond = -1;
            Enter(QuizPhase.Question);
        }

        void Answer(int slot)
        {
            chosenSlot = slot;
            if (slot == correctSlot)
            {
                correctCount++;
                earnedCredits += config.creditsPerCorrect;
                earnedMood += config.moodPerCorrect;
            }
            else
            {
                earnedMood += config.moodPerWrong;
            }
            Enter(QuizPhase.Feedback);
        }

        void EnterSummary()
        {
            if (correctCount == picked.Count)
                earnedMood += config.moodPerfectBonus;
            Enter(QuizPhase.Summary);
        }

        void Finish()
        {
            var result = new MiniGameResult
            {
                outcome = MiniGameOutcome.Completed,
                score = correctCount,
                maxScore = picked.Count,
                creditsDelta = earnedCredits,
                moodDelta = earnedMood,
                energyDelta = -config.energyCost,
                summaryKey = Exam ? null : correctCount > 0 ? "quiz.result_toast" : "quiz.result_toast_zero",
                summaryArgs = new object[] { correctCount, picked.Count, earnedCredits },
            };
            Complete(result);
        }

        void PickQuestions(MiniGameRequest request)
        {
            pool.Clear();
            picked.Clear();
            bank.CollectForCourse(request.courseId, pool);
            for (int i = pool.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (pool[i], pool[j]) = (pool[j], pool[i]);
            }
            int maxDifficulty = request.difficulty > 0 ? request.difficulty : int.MaxValue;
            int wanted = Mathf.Min(request.questionCount > 0 ? request.questionCount : config.questionCount, pool.Count);
            // Questions within the requested difficulty first, then harder ones if the course runs short.
            foreach (var q in pool)
                if (picked.Count < wanted && q.difficulty <= maxDifficulty)
                    picked.Add(q);
            foreach (var q in pool)
                if (picked.Count < wanted && q.difficulty > maxDifficulty)
                    picked.Add(q);
            pool.Clear();
        }

        // ------------------------------------------------------------------ input (devices read directly)

        static int ReadAnswer()
        {
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame) return 0;
                if (kb.digit2Key.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame) return 1;
                if (kb.digit3Key.wasPressedThisFrame || kb.numpad3Key.wasPressedThisFrame) return 2;
                if (kb.digit4Key.wasPressedThisFrame || kb.numpad4Key.wasPressedThisFrame) return 3;
            }
            var pad = Gamepad.current;
            if (pad != null)
            {
                if (pad.dpad.up.wasPressedThisFrame || pad.buttonNorth.wasPressedThisFrame) return 0;
                if (pad.dpad.right.wasPressedThisFrame || pad.buttonEast.wasPressedThisFrame) return 1;
                if (pad.dpad.down.wasPressedThisFrame || pad.buttonSouth.wasPressedThisFrame) return 2;
                if (pad.dpad.left.wasPressedThisFrame || pad.buttonWest.wasPressedThisFrame) return 3;
            }
            return -1;
        }

        static bool ContinuePressed()
        {
            var kb = Keyboard.current;
            if (kb != null && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame))
                return true;
            var pad = Gamepad.current;
            return pad != null && pad.buttonSouth.wasPressedThisFrame;
        }

        // ------------------------------------------------------------------ view (only on changes)

        void UpdateTimer(float remaining)
        {
            int second = Mathf.CeilToInt(remaining);
            bool warning = remaining <= config.timerWarningSeconds;
            view.SetTimerFraction(remaining / config.secondsPerQuestion, warning);
            if (second == shownSecond)
                return;
            shownSecond = second;
            view.Timer.text = Loc.Get("quiz.timer", second);
        }

        void Render()
        {
            if (view == null || phase == QuizPhase.Idle)
                return;
            courseName = string.IsNullOrEmpty(Request.courseNameKey) ? "" : Loc.Get(Request.courseNameKey);
            int total = picked.Count;

            switch (phase)
            {
                case QuizPhase.Intro:
                    view.Title.text = Loc.Get(Exam ? "quiz.exam_title" : "quiz.title", courseName, total);
                    view.Body.text = Exam
                        ? Loc.Get(Request.hints > 0 ? "quiz.exam_intro_hints" : "quiz.exam_intro", Request.hints)
                        : introKey != null ? Loc.Get(introKey) : "";
                    view.ShowOptions(false);
                    view.ShowTimer(false);
                    view.Feedback.text = "";
                    view.Hint.text = Loc.Get("quiz.hint_continue");
                    break;

                case QuizPhase.Question:
                case QuizPhase.Feedback:
                    RenderQuestion(total);
                    break;

                case QuizPhase.Summary:
                    RenderSummary(total);
                    break;
            }
        }

        void RenderQuestion(int total)
        {
            var q = picked[questionIndex];
            bool feedback = phase == QuizPhase.Feedback;
            view.Title.text = Loc.Get(Exam ? "quiz.exam_title_question" : "quiz.title_question", courseName, questionIndex + 1, total);
            view.Body.text = Loc.Get(q.QuestionTextKey());
            view.ShowOptions(true);
            for (int slot = 0; slot < view.Options.Length; slot++)
            {
                var option = view.Options[slot];
                option.text = slot == eliminatedSlot ? Loc.Get("quiz.option_eliminated", OptionLabel(q, slot)) : OptionLabel(q, slot);
                if (!feedback)
                    option.color = slot == eliminatedSlot ? config.dimColor : config.chalkColor;
                else if (slot == correctSlot)
                    option.color = config.correctColor;
                else if (slot == chosenSlot)
                    option.color = config.wrongColor;
                else
                    option.color = config.dimColor;
            }

            if (!feedback)
            {
                view.ShowTimer(true);
                shownSecond = -1;
                UpdateTimer(Mathf.Max(0f, config.secondsPerQuestion - phaseTime));
                view.Feedback.text = "";
                view.Hint.text = Loc.Get("quiz.hint_answer");
                return;
            }

            view.ShowTimer(false);
            string verdict;
            if (chosenSlot == correctSlot)
                verdict = Loc.Get("quiz.correct");
            else if (chosenSlot < 0)
                verdict = Loc.Get("quiz.timeout", OptionLabel(q, correctSlot));
            else
                verdict = Loc.Get("quiz.wrong", OptionLabel(q, correctSlot));
            view.Feedback.color = chosenSlot == correctSlot ? config.correctColor : config.wrongColor;
            view.Feedback.text = verdict + "\n" + Loc.Get("quiz.explain", Loc.Get(q.ExplanationTextKey()));
            view.Hint.text = Loc.Get(questionIndex + 1 < total ? "quiz.hint_next" : "quiz.hint_continue");
        }

        void RenderSummary(int total)
        {
            view.Title.text = Loc.Get(Exam ? "quiz.exam_title_summary" : "quiz.title_summary", courseName);
            view.ShowOptions(false);
            view.ShowTimer(false);
            string commentKey;
            if (correctCount == total)
                commentKey = config.commentPerfectKey;
            else if (total > 0 && (float)correctCount / total >= config.goodFraction)
                commentKey = config.commentGoodKey;
            else
                commentKey = config.commentPoorKey;
            view.Body.text = Loc.Get("quiz.summary_score", correctCount, total) + "\n" +
                             Loc.Get("quiz.summary_rewards", earnedCredits, Mathf.RoundToInt(earnedMood));
            view.Feedback.color = config.accentColor;
            view.Feedback.text = Loc.Get(commentKey);
            view.Hint.text = Loc.Get("quiz.hint_finish");
        }

        string OptionLabel(QuizQuestion q, int slot) =>
            Loc.Get("quiz.option", slot + 1, Loc.Get(q.OptionTextKey(optionOrder[slot])));
    }
}
