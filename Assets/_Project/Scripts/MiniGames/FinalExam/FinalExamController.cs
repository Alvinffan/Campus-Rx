using System.Collections.Generic;
using CampusRx.Core;
using CampusRx.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace CampusRx.MiniGames.FinalExam
{
    /// <summary>
    /// 期末考试 (DESIGN.md: 期末周 = Boss 战): one timed paper of multiple-choice questions drawn from everything the
    /// class games teach — the quiz bank, drug classes, English terms, the herbs of classic formulas. Arrows / 1–4 and
    /// Enter. With a cheat sheet (request.hints = peeks) C shows the answer, but each peek may get you caught: the
    /// paper is taken away and the result is tagged "caught".
    /// </summary>
    public sealed class FinalExamController : MiniGameController
    {
        [SerializeField] FinalExamGameConfig config;

        sealed class Q
        {
            public string source, prompt, explain;
            public readonly string[] options = new string[4];
            public int correct;
        }

        enum Phase { Intro, Ask, Feedback, Summary }

        Phase phase;
        float phaseTimer, timeLeft;
        readonly List<Q> paper = new List<Q>();
        System.Random rng;
        int question, cursor, points, peeks;
        bool peeked, caught;

        // view
        GameObject root;
        Font font;
        bool ownsFont;
        Text title, counter, intro, hint, source, prompt, feedback, timerText;
        GameObject play;
        Image[] optionBacks;
        Text[] optionTexts;

        public int QuestionCount => paper.Count;
        public int Question => question;
        public int Points => points;
        public bool IsAsking => phase == Phase.Ask;
        public int CorrectOption => question < paper.Count ? paper[question].correct : -1;
        public int PeeksLeft => peeks;
        public bool Caught => caught;
        public string CurrentPrompt => question < paper.Count ? paper[question].prompt : null;

        protected override void OnBegin(MiniGameRequest request)
        {
            if (config == null)
            {
                Debug.LogError("[Campus Rx] FinalExam: no FinalExamGameConfig.", this);
                Complete(MiniGameResult.Aborted());
                return;
            }
            rng = new System.Random(request.seed);
            BuildPaper();
            if (paper.Count == 0)
            {
                Debug.LogError("[Campus Rx] FinalExam: no questions (sources missing).", this);
                Complete(MiniGameResult.Aborted());
                return;
            }
            peeks = Mathf.Max(0, request.hints);
            question = points = 0;
            caught = false;
            timeLeft = config.timeLimit;
            BuildView();
            intro.text = Loc.Get("final.intro", paper.Count, Mathf.RoundToInt(config.timeLimit / 60f))
                + (peeks > 0 ? "\n\n" + Loc.Get("final.intro_cheat", peeks) : "");
            Enter(Phase.Intro, config.introSeconds);
        }

        // ------------------------------------------------------------------ paper

        void BuildPaper()
        {
            paper.Clear();
            AddBank(config.bankQuestions);
            AddDrugs(config.drugQuestions);
            AddVocab(config.vocabQuestions);
            AddHerbs(config.herbQuestions);
            for (int i = paper.Count - 1; i > 0; i--)
            {
                int k = rng.Next(i + 1);
                (paper[i], paper[k]) = (paper[k], paper[i]);
            }
        }

        List<T> Pick<T>(IList<T> from, int n, System.Predicate<T> ok = null)
        {
            var pool = new List<T>();
            foreach (var x in from) if (x != null && (ok == null || ok(x))) pool.Add(x);
            var picked = new List<T>();
            for (int i = 0; i < n && pool.Count > 0; i++)
            {
                int k = rng.Next(pool.Count);
                picked.Add(pool[k]);
                pool.RemoveAt(k);
            }
            return picked;
        }

        /// <summary>Correct text + three distractors, shuffled.</summary>
        void Fill(Q q, string right, List<string> wrong)
        {
            q.correct = rng.Next(4);
            int w = 0;
            for (int i = 0; i < 4; i++) q.options[i] = i == q.correct ? right : (w < wrong.Count ? wrong[w++] : "—");
            paper.Add(q);
        }

        void AddBank(int n)
        {
            var bank = config.questionBank;
            if (bank == null || bank.questions == null) return;
            foreach (var b in Pick(bank.questions, n))
            {
                var q = new Q { source = Loc.Get("course." + b.courseId), prompt = Loc.Get(b.QuestionTextKey()), explain = Loc.Get(b.ExplanationTextKey()), correct = b.correctIndex };
                for (int i = 0; i < 4; i++) q.options[i] = Loc.Get(b.OptionTextKey(i));
                paper.Add(q);
            }
        }

        void AddDrugs(int n)
        {
            var d = config.drugs;
            if (d == null || d.classes.Length < 4) return;
            foreach (var card in Pick(d.drugs, n))
            {
                var cls = System.Array.Find(d.classes, c => c != null && c.id == card.classId);
                if (cls == null) continue;
                var wrong = new List<string>();
                foreach (var c in Pick(d.classes, 3, c => c.id != card.classId)) wrong.Add(Loc.Get(c.nameKey));
                Fill(new Q { source = Loc.Get("course.pharmacology"), prompt = Loc.Get("final.q.drug", Loc.Get(card.nameKey)), explain = Loc.Get(card.noteKey) },
                    Loc.Get(cls.nameKey), wrong);
            }
        }

        void AddVocab(int n)
        {
            var v = config.vocab;
            if (v == null || v.pairs.Length < 4) return;
            foreach (var p in Pick(v.pairs, n))
            {
                var wrong = new List<string>();
                foreach (var o in Pick(v.pairs, 3, o => o.id != p.id)) wrong.Add(Loc.Get(o.meaningKey));
                Fill(new Q { source = Loc.Get("course.english"), prompt = Loc.Get("final.q.vocab", Loc.Get(p.termKey)), explain = "" },
                    Loc.Get(p.meaningKey), wrong);
            }
        }

        void AddHerbs(int n)
        {
            var d = config.dispensary;
            if (d == null || d.formulas.Length == 0 || d.herbs.Length < 4) return;
            foreach (var f in Pick(d.formulas, n))
            {
                if (f.items.Length == 0) continue;
                var inside = new HashSet<string>();
                foreach (var it in f.items) inside.Add(it.herbId);
                var rightId = f.items[rng.Next(f.items.Length)].herbId;
                var right = System.Array.Find(d.herbs, h => h != null && h.id == rightId);
                if (right == null) continue;
                var wrong = new List<string>();
                foreach (var h in Pick(d.herbs, 3, h => !inside.Contains(h.id))) wrong.Add(Loc.Get(h.nameKey));
                if (wrong.Count < 3) continue;
                Fill(new Q { source = Loc.Get("course.tcm_basics"), prompt = Loc.Get("final.q.herb", Loc.Get(f.nameKey)), explain = Loc.Get(f.noteKey) },
                    Loc.Get(right.nameKey), wrong);
            }
        }

        // ------------------------------------------------------------------ loop

        protected override void OnEnd()
        {
            if (root != null) Destroy(root);
            root = null;
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
            if (root != null) Destroy(root);
            if (ownsFont && font != null) Destroy(font);
        }

        void Update()
        {
            if (!IsRunning) return;
            float dt = Time.unscaledDeltaTime;
            if (EscPressed() && phase != Phase.Summary) { Finish(); return; } // handing the paper in early
            if (phase == Phase.Ask || phase == Phase.Feedback)
            {
                timeLeft -= dt;
                int s = Mathf.Max(0, Mathf.CeilToInt(timeLeft));
                timerText.text = Loc.Get("final.time", s / 60, (s % 60).ToString("00"));
                timerText.color = timeLeft <= 30f ? config.badColor : config.mutedColor;
                if (timeLeft <= 0f) { Finish(Loc.Get("final.time_up")); return; }
            }
            switch (phase)
            {
                case Phase.Intro:
                    phaseTimer -= dt;
                    if (phaseTimer <= 0f || EnterPressed()) Ask();
                    break;
                case Phase.Ask:
                    if (CheatPressed()) { Peek(rng.NextDouble() < config.catchChance); break; }
                    int num = NumberPressed();
                    if (num >= 0) { cursor = num; Answer(num); break; }
                    var move = MovePressed();
                    if (move != Vector2Int.zero) MoveCursor(move);
                    else if (EnterPressed()) Answer(cursor);
                    break;
                case Phase.Feedback:
                    phaseTimer -= dt;
                    if (phaseTimer <= 0f || EnterPressed()) Next();
                    break;
                case Phase.Summary:
                    phaseTimer -= dt;
                    if (phaseTimer <= 0f || EnterPressed()) Report();
                    break;
            }
        }

        // ------------------------------------------------------------------ test hooks

        public void DebugStart() { if (phase == Phase.Intro) Ask(); }

        public void DebugAnswer(int i)
        {
            if (phase == Phase.Intro) Ask();
            if (phase == Phase.Feedback) Next();
            if (phase != Phase.Ask) return;
            cursor = i;
            Answer(i);
        }

        /// <summary>Tests: peek at the cheat sheet, caught or not.</summary>
        public void DebugPeek(bool getCaught)
        {
            if (phase == Phase.Intro) Ask();
            if (phase == Phase.Ask) Peek(getCaught);
        }

        public void DebugContinue()
        {
            if (phase == Phase.Feedback) Next();
            else if (phase == Phase.Summary) phaseTimer = 0f;
        }

        // ------------------------------------------------------------------ rules

        void Ask()
        {
            var q = paper[question];
            source.text = q.source;
            prompt.text = q.prompt;
            for (int i = 0; i < 4; i++) optionTexts[i].text = (i + 1) + ".  " + q.options[i];
            cursor = 0;
            peeked = false;
            counter.text = Loc.Get("final.counter", question + 1, paper.Count);
            feedback.text = "";
            Enter(Phase.Ask, 0f);
            RefreshOptions();
        }

        void Peek(bool getCaught)
        {
            if (peeks <= 0 || peeked) return;
            peeks--;
            if (getCaught)
            {
                caught = true;
                Finish(Loc.Get("final.caught"));
                return;
            }
            peeked = true;
            int a = paper[question].correct;
            optionTexts[a].text += "   " + Loc.Get("final.peek_mark");
            hint.text = HintText();
            RefreshOptions();
        }

        void Answer(int i)
        {
            var q = paper[question];
            bool ok = i == q.correct;
            if (ok) points++;
            feedback.text = ok ? Loc.Get("final.right") : Loc.Get("final.wrong", q.options[q.correct]);
            feedback.color = ok ? config.goodColor : config.badColor;
            for (int k = 0; k < 4; k++)
                optionBacks[k].color = k == q.correct ? config.rightColor : k == i ? config.wrongColor : config.optionColor;
            Enter(Phase.Feedback, config.feedbackSeconds);
        }

        void Next()
        {
            question++;
            if (question < paper.Count) Ask();
            else Finish();
        }

        void Finish(string reason = null)
        {
            play.SetActive(false);
            intro.gameObject.SetActive(true);
            intro.color = caught ? config.badColor : config.textColor;
            intro.text = caught ? reason
                : (reason != null ? reason + "\n\n" : "") + Loc.Get("final.summary", points, paper.Count, Mathf.RoundToInt(100f * points / paper.Count));
            hint.text = Loc.Get("final.hint_continue");
            Enter(Phase.Summary, config.summarySeconds);
        }

        void Report()
        {
            Complete(new MiniGameResult
            {
                outcome = MiniGameOutcome.Completed,
                score = caught ? 0 : points,
                maxScore = paper.Count,
                energyDelta = -config.energyCost,
                tag = caught ? "caught" : null,
            });
        }

        void Enter(Phase p, float seconds)
        {
            phase = p;
            phaseTimer = seconds;
            if (p == Phase.Ask)
            {
                intro.gameObject.SetActive(false);
                play.SetActive(true);
                hint.text = HintText();
            }
        }

        string HintText() => Loc.Get("final.hint_play") + (peeks > 0 && !peeked ? "  ·  " + Loc.Get("final.hint_cheat", peeks) : "");

        void MoveCursor(Vector2Int d)
        {
            int x = cursor % 2, y = cursor / 2;
            x = (x + d.x + 2) % 2;
            y = (y - d.y + 2) % 2;
            cursor = y * 2 + x;
            RefreshOptions();
        }

        void RefreshOptions()
        {
            int answer = question < paper.Count ? paper[question].correct : -1;
            for (int i = 0; i < optionBacks.Length; i++)
                optionBacks[i].color = i == cursor ? config.selectedColor : peeked && i == answer ? config.peekColor : config.optionColor;
        }

        // ------------------------------------------------------------------ view

        void BuildView()
        {
            font = UiFont.Create(config.fontNames, config.fontBaseSize, out ownsFont);
            var canvasRect = UiBuild.CreateRect("FinalExamCanvas", transform);
            root = canvasRect.gameObject;
            var canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = config.sortingOrder;
            var scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = config.referenceResolution;
            scaler.matchWidthOrHeight = config.matchWidthOrHeight;

            UiBuild.Stretch(UiBuild.CreateImage("Backdrop", canvasRect, config.backdropColor).rectTransform);
            var board = UiBuild.CreateImage("Board", canvasRect, config.boardColor).rectTransform;
            UiBuild.Place(board, new Vector2(0.5f, 0.5f), Vector2.zero, config.boardSize);
            float inner = config.boardSize.x - 100f;
            var top = new Vector2(0.5f, 1f);

            title = T("Title", board, config.titleFontSize, config.accentColor, TextAnchor.MiddleLeft);
            UiBuild.Place(title.rectTransform, top, new Vector2(0f, -30f), new Vector2(inner, 60f));
            title.text = Loc.Get("final.title");
            counter = T("Counter", board, config.smallFontSize, config.mutedColor, TextAnchor.MiddleRight);
            UiBuild.Place(counter.rectTransform, top, new Vector2(0f, -22f), new Vector2(inner, 36f));
            timerText = T("Timer", board, config.smallFontSize, config.mutedColor, TextAnchor.MiddleRight);
            UiBuild.Place(timerText.rectTransform, top, new Vector2(0f, -58f), new Vector2(inner, 36f));

            intro = T("Intro", board, config.questionFontSize, config.textColor, TextAnchor.MiddleCenter);
            intro.horizontalOverflow = HorizontalWrapMode.Wrap;
            UiBuild.Place(intro.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(inner - 160f, 620f));

            play = UiBuild.CreateRect("Play", board).gameObject;
            var pg = (RectTransform)play.transform;
            UiBuild.Stretch(pg);
            source = T("Source", pg, config.smallFontSize, config.accentColor, TextAnchor.MiddleLeft);
            UiBuild.Place(source.rectTransform, top, new Vector2(0f, -130f), new Vector2(inner, 36f));
            prompt = T("Prompt", pg, config.questionFontSize, config.textColor, TextAnchor.UpperLeft);
            prompt.horizontalOverflow = HorizontalWrapMode.Wrap;
            UiBuild.Place(prompt.rectTransform, top, new Vector2(0f, -176f), new Vector2(inner, 200f));

            float optTop = -400f;
            optionBacks = new Image[4];
            optionTexts = new Text[4];
            for (int i = 0; i < 4; i++)
            {
                int cx = i % 2, cy = i / 2;
                var pos = new Vector2((cx - 0.5f) * (config.optionSize.x + 24f), optTop - cy * (config.optionSize.y + 16f));
                optionBacks[i] = UiBuild.CreateImage("Option" + i, pg, config.optionColor);
                UiBuild.Place(optionBacks[i].rectTransform, top, pos, config.optionSize);
                optionTexts[i] = T("Text", optionBacks[i].rectTransform, config.optionFontSize, config.textColor, TextAnchor.MiddleLeft);
                optionTexts[i].resizeTextForBestFit = true;
                optionTexts[i].resizeTextMinSize = 18;
                optionTexts[i].resizeTextMaxSize = config.optionFontSize;
                UiBuild.Place(optionTexts[i].rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, config.optionSize - new Vector2(40f, 8f));
            }
            feedback = T("Feedback", pg, config.optionFontSize, config.goodColor, TextAnchor.MiddleCenter);
            UiBuild.Place(feedback.rectTransform, top, new Vector2(0f, optTop - 2 * (config.optionSize.y + 16f) - 10f), new Vector2(inner, 50f));

            hint = T("Hint", board, config.smallFontSize, config.mutedColor, TextAnchor.MiddleCenter);
            UiBuild.Place(hint.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 26f), new Vector2(inner, 40f));
            hint.text = Loc.Get("final.hint_continue");
            play.SetActive(false);
        }

        Text T(string name, Transform parent, int size, Color color, TextAnchor anchor) =>
            UiBuild.CreateText(name, parent, font, size, color, anchor, null);

        // ------------------------------------------------------------------ input

        static bool EscPressed()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame) return true;
            var pad = Gamepad.current;
            return pad != null && pad.buttonEast.wasPressedThisFrame;
        }

        static bool EnterPressed()
        {
            var kb = Keyboard.current;
            if (kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame)) return true;
            var pad = Gamepad.current;
            return pad != null && pad.buttonSouth.wasPressedThisFrame;
        }

        static bool CheatPressed()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.cKey.wasPressedThisFrame) return true;
            var pad = Gamepad.current;
            return pad != null && pad.buttonNorth.wasPressedThisFrame;
        }

        static int NumberPressed()
        {
            var kb = Keyboard.current;
            if (kb == null) return -1;
            if (kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame) return 0;
            if (kb.digit2Key.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame) return 1;
            if (kb.digit3Key.wasPressedThisFrame || kb.numpad3Key.wasPressedThisFrame) return 2;
            if (kb.digit4Key.wasPressedThisFrame || kb.numpad4Key.wasPressedThisFrame) return 3;
            return -1;
        }

        static Vector2Int MovePressed()
        {
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.leftArrowKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame) return Vector2Int.left;
                if (kb.rightArrowKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame) return Vector2Int.right;
                if (kb.upArrowKey.wasPressedThisFrame || kb.wKey.wasPressedThisFrame) return Vector2Int.up;
                if (kb.downArrowKey.wasPressedThisFrame || kb.sKey.wasPressedThisFrame) return Vector2Int.down;
            }
            var pad = Gamepad.current;
            if (pad != null)
            {
                if (pad.dpad.left.wasPressedThisFrame) return Vector2Int.left;
                if (pad.dpad.right.wasPressedThisFrame) return Vector2Int.right;
                if (pad.dpad.up.wasPressedThisFrame) return Vector2Int.up;
                if (pad.dpad.down.wasPressedThisFrame) return Vector2Int.down;
            }
            return Vector2Int.zero;
        }
    }
}
