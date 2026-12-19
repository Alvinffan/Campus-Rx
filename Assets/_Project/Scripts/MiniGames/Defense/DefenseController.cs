using System.Collections.Generic;
using CampusRx.Core;
using CampusRx.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace CampusRx.MiniGames.Defense
{
    /// <summary>
    /// 毕业答辩 (DESIGN.md: 答辩是一场对话小游戏): the panel asks <see cref="DefenseConfig.asked"/> questions about your
    /// thesis (request.courseId = the localization key of its subject, quoted in some questions); pick one of three
    /// answers (↑↓ / 1–3, Enter). A convincing answer is 2 points, a so-so one 1, a disaster 0; the panel reacts.
    /// </summary>
    public sealed class DefenseController : MiniGameController
    {
        [SerializeField] DefenseConfig config;

        enum Phase { Intro, Ask, Feedback, Summary }

        Phase phase;
        float phaseTimer;
        readonly List<DefenseQuestion> order = new List<DefenseQuestion>();
        System.Random rng;
        string subject;
        int question, cursor, points;

        GameObject root;
        Font font;
        bool ownsFont;
        Text title, counter, intro, hint, prompt, feedback;
        GameObject play;
        Image[] optionBacks;
        Text[] optionTexts;

        public int QuestionCount => order.Count;
        public int Points => points;
        public int MaxPoints => order.Count * 2;
        public bool IsAsking => phase == Phase.Ask;
        /// <summary>The best answer to the current question.</summary>
        public int BestOption
        {
            get
            {
                if (question >= order.Count) return 0;
                var p = order[question].points; int best = 0;
                for (int i = 1; i < p.Length && i < 3; i++) if (p[i] > p[best]) best = i;
                return best;
            }
        }

        protected override void OnBegin(MiniGameRequest request)
        {
            if (config == null || config.questions.Length == 0)
            {
                Debug.LogError("[Campus Rx] Defense: no DefenseConfig / questions.", this);
                Complete(MiniGameResult.Aborted());
                return;
            }
            rng = new System.Random(request.seed);
            subject = string.IsNullOrEmpty(request.courseId) ? "" : Loc.Get(request.courseId);
            var pool = new List<DefenseQuestion>(config.questions);
            order.Clear();
            for (int i = 0; i < config.asked && pool.Count > 0; i++)
            {
                int k = rng.Next(pool.Count);
                order.Add(pool[k]);
                pool.RemoveAt(k);
            }
            question = points = 0;
            BuildView();
            intro.text = Loc.Get("defense.intro", subject, order.Count);
            Enter(Phase.Intro, config.introSeconds);
        }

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
            switch (phase)
            {
                case Phase.Intro:
                    phaseTimer -= dt;
                    if (phaseTimer <= 0f || EnterPressed()) Ask();
                    break;
                case Phase.Ask:
                    int num = NumberPressed();
                    if (num >= 0) { cursor = num; Answer(num); break; }
                    int move = MovePressed();
                    if (move != 0) { cursor = (cursor + move + 3) % 3; Refresh(); }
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

        public void DebugAnswer(int i)
        {
            if (phase == Phase.Intro) Ask();
            if (phase == Phase.Feedback) Next();
            if (phase == Phase.Ask) { cursor = i; Answer(i); }
        }

        public void DebugContinue()
        {
            if (phase == Phase.Feedback) Next();
            else if (phase == Phase.Summary) phaseTimer = 0f;
            else if (phase == Phase.Intro) Ask();
        }

        // ------------------------------------------------------------------ rules

        string Key => "defense.q." + order[question].id;

        void Ask()
        {
            prompt.text = Loc.Get(Key, subject);
            string[] suffix = { ".a", ".b", ".c" };
            for (int i = 0; i < 3; i++) optionTexts[i].text = (i + 1) + ".  " + Loc.Get(Key + suffix[i], subject);
            cursor = 0;
            counter.text = Loc.Get("defense.counter", question + 1, order.Count);
            feedback.text = "";
            phase = Phase.Ask;
            intro.gameObject.SetActive(false);
            play.SetActive(true);
            hint.text = Loc.Get("defense.hint_play");
            Refresh();
        }

        void Answer(int i)
        {
            var p = order[question].points;
            int got = i >= 0 && i < p.Length ? p[i] : 0;
            points += got;
            feedback.text = Loc.Get(got >= 2 ? "defense.react.good" : got == 1 ? "defense.react.ok" : "defense.react.bad");
            feedback.color = got >= 2 ? config.goodColor : got == 1 ? config.okColor : config.badColor;
            Enter(Phase.Feedback, config.feedbackSeconds);
        }

        void Next()
        {
            question++;
            if (question < order.Count) Ask();
            else
            {
                play.SetActive(false);
                intro.gameObject.SetActive(true);
                float r = MaxPoints > 0 ? (float)points / MaxPoints : 0f;
                intro.text = Loc.Get("defense.summary", points, MaxPoints,
                    Loc.Get(r >= 0.8f ? "defense.verdict.good" : r >= 0.5f ? "defense.verdict.ok" : "defense.verdict.bad"));
                hint.text = Loc.Get("defense.hint_continue");
                Enter(Phase.Summary, config.summarySeconds);
            }
        }

        void Report()
        {
            Complete(new MiniGameResult
            {
                outcome = MiniGameOutcome.Completed,
                score = points,
                maxScore = MaxPoints,
                energyDelta = -config.energyCost,
            });
        }

        void Enter(Phase p, float seconds) { phase = p; phaseTimer = seconds; }

        void Refresh()
        {
            for (int i = 0; i < optionBacks.Length; i++)
                optionBacks[i].color = i == cursor ? config.selectedColor : config.optionColor;
        }

        // ------------------------------------------------------------------ view

        void BuildView()
        {
            font = UiFont.Create(config.fontNames, config.fontBaseSize, out ownsFont);
            var canvasRect = UiBuild.CreateRect("DefenseCanvas", transform);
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
            title.text = Loc.Get("defense.title");
            counter = T("Counter", board, config.smallFontSize, config.mutedColor, TextAnchor.MiddleRight);
            UiBuild.Place(counter.rectTransform, top, new Vector2(0f, -30f), new Vector2(inner, 60f));

            intro = T("Intro", board, config.questionFontSize, config.textColor, TextAnchor.MiddleCenter);
            intro.horizontalOverflow = HorizontalWrapMode.Wrap;
            UiBuild.Place(intro.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(inner - 160f, 640f));

            play = UiBuild.CreateRect("Play", board).gameObject;
            var pg = (RectTransform)play.transform;
            UiBuild.Stretch(pg);
            var who = T("Who", pg, config.smallFontSize, config.accentColor, TextAnchor.MiddleLeft);
            UiBuild.Place(who.rectTransform, top, new Vector2(0f, -120f), new Vector2(inner, 36f));
            who.text = Loc.Get("defense.panel");
            prompt = T("Prompt", pg, config.questionFontSize, config.textColor, TextAnchor.UpperLeft);
            prompt.horizontalOverflow = HorizontalWrapMode.Wrap;
            UiBuild.Place(prompt.rectTransform, top, new Vector2(0f, -166f), new Vector2(inner, 180f));
            optionBacks = new Image[3];
            optionTexts = new Text[3];
            for (int i = 0; i < 3; i++)
            {
                optionBacks[i] = UiBuild.CreateImage("Option" + i, pg, config.optionColor);
                UiBuild.Place(optionBacks[i].rectTransform, top, new Vector2(0f, -370f - i * (config.optionSize.y + 14f)), config.optionSize);
                optionTexts[i] = T("Text", optionBacks[i].rectTransform, config.optionFontSize, config.textColor, TextAnchor.MiddleLeft);
                optionTexts[i].resizeTextForBestFit = true;
                optionTexts[i].resizeTextMinSize = 18;
                optionTexts[i].resizeTextMaxSize = config.optionFontSize;
                UiBuild.Place(optionTexts[i].rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, config.optionSize - new Vector2(40f, 8f));
            }
            feedback = T("Feedback", pg, config.optionFontSize, config.goodColor, TextAnchor.MiddleCenter);
            feedback.horizontalOverflow = HorizontalWrapMode.Wrap;
            UiBuild.Place(feedback.rectTransform, top, new Vector2(0f, -370f - 3 * (config.optionSize.y + 14f) - 10f), new Vector2(inner, 90f));

            hint = T("Hint", board, config.smallFontSize, config.mutedColor, TextAnchor.MiddleCenter);
            UiBuild.Place(hint.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 26f), new Vector2(inner, 40f));
            hint.text = Loc.Get("defense.hint_continue");
            play.SetActive(false);
        }

        Text T(string name, Transform parent, int size, Color color, TextAnchor anchor) =>
            UiBuild.CreateText(name, parent, font, size, color, anchor, null);

        // ------------------------------------------------------------------ input

        static bool EnterPressed()
        {
            var kb = Keyboard.current;
            if (kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame)) return true;
            var pad = Gamepad.current;
            return pad != null && pad.buttonSouth.wasPressedThisFrame;
        }

        static int NumberPressed()
        {
            var kb = Keyboard.current;
            if (kb == null) return -1;
            if (kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame) return 0;
            if (kb.digit2Key.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame) return 1;
            if (kb.digit3Key.wasPressedThisFrame || kb.numpad3Key.wasPressedThisFrame) return 2;
            return -1;
        }

        static int MovePressed()
        {
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.upArrowKey.wasPressedThisFrame || kb.wKey.wasPressedThisFrame) return -1;
                if (kb.downArrowKey.wasPressedThisFrame || kb.sKey.wasPressedThisFrame) return 1;
            }
            var pad = Gamepad.current;
            if (pad != null)
            {
                if (pad.dpad.up.wasPressedThisFrame) return -1;
                if (pad.dpad.down.wasPressedThisFrame) return 1;
            }
            return 0;
        }
    }
}
