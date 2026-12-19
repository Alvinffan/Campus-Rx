using System.Collections.Generic;
using CampusRx.Core;
using CampusRx.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace CampusRx.MiniGames.Organic
{
    /// <summary>
    /// 有机化学 · 结构式识别 (organic_chem class): a skeletal formula is drawn; pick its name from four (arrows or
    /// 1–4, Enter). Right = 1 point, right within <see cref="OrganicConfig.fastSeconds"/> = 2. After each answer the
    /// functional group note is shown. Out of time counts as wrong.
    /// </summary>
    public sealed class OrganicController : MiniGameController
    {
        [SerializeField] OrganicConfig config;

        enum Phase { Intro, Ask, Feedback, Summary }

        Phase phase;
        float phaseTimer, questionTime;
        readonly List<OrganicMolecule> order = new List<OrganicMolecule>();
        readonly List<int> optionMolecules = new List<int>(); // indices into config.molecules
        System.Random rng;
        int question, cursor, points, right, answerIndex;

        // view
        GameObject root;
        Font font;
        bool ownsFont;
        Text title, counter, intro, hint, feedback, note, timerText;
        GameObject play;
        RectTransform drawing, molecule;
        Image[] optionBacks;
        Text[] optionTexts;

        public int Question => question;
        public int QuestionCount => order.Count;
        public int Points => points;
        public int MaxPoints => order.Count * 2;
        public bool IsAsking => phase == Phase.Ask;
        public int CorrectOption => answerIndex;
        public string CurrentId => question < order.Count ? order[question].id : null;
        public int DrawnBonds { get; private set; }

        protected override void OnBegin(MiniGameRequest request)
        {
            if (config == null || config.molecules.Length < config.options)
            {
                Debug.LogError("[Campus Rx] Organic: no OrganicConfig / too few molecules.", this);
                Complete(MiniGameResult.Aborted());
                return;
            }
            rng = new System.Random(request.seed);
            var pool = new List<OrganicMolecule>(config.molecules);
            order.Clear();
            int n = Mathf.Min(config.questions, pool.Count);
            for (int i = 0; i < n; i++)
            {
                int k = rng.Next(pool.Count);
                order.Add(pool[k]);
                pool.RemoveAt(k);
            }
            question = points = right = 0;
            BuildView();
            intro.text = Loc.Get("organic.intro", order.Count, config.secondsPerQuestion, config.fastSeconds);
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
            if (EscPressed()) { Complete(MiniGameResult.Aborted()); return; }
            switch (phase)
            {
                case Phase.Intro:
                    phaseTimer -= dt;
                    if (phaseTimer <= 0f || EnterPressed()) Ask();
                    break;
                case Phase.Ask:
                    questionTime += dt;
                    float left = config.secondsPerQuestion - questionTime;
                    timerText.text = Loc.Get("organic.time", Mathf.Max(0, Mathf.CeilToInt(left)));
                    timerText.color = left <= 3f ? config.badColor : config.mutedColor;
                    if (left <= 0f) { Answer(-1); break; }
                    int num = NumberPressed();
                    if (num >= 0 && num < optionMolecules.Count) { cursor = num; Answer(num); break; }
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

        /// <summary>Tests: answer option <paramref name="i"/> now (skips the intro / feedback).</summary>
        public void DebugAnswer(int i, float afterSeconds = 1f)
        {
            if (phase == Phase.Intro) Ask();
            if (phase == Phase.Feedback) Next();
            if (phase != Phase.Ask) return;
            questionTime = afterSeconds;
            cursor = i;
            Answer(i);
        }

        public void DebugContinue()
        {
            if (phase == Phase.Feedback) Next();
            else if (phase == Phase.Summary) phaseTimer = 0f;
        }

        public void DebugStart() { if (phase == Phase.Intro) Ask(); }

        // ------------------------------------------------------------------ rules

        void Ask()
        {
            var mol = order[question];
            int self = System.Array.IndexOf(config.molecules, mol);
            optionMolecules.Clear();
            var others = new List<int>();
            for (int i = 0; i < config.molecules.Length; i++) if (i != self) others.Add(i);
            int count = Mathf.Min(config.options, others.Count + 1);
            for (int i = 0; i < count - 1; i++)
            {
                int k = rng.Next(others.Count);
                optionMolecules.Add(others[k]);
                others.RemoveAt(k);
            }
            answerIndex = rng.Next(count);
            optionMolecules.Insert(answerIndex, self);
            for (int i = 0; i < optionBacks.Length; i++)
            {
                bool used = i < optionMolecules.Count;
                optionBacks[i].gameObject.SetActive(used);
                if (used) optionTexts[i].text = (i + 1) + ".  " + Loc.Get(config.molecules[optionMolecules[i]].nameKey);
            }
            cursor = 0;
            questionTime = 0f;
            DrawMolecule(mol);
            counter.text = Loc.Get("organic.counter", question + 1, order.Count, points);
            feedback.text = "";
            note.text = "";
            Enter(Phase.Ask, 0f);
            RefreshOptions();
        }

        void Answer(int i)
        {
            var mol = order[question];
            bool ok = i == answerIndex;
            bool fast = ok && questionTime <= config.fastSeconds;
            if (ok) { right++; points += fast ? 2 : 1; }
            feedback.text = i < 0 ? Loc.Get("organic.timeout", Loc.Get(mol.nameKey))
                : ok ? Loc.Get(fast ? "organic.right_fast" : "organic.right", Loc.Get(mol.nameKey))
                : Loc.Get("organic.wrong", Loc.Get(mol.nameKey));
            feedback.color = ok ? config.goodColor : config.badColor;
            note.text = Loc.Get(mol.noteKey);
            counter.text = Loc.Get("organic.counter", question + 1, order.Count, points);
            for (int k = 0; k < optionBacks.Length; k++)
                optionBacks[k].color = k == answerIndex ? config.rightColor : k == i ? config.wrongColor : config.optionColor;
            Enter(Phase.Feedback, config.feedbackSeconds);
        }

        void Next()
        {
            question++;
            if (question < order.Count) Ask();
            else Finish();
        }

        void Finish()
        {
            play.SetActive(false);
            intro.gameObject.SetActive(true);
            string grade = points >= MaxPoints ? Loc.Get("organic.grade_perfect")
                : points * 3 >= MaxPoints * 2 ? Loc.Get("organic.grade_good") : Loc.Get("organic.grade_poor");
            intro.text = Loc.Get("organic.summary", right, order.Count, points, MaxPoints, grade);
            hint.text = Loc.Get("organic.hint_continue");
            Enter(Phase.Summary, config.summarySeconds);
        }

        void Report()
        {
            int credits = points >= Mathf.CeilToInt(MaxPoints * config.creditsMinRatio) ? config.credits : 0;
            Complete(new MiniGameResult
            {
                outcome = MiniGameOutcome.Completed,
                score = points,
                maxScore = MaxPoints,
                creditsDelta = credits,
                moodDelta = points * config.moodPerPoint + (points >= MaxPoints ? config.moodPerfectBonus : 0f),
                energyDelta = -config.energyCost,
                summaryKey = "organic.result_toast",
                summaryArgs = new object[] { right, order.Count, points, MaxPoints, credits },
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
                hint.text = Loc.Get("organic.hint_play");
            }
        }

        void MoveCursor(Vector2Int d)
        {
            int n = optionMolecules.Count;
            int x = cursor % 2, y = cursor / 2;
            x = (x + d.x + 2) % 2;
            y = (y - d.y + (n + 1) / 2) % ((n + 1) / 2);
            cursor = Mathf.Clamp(y * 2 + x, 0, n - 1);
            RefreshOptions();
        }

        void RefreshOptions()
        {
            for (int i = 0; i < optionBacks.Length; i++)
                optionBacks[i].color = i == cursor ? config.selectedColor : config.optionColor;
        }

        // ------------------------------------------------------------------ drawing

        void DrawMolecule(OrganicMolecule mol)
        {
            if (molecule != null) Destroy(molecule.gameObject);
            molecule = UiBuild.CreateRect("Molecule", drawing);
            UiBuild.Stretch(molecule);
            DrawnBonds = 0;
            if (mol.atoms.Length == 0) return;
            var min = mol.atoms[0].position; var max = min;
            foreach (var a in mol.atoms) { min = Vector2.Min(min, a.position); max = Vector2.Max(max, a.position); }
            var span = max - min;
            float scale = config.bondLength;
            var room = config.drawingSize - new Vector2(160f, 120f);
            if (span.x > 0.01f) scale = Mathf.Min(scale, room.x / span.x);
            if (span.y > 0.01f) scale = Mathf.Min(scale, room.y / span.y);
            var centre = (min + max) * 0.5f;
            Vector2 P(int i) => (mol.atoms[i].position - centre) * scale;

            // Ring centre (for drawing a double bond's second line inside the ring).
            foreach (var b in mol.bonds)
            {
                if (b.a < 0 || b.b < 0 || b.a >= mol.atoms.Length || b.b >= mol.atoms.Length) continue;
                Vector2 pa = P(b.a), pb = P(b.b);
                Vector2 dir = (pb - pa).normalized, side = new Vector2(-dir.y, dir.x);
                // Shorten the ends at labelled atoms so the line doesn't run into the letters.
                if (!string.IsNullOrEmpty(mol.atoms[b.a].label)) pa += dir * config.atomFontSize * 0.5f;
                if (!string.IsNullOrEmpty(mol.atoms[b.b].label)) pb -= dir * config.atomFontSize * 0.5f;
                if (b.order <= 1) Line(pa, pb);
                else if (b.order == 2)
                {
                    var off = side * config.doubleBondGap * 0.5f;
                    Line(pa + off, pb + off);
                    Line(pa - off, pb - off);
                }
                else
                {
                    var off = side * config.doubleBondGap;
                    Line(pa, pb); Line(pa + off, pb + off); Line(pa - off, pb - off);
                }
                DrawnBonds++;
            }
            for (int i = 0; i < mol.atoms.Length; i++)
            {
                string label = mol.atoms[i].label;
                if (string.IsNullOrEmpty(label)) continue;
                var t = T("Atom", molecule, config.atomFontSize, label.StartsWith("N") ? config.nitrogenColor : config.oxygenColor, TextAnchor.MiddleCenter);
                t.fontStyle = FontStyle.Bold;
                UiBuild.Place(t.rectTransform, new Vector2(0.5f, 0.5f), P(i), new Vector2(config.atomFontSize * 2.4f, config.atomFontSize * 1.3f));
                t.text = label;
            }
        }

        void Line(Vector2 a, Vector2 b)
        {
            var img = UiBuild.CreateImage("Bond", molecule, config.bondColor);
            var rt = img.rectTransform;
            UiBuild.Place(rt, new Vector2(0.5f, 0.5f), (a + b) * 0.5f, new Vector2((b - a).magnitude + config.bondThickness * 0.5f, config.bondThickness));
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = (a + b) * 0.5f;
            rt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(b.y - a.y, b.x - a.x) * Mathf.Rad2Deg);
        }

        void BuildView()
        {
            font = UiFont.Create(config.fontNames, config.fontBaseSize, out ownsFont);
            var canvasRect = UiBuild.CreateRect("OrganicCanvas", transform);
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
            title.text = Loc.Get("organic.title");
            counter = T("Counter", board, config.bodyFontSize, config.mutedColor, TextAnchor.MiddleRight);
            UiBuild.Place(counter.rectTransform, top, new Vector2(0f, -30f), new Vector2(inner, 60f));

            intro = T("Intro", board, config.bodyFontSize, config.textColor, TextAnchor.MiddleCenter);
            intro.horizontalOverflow = HorizontalWrapMode.Wrap;
            UiBuild.Place(intro.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(inner - 200f, 600f));

            play = UiBuild.CreateRect("Play", board).gameObject;
            var pg = (RectTransform)play.transform;
            UiBuild.Stretch(pg);
            drawing = UiBuild.CreateImage("Drawing", pg, config.drawingColor).rectTransform;
            UiBuild.Place(drawing, top, new Vector2(0f, -100f), config.drawingSize);
            var ask = T("Ask", drawing, config.smallFontSize, config.mutedColor, TextAnchor.MiddleLeft);
            UiBuild.Place(ask.rectTransform, top, new Vector2(0f, -24f), new Vector2(config.drawingSize.x - 40f, 36f));
            ask.text = Loc.Get("organic.ask");
            timerText = T("Timer", drawing, config.smallFontSize, config.mutedColor, TextAnchor.MiddleRight);
            UiBuild.Place(timerText.rectTransform, top, new Vector2(0f, -24f), new Vector2(config.drawingSize.x - 40f, 36f));

            float optTop = -100f - config.drawingSize.y - 30f;
            optionBacks = new Image[config.options];
            optionTexts = new Text[config.options];
            for (int i = 0; i < config.options; i++)
            {
                int cx = i % 2, cy = i / 2;
                var pos = new Vector2((cx - 0.5f) * (config.optionSize.x + 24f), optTop - cy * (config.optionSize.y + 16f));
                optionBacks[i] = UiBuild.CreateImage("Option" + i, pg, config.optionColor);
                UiBuild.Place(optionBacks[i].rectTransform, top, pos, config.optionSize);
                optionTexts[i] = T("Text", optionBacks[i].rectTransform, config.optionFontSize, config.textColor, TextAnchor.MiddleLeft);
                UiBuild.Place(optionTexts[i].rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, config.optionSize - new Vector2(40f, 0f));
            }
            float fbTop = optTop - 2 * (config.optionSize.y + 16f) - 4f;
            feedback = T("Feedback", pg, config.bodyFontSize, config.goodColor, TextAnchor.MiddleCenter);
            UiBuild.Place(feedback.rectTransform, top, new Vector2(0f, fbTop), new Vector2(inner, 44f));
            note = T("Note", pg, config.smallFontSize, config.mutedColor, TextAnchor.MiddleCenter);
            UiBuild.Place(note.rectTransform, top, new Vector2(0f, fbTop - 44f), new Vector2(inner, 40f));

            hint = T("Hint", board, config.smallFontSize, config.mutedColor, TextAnchor.MiddleCenter);
            UiBuild.Place(hint.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 30f), new Vector2(inner, 40f));
            hint.text = Loc.Get("organic.hint_continue");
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
