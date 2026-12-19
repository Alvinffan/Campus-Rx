using System.Collections.Generic;
using CampusRx.Core;
using CampusRx.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace CampusRx.MiniGames.Dispensary
{
    /// <summary>
    /// 中药调剂实训 · 抓药 (中药学基础 class): a prescription slip with a classical formula; find each herb's drawer
    /// in the 百子柜 (arrows + Enter, drawers are shuffled every class), then weigh it on the 戥子 by holding Space
    /// (it speeds up) and Enter to tip it into the paper. Within perfectTolerance grams = 2 points, okTolerance = 1.
    /// Wrong drawers cost seconds. Teaching simulation only: the slip says so.
    /// </summary>
    public sealed class DispensaryController : MiniGameController
    {
        [SerializeField] DispensaryConfig config;

        enum Phase { Intro, Pick, Weigh, Feedback, Summary }

        Phase phase, afterFeedback;
        float phaseTimer, timeLeft, grams, holdTime;
        DispensaryFormula formula;
        readonly List<DispensaryHerb> drawers = new List<DispensaryHerb>();
        int[] itemPoints;
        float[] itemGrams;
        bool[] itemDone;
        int cursor, weighingItem = -1, points;

        // view
        GameObject root;
        Font font;
        bool ownsFont;
        Text title, timer, slipTitle, slipNote, slipLines, feedback, hint, intro, scaleText, scaleTitle;
        GameObject playGroup, scaleGroup;
        Image[] drawerFrames;
        RectTransform scaleFill, scaleTarget;
        float scaleWidth;

        public bool IsPicking => phase == Phase.Pick;
        public bool IsWeighing => phase == Phase.Weigh;
        public int Points => points;
        public int MaxPoints => formula != null ? formula.items.Length * 2 : 0;
        public DispensaryFormula Formula => formula;

        protected override void OnBegin(MiniGameRequest request)
        {
            if (config == null || config.herbs.Length == 0 || config.formulas.Length == 0)
            {
                Debug.LogError("[Campus Rx] Dispensary: no DispensaryConfig / herbs / formulas.", this);
                Complete(MiniGameResult.Aborted());
                return;
            }
            var rng = new System.Random(request.seed);
            formula = config.formulas[rng.Next(config.formulas.Length)];
            drawers.Clear();
            drawers.AddRange(config.herbs);
            if (config.shuffleDrawers)
                for (int i = drawers.Count - 1; i > 0; i--)
                {
                    int j = rng.Next(i + 1);
                    (drawers[i], drawers[j]) = (drawers[j], drawers[i]);
                }
            int n = formula.items.Length;
            itemPoints = new int[n]; itemGrams = new float[n]; itemDone = new bool[n];
            points = 0; cursor = 0; weighingItem = -1;
            timeLeft = config.timeLimit;
            BuildView();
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
            if (EscPressed())
            {
                Complete(MiniGameResult.Aborted());
                return;
            }
            if (phase == Phase.Pick || phase == Phase.Weigh || phase == Phase.Feedback)
            {
                timeLeft -= dt;
                if (timeLeft <= 0f) { timeLeft = 0f; Finish(); }
            }
            switch (phase)
            {
                case Phase.Intro:
                    phaseTimer -= dt;
                    if (phaseTimer <= 0f || ContinuePressed()) Enter(Phase.Pick, 0f);
                    break;
                case Phase.Pick:
                    var move = MovePressed();
                    if (move != Vector2Int.zero) MoveCursor(move);
                    else if (EnterPressed()) OpenDrawer(cursor);
                    break;
                case Phase.Weigh:
                    var kb = Keyboard.current;
                    var pad = Gamepad.current;
                    bool holding = (kb != null && kb.spaceKey.isPressed) || (pad != null && pad.buttonWest.isPressed);
                    if (holding)
                    {
                        holdTime += dt;
                        float rate = Mathf.Lerp(config.weighStartRate, config.weighMaxRate, holdTime / config.weighAccelSeconds);
                        grams += rate * dt;
                        if (grams >= config.scaleMax) { grams = config.scaleMax; Confirm(); break; }
                    }
                    else holdTime = 0f;
                    if (ResetPressed()) grams = 0f;
                    else if (EnterPressed() && grams > 0f) Confirm();
                    RefreshScale();
                    break;
                case Phase.Feedback:
                    phaseTimer -= dt;
                    if (phaseTimer <= 0f)
                    {
                        if (AllDone()) Finish();
                        else Enter(Phase.Pick, 0f);
                    }
                    break;
                case Phase.Summary:
                    phaseTimer -= dt;
                    if (phaseTimer <= 0f || ContinuePressed()) Report();
                    break;
            }
            if (timer != null) timer.text = Loc.Get("dispensary.time", Mathf.CeilToInt(timeLeft));
        }

        // ------------------------------------------------------------------ test hooks

        /// <summary>Tests: open the drawer holding <paramref name="herbId"/> (skips the intro).</summary>
        public void DebugOpen(string herbId)
        {
            if (phase == Phase.Intro) Enter(Phase.Pick, 0f);
            if (phase == Phase.Feedback) phaseTimer = 0f;
            if (phase != Phase.Pick) return;
            int k = drawers.FindIndex(d => d.id == herbId);
            if (k >= 0) { cursor = k; RefreshDrawers(); OpenDrawer(k); }
        }

        /// <summary>Tests: put exactly <paramref name="g"/> grams on the scale and tip it in.</summary>
        public void DebugWeigh(float g)
        {
            if (phase != Phase.Weigh) return;
            grams = g;
            Confirm();
        }

        public void DebugSkipFeedback() { if (phase == Phase.Feedback) phaseTimer = 0f; }
        public void DebugContinue() { if (phase == Phase.Summary) phaseTimer = 0f; }

        // ------------------------------------------------------------------ rules

        void MoveCursor(Vector2Int d)
        {
            int cols = Mathf.Max(1, config.columns);
            int x = cursor % cols + d.x, y = cursor / cols - d.y;
            int rows = (drawers.Count + cols - 1) / cols;
            x = (x + cols) % cols;
            y = (y + rows) % rows;
            cursor = Mathf.Clamp(y * cols + x, 0, drawers.Count - 1);
            RefreshDrawers();
        }

        void OpenDrawer(int index)
        {
            var herb = drawers[index];
            int item = System.Array.FindIndex(formula.items, it => it.herbId == herb.id);
            if (item < 0)
            {
                timeLeft -= config.wrongDrawerPenalty;
                ShowFeedback(Loc.Get("dispensary.not_on_slip", Loc.Get(herb.nameKey), config.wrongDrawerPenalty), config.badColor);
                return;
            }
            if (itemDone[item])
            {
                ShowFeedback(Loc.Get("dispensary.already", Loc.Get(herb.nameKey)), config.mutedColor);
                return;
            }
            weighingItem = item;
            grams = 0f; holdTime = 0f;
            scaleTitle.text = Loc.Get("dispensary.weighing", Loc.Get(herb.nameKey), formula.items[item].grams);
            Enter(Phase.Weigh, 0f);
            RefreshScale();
        }

        void Confirm()
        {
            int item = weighingItem;
            var line = formula.items[item];
            float off = Mathf.Abs(grams - line.grams);
            int p = grams >= config.scaleMax ? 0 : off <= config.perfectTolerance ? 2 : off <= config.okTolerance ? 1 : 0;
            itemPoints[item] = p; itemGrams[item] = grams; itemDone[item] = true;
            points += p;
            string name = Loc.Get(HerbName(line.herbId));
            if (grams >= config.scaleMax) ShowFeedback(Loc.Get("dispensary.spilled", name), config.badColor);
            else if (p == 2) ShowFeedback(Loc.Get("dispensary.perfect", name, grams), config.goodColor);
            else if (p == 1) ShowFeedback(Loc.Get("dispensary.ok", name, grams, line.grams), config.goodColor);
            else ShowFeedback(Loc.Get("dispensary.off", name, grams, line.grams), config.badColor);
            weighingItem = -1;
            RefreshSlip();
        }

        void ShowFeedback(string text, Color color)
        {
            feedback.text = text;
            feedback.color = color;
            Enter(Phase.Feedback, config.feedbackSeconds);
        }

        bool AllDone()
        {
            foreach (bool d in itemDone) if (!d) return false;
            return true;
        }

        void Finish()
        {
            if (phase == Phase.Summary) return;
            playGroup.SetActive(false);
            scaleGroup.SetActive(false);
            intro.gameObject.SetActive(true);
            string grade = points >= MaxPoints ? Loc.Get("dispensary.grade_perfect")
                : points * 3 >= MaxPoints * 2 ? Loc.Get("dispensary.grade_good") : Loc.Get("dispensary.grade_poor");
            intro.text = Loc.Get("dispensary.summary", Loc.Get(formula.nameKey), points, MaxPoints, grade);
            hint.text = Loc.Get("dispensary.hint_continue");
            Enter(Phase.Summary, config.summarySeconds);
        }

        void Report()
        {
            int credits = points >= Mathf.CeilToInt(MaxPoints * config.creditsMinRatio) ? config.credits : 0;
            float mood = points * config.moodPerPoint + (points >= MaxPoints ? config.moodPerfectBonus : 0f);
            Complete(new MiniGameResult
            {
                outcome = MiniGameOutcome.Completed,
                score = points,
                maxScore = MaxPoints,
                creditsDelta = credits,
                moodDelta = mood,
                energyDelta = -config.energyCost,
                summaryKey = "dispensary.result_toast",
                summaryArgs = new object[] { Loc.Get(formula.nameKey), points, MaxPoints, credits },
            });
        }

        string HerbName(string id)
        {
            foreach (var h in config.herbs) if (h.id == id) return h.nameKey;
            return id;
        }

        void Enter(Phase p, float seconds)
        {
            phase = p;
            phaseTimer = seconds;
            if (p == Phase.Pick || p == Phase.Weigh)
            {
                intro.gameObject.SetActive(false);
                playGroup.SetActive(true);
                scaleGroup.SetActive(p == Phase.Weigh);
                if (p == Phase.Pick) feedback.text = "";
                hint.text = Loc.Get(p == Phase.Pick ? "dispensary.hint_pick" : "dispensary.hint_weigh");
                RefreshDrawers();
            }
            if (p == Phase.Feedback) scaleGroup.SetActive(false);
        }

        // ------------------------------------------------------------------ view

        void RefreshDrawers()
        {
            for (int i = 0; i < drawerFrames.Length; i++)
                drawerFrames[i].color = i == cursor && phase != Phase.Weigh ? config.selectedColor : new Color(0f, 0f, 0f, 0f);
        }

        void RefreshSlip()
        {
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < formula.items.Length; i++)
            {
                var line = formula.items[i];
                string name = Loc.Get(HerbName(line.herbId));
                string status = !itemDone[i] ? Loc.Get("dispensary.line_todo")
                    : itemPoints[i] == 2 ? Loc.Get("dispensary.line_perfect", itemGrams[i])
                    : itemPoints[i] == 1 ? Loc.Get("dispensary.line_ok", itemGrams[i])
                    : Loc.Get("dispensary.line_bad", itemGrams[i]);
                sb.Append(Loc.Get("dispensary.line", name, line.grams, status)).Append('\n');
            }
            slipLines.text = sb.ToString();
        }

        void RefreshScale()
        {
            if (weighingItem < 0) return;
            float target = formula.items[weighingItem].grams;
            scaleFill.sizeDelta = new Vector2(scaleWidth * Mathf.Clamp01(grams / config.scaleMax), scaleFill.sizeDelta.y);
            scaleTarget.anchoredPosition = new Vector2(scaleWidth * Mathf.Clamp01(target / config.scaleMax), 0f);
            scaleText.text = Loc.Get("dispensary.grams", grams);
        }

        void BuildView()
        {
            font = UiFont.Create(config.fontNames, config.fontBaseSize, out ownsFont);
            var canvasRect = UiBuild.CreateRect("DispensaryCanvas", transform);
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
            title.text = Loc.Get("dispensary.title");
            timer = T("Timer", board, config.titleFontSize, config.badColor, TextAnchor.MiddleRight);
            UiBuild.Place(timer.rectTransform, top, new Vector2(0f, -30f), new Vector2(inner, 60f));

            intro = T("Intro", board, config.slipFontSize, config.textColor, TextAnchor.MiddleCenter);
            intro.horizontalOverflow = HorizontalWrapMode.Wrap;
            UiBuild.Place(intro.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 10f), new Vector2(inner - 160f, 600f));
            var lines = new System.Text.StringBuilder(Loc.Get("dispensary.intro", config.timeLimit, config.wrongDrawerPenalty, config.perfectTolerance));
            lines.Append("\n\n").Append(Loc.Get(formula.nameKey)).Append(" — ").Append(Loc.Get(formula.noteKey));
            intro.text = lines.ToString();

            playGroup = UiBuild.CreateRect("Play", board).gameObject;
            var pg = (RectTransform)playGroup.transform;
            UiBuild.Stretch(pg);

            // Prescription slip (left) and 百子柜 (right), centred together.
            int cols = Mathf.Max(1, config.columns);
            int rows = (drawers.Count + cols - 1) / cols;
            var cell = config.drawerSize + Vector2.one * config.drawerSpacing;
            var cabSize = new Vector2(cols * cell.x + config.drawerSpacing * 2f, rows * cell.y + config.drawerSpacing * 2f);
            const float Gap = 40f;
            float total = config.slipSize.x + Gap + cabSize.x;
            var slip = UiBuild.CreateImage("Slip", pg, config.slipColor).rectTransform;
            float slipX = -total * 0.5f + config.slipSize.x * 0.5f;
            UiBuild.Place(slip, new Vector2(0.5f, 0.5f), new Vector2(slipX, -20f), config.slipSize);
            var band = UiBuild.CreateImage("Band", slip, config.accentColor).rectTransform;
            band.anchorMin = new Vector2(0f, 1f); band.anchorMax = new Vector2(1f, 1f);
            band.offsetMin = new Vector2(0f, -14f); band.offsetMax = Vector2.zero;
            var slipHead = T("Head", slip, config.smallFontSize, config.mutedColor, TextAnchor.MiddleCenter);
            UiBuild.Place(slipHead.rectTransform, top, new Vector2(0f, -26f), new Vector2(config.slipSize.x - 40f, 36f));
            slipHead.text = Loc.Get("dispensary.slip_head");
            slipTitle = T("Formula", slip, config.titleFontSize, config.accentColor, TextAnchor.MiddleCenter);
            UiBuild.Place(slipTitle.rectTransform, top, new Vector2(0f, -66f), new Vector2(config.slipSize.x - 40f, 56f));
            slipTitle.text = Loc.Get(formula.nameKey);
            slipNote = T("Note", slip, config.smallFontSize - 2, config.mutedColor, TextAnchor.UpperCenter);
            slipNote.horizontalOverflow = HorizontalWrapMode.Wrap;
            UiBuild.Place(slipNote.rectTransform, top, new Vector2(0f, -128f), new Vector2(config.slipSize.x - 50f, 70f));
            slipNote.text = Loc.Get(formula.noteKey);
            slipLines = T("Lines", slip, config.slipFontSize, config.textColor, TextAnchor.UpperLeft);
            slipLines.lineSpacing = 1.3f;
            UiBuild.Place(slipLines.rectTransform, top, new Vector2(0f, -215f), new Vector2(config.slipSize.x - 60f, config.slipSize.y - 215f - 70f));
            var footer = T("Footer", slip, config.smallFontSize - 4, config.mutedColor, TextAnchor.MiddleCenter);
            footer.horizontalOverflow = HorizontalWrapMode.Wrap;
            UiBuild.Place(footer.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 34f), new Vector2(config.slipSize.x - 40f, 50f));
            footer.text = Loc.Get("dispensary.disclaimer");
            RefreshSlip();

            float cabX = slipX + config.slipSize.x * 0.5f + Gap + cabSize.x * 0.5f;
            var cabinet = UiBuild.CreateImage("Cabinet", pg, config.cabinetColor).rectTransform;
            UiBuild.Place(cabinet, new Vector2(0.5f, 0.5f), new Vector2(cabX, 10f), cabSize);
            drawerFrames = new Image[drawers.Count];
            for (int i = 0; i < drawers.Count; i++)
            {
                int cx = i % cols, cy = i / cols;
                var pos = new Vector2(-cabSize.x * 0.5f + config.drawerSpacing + cell.x * (cx + 0.5f),
                                      cabSize.y * 0.5f - config.drawerSpacing - cell.y * (cy + 0.5f));
                var frame = UiBuild.CreateImage("Drawer" + i, cabinet, Color.clear);
                UiBuild.Place(frame.rectTransform, new Vector2(0.5f, 0.5f), pos, config.drawerSize + Vector2.one * 8f);
                drawerFrames[i] = frame;
                var body = UiBuild.CreateImage("Body", frame.rectTransform, config.drawerColor).rectTransform;
                UiBuild.Place(body, new Vector2(0.5f, 0.5f), Vector2.zero, config.drawerSize);
                var label = UiBuild.CreateImage("Label", body, config.drawerLabelColor).rectTransform;
                UiBuild.Place(label, new Vector2(0.5f, 0.5f), new Vector2(0f, 14f), new Vector2(config.drawerSize.x - 34f, 46f));
                var name = T("Name", label, config.drawerFontSize, config.textColor, TextAnchor.MiddleCenter);
                UiBuild.Stretch(name.rectTransform);
                name.text = Loc.Get(drawers[i].nameKey);
                var handle = UiBuild.CreateImage("Handle", body, config.handleColor).rectTransform;
                UiBuild.Place(handle, new Vector2(0.5f, 0.5f), new Vector2(0f, -30f), new Vector2(34f, 12f));
            }

            feedback = T("Feedback", pg, config.slipFontSize, config.goodColor, TextAnchor.MiddleCenter);
            UiBuild.Place(feedback.rectTransform, new Vector2(0.5f, 0f), new Vector2(cabX, 110f), new Vector2(cabSize.x + 80f, 50f));

            // 戥子 weighing panel, over the cabinet.
            scaleGroup = UiBuild.CreateImage("Scale", pg, new Color(config.boardColor.r, config.boardColor.g, config.boardColor.b, 0.97f)).gameObject;
            var sg = (RectTransform)scaleGroup.transform;
            UiBuild.Place(sg, new Vector2(0.5f, 0.5f), new Vector2(cabX, 10f), new Vector2(cabSize.x, 360f));
            scaleTitle = T("ScaleTitle", sg, config.slipFontSize, config.accentColor, TextAnchor.MiddleCenter);
            UiBuild.Place(scaleTitle.rectTransform, top, new Vector2(0f, -30f), new Vector2(cabSize.x - 40f, 50f));
            scaleWidth = cabSize.x - 120f;
            var bar = UiBuild.CreateImage("Bar", sg, config.scaleBarColor).rectTransform;
            UiBuild.Place(bar, new Vector2(0.5f, 0.5f), new Vector2(0f, 10f), new Vector2(scaleWidth, 26f));
            scaleFill = UiBuild.CreateImage("Fill", bar, config.scaleFillColor).rectTransform;
            scaleFill.anchorMin = new Vector2(0f, 0f); scaleFill.anchorMax = new Vector2(0f, 1f); scaleFill.pivot = new Vector2(0f, 0.5f);
            scaleFill.anchoredPosition = Vector2.zero; scaleFill.sizeDelta = new Vector2(0f, 0f);
            scaleTarget = UiBuild.CreateImage("Target", bar, config.scaleTargetColor).rectTransform;
            scaleTarget.anchorMin = new Vector2(0f, 0.5f); scaleTarget.anchorMax = new Vector2(0f, 0.5f); scaleTarget.pivot = new Vector2(0.5f, 0.5f);
            scaleTarget.sizeDelta = new Vector2(8f, 54f);
            scaleText = T("Grams", sg, config.scaleFontSize, config.textColor, TextAnchor.MiddleCenter);
            UiBuild.Place(scaleText.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 80f), new Vector2(cabSize.x - 40f, 80f));
            scaleGroup.SetActive(false);

            hint = T("Hint", board, config.smallFontSize, config.mutedColor, TextAnchor.MiddleCenter);
            UiBuild.Place(hint.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 36f), new Vector2(inner, 40f));
            hint.text = Loc.Get("dispensary.hint_continue");
            playGroup.SetActive(false);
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
            if (kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame)) return true;
            var pad = Gamepad.current;
            return pad != null && pad.buttonSouth.wasPressedThisFrame;
        }

        static bool ContinuePressed()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.spaceKey.wasPressedThisFrame) return true;
            return EnterPressed();
        }

        static bool ResetPressed()
        {
            var kb = Keyboard.current;
            if (kb != null && (kb.backspaceKey.wasPressedThisFrame || kb.rKey.wasPressedThisFrame)) return true;
            var pad = Gamepad.current;
            return pad != null && pad.buttonNorth.wasPressedThisFrame;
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
