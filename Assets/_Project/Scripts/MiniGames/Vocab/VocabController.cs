using System.Collections.Generic;
using CampusRx.Core;
using CampusRx.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace CampusRx.MiniGames.Vocab
{
    /// <summary>
    /// 药学英语 · 词卡配对 (english class): a face-down grid of cards, half English pharmacy terms and half their
    /// meanings. Arrows move, Enter flips; two cards that belong together stay up. Every pair is worth 2 points;
    /// each mismatch after <see cref="VocabConfig.freeMistakes"/> costs one. The round ends when all pairs are found
    /// or time runs out.
    /// </summary>
    public sealed class VocabController : MiniGameController
    {
        [SerializeField] VocabConfig config;

        enum Phase { Intro, Play, Mismatch, Summary }

        struct Card { public int pair; public bool meaning, up, matched; }

        Phase phase;
        float phaseTimer, timeLeft;
        readonly List<VocabPair> dealt = new List<VocabPair>();
        Card[] cards;
        int cursor, first = -1, second = -1, found, mistakes;

        // view
        GameObject root;
        Font font;
        bool ownsFont;
        Text title, timer, status, intro, hint;
        GameObject grid;
        Image[] frames, faces;
        Text[] labels;

        public int CardCount => cards != null ? cards.Length : 0;
        public int PairsFound => found;
        public int Mistakes => mistakes;
        public int Points => Mathf.Max(0, found * 2 - Mathf.Max(0, mistakes - config.freeMistakes));
        public int MaxPoints => dealt.Count * 2;
        public bool IsPlaying => phase == Phase.Play;
        public bool IsFaceUp(int i) => cards[i].up || cards[i].matched;
        public bool IsMatched(int i) => cards[i].matched;

        /// <summary>Tests: the index of the card that matches card <paramref name="i"/>.</summary>
        public int PartnerOf(int i)
        {
            for (int k = 0; k < cards.Length; k++)
                if (k != i && cards[k].pair == cards[i].pair) return k;
            return -1;
        }

        protected override void OnBegin(MiniGameRequest request)
        {
            if (config == null || config.pairs.Length < 2)
            {
                Debug.LogError("[Campus Rx] Vocab: no VocabConfig / pairs.", this);
                Complete(MiniGameResult.Aborted());
                return;
            }
            var rng = new System.Random(request.seed);
            var pool = new List<VocabPair>(config.pairs);
            dealt.Clear();
            int n = Mathf.Min(config.pairsPerRound, pool.Count);
            for (int i = 0; i < n; i++)
            {
                int k = rng.Next(pool.Count);
                dealt.Add(pool[k]);
                pool.RemoveAt(k);
            }
            cards = new Card[n * 2];
            for (int i = 0; i < n; i++)
            {
                cards[i * 2] = new Card { pair = i, meaning = false };
                cards[i * 2 + 1] = new Card { pair = i, meaning = true };
            }
            for (int i = cards.Length - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (cards[i], cards[j]) = (cards[j], cards[i]);
            }
            cursor = 0; first = second = -1; found = mistakes = 0;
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
            if (EscPressed()) { Complete(MiniGameResult.Aborted()); return; }
            if (phase == Phase.Play || phase == Phase.Mismatch)
            {
                timeLeft -= dt;
                if (timeLeft <= 0f) { timeLeft = 0f; Finish(); }
            }
            switch (phase)
            {
                case Phase.Intro:
                    phaseTimer -= dt;
                    if (phaseTimer <= 0f || ContinuePressed()) Enter(Phase.Play, 0f);
                    break;
                case Phase.Play:
                    var move = MovePressed();
                    if (move != Vector2Int.zero) MoveCursor(move);
                    else if (EnterPressed()) Flip(cursor);
                    break;
                case Phase.Mismatch:
                    phaseTimer -= dt;
                    if (phaseTimer <= 0f || EnterPressed()) HideMismatch();
                    break;
                case Phase.Summary:
                    phaseTimer -= dt;
                    if (phaseTimer <= 0f || ContinuePressed()) Report();
                    break;
            }
            if (timer != null) timer.text = Loc.Get("vocab.time", Mathf.CeilToInt(timeLeft));
        }

        // ------------------------------------------------------------------ test hooks

        /// <summary>Tests: flip card <paramref name="i"/> (skips the intro and any wrong pair still showing).</summary>
        public void DebugFlip(int i)
        {
            if (phase == Phase.Intro) Enter(Phase.Play, 0f);
            if (phase == Phase.Mismatch) HideMismatch();
            if (phase != Phase.Play) return;
            cursor = i;
            Flip(i);
        }

        public void DebugContinue() { if (phase == Phase.Summary) phaseTimer = 0f; }

        // ------------------------------------------------------------------ rules

        void MoveCursor(Vector2Int d)
        {
            int cols = Mathf.Max(1, config.columns);
            int rows = (cards.Length + cols - 1) / cols;
            int x = (cursor % cols + d.x + cols) % cols, y = (cursor / cols - d.y + rows) % rows;
            cursor = Mathf.Clamp(y * cols + x, 0, cards.Length - 1);
            Refresh();
        }

        void Flip(int i)
        {
            if (i < 0 || i >= cards.Length || cards[i].up || cards[i].matched) return;
            cards[i].up = true;
            if (first < 0) { first = i; status.text = ""; Refresh(); return; }
            second = i;
            if (cards[first].pair == cards[second].pair)
            {
                cards[first].matched = cards[second].matched = true;
                found++;
                var p = dealt[cards[i].pair];
                status.text = Loc.Get("vocab.match", Loc.Get(p.termKey), Loc.Get(p.meaningKey));
                status.color = config.goodColor;
                first = second = -1;
                Refresh();
                if (found == dealt.Count) Finish();
                return;
            }
            mistakes++;
            status.text = mistakes > config.freeMistakes ? Loc.Get("vocab.miss_cost") : Loc.Get("vocab.miss", config.freeMistakes - mistakes);
            status.color = config.badColor;
            Enter(Phase.Mismatch, config.mismatchSeconds);
            Refresh();
        }

        void HideMismatch()
        {
            if (first >= 0) cards[first].up = false;
            if (second >= 0) cards[second].up = false;
            first = second = -1;
            Enter(Phase.Play, 0f);
            Refresh();
        }

        void Finish()
        {
            if (phase == Phase.Summary) return;
            grid.SetActive(false);
            status.text = "";
            intro.gameObject.SetActive(true);
            int pts = Points;
            string grade = pts >= MaxPoints ? Loc.Get("vocab.grade_perfect")
                : pts * 3 >= MaxPoints * 2 ? Loc.Get("vocab.grade_good") : Loc.Get("vocab.grade_poor");
            intro.text = Loc.Get("vocab.summary", found, dealt.Count, mistakes, pts, MaxPoints, grade);
            hint.text = Loc.Get("vocab.hint_continue");
            Enter(Phase.Summary, config.summarySeconds);
        }

        void Report()
        {
            int pts = Points;
            int credits = pts >= Mathf.CeilToInt(MaxPoints * config.creditsMinRatio) ? config.credits : 0;
            Complete(new MiniGameResult
            {
                outcome = MiniGameOutcome.Completed,
                score = pts,
                maxScore = MaxPoints,
                creditsDelta = credits,
                moodDelta = pts * config.moodPerPoint + (pts >= MaxPoints ? config.moodPerfectBonus : 0f),
                energyDelta = -config.energyCost,
                summaryKey = "vocab.result_toast",
                summaryArgs = new object[] { found, dealt.Count, pts, MaxPoints, credits },
            });
        }

        void Enter(Phase p, float seconds)
        {
            phase = p;
            phaseTimer = seconds;
            if (p == Phase.Play)
            {
                intro.gameObject.SetActive(false);
                grid.SetActive(true);
                hint.text = Loc.Get("vocab.hint_play");
            }
        }

        // ------------------------------------------------------------------ view

        void Refresh()
        {
            for (int i = 0; i < cards.Length; i++)
            {
                var c = cards[i];
                bool shown = c.up || c.matched;
                bool wrong = phase == Phase.Mismatch && (i == first || i == second);
                faces[i].color = !shown ? config.cardBackColor
                    : c.matched ? config.matchedColor
                    : wrong ? config.wrongColor
                    : c.meaning ? config.meaningFaceColor : config.termFaceColor;
                var p = dealt[c.pair];
                labels[i].text = shown ? Loc.Get(c.meaning ? p.meaningKey : p.termKey) : "?";
                labels[i].color = shown ? config.textColor : config.cardBackMarkColor;
                labels[i].fontStyle = shown && !c.meaning ? FontStyle.Bold : FontStyle.Normal;
                frames[i].color = i == cursor && phase != Phase.Summary ? config.selectedColor : Color.clear;
            }
        }

        void BuildView()
        {
            font = UiFont.Create(config.fontNames, config.fontBaseSize, out ownsFont);
            var canvasRect = UiBuild.CreateRect("VocabCanvas", transform);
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
            title.text = Loc.Get("vocab.title");
            timer = T("Timer", board, config.titleFontSize, config.badColor, TextAnchor.MiddleRight);
            UiBuild.Place(timer.rectTransform, top, new Vector2(0f, -30f), new Vector2(inner, 60f));

            intro = T("Intro", board, config.bodyFontSize, config.textColor, TextAnchor.MiddleCenter);
            intro.horizontalOverflow = HorizontalWrapMode.Wrap;
            UiBuild.Place(intro.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(inner - 200f, 600f));
            intro.text = Loc.Get("vocab.intro", dealt.Count, config.timeLimit, config.freeMistakes);

            grid = UiBuild.CreateRect("Grid", board).gameObject;
            var g = (RectTransform)grid.transform;
            UiBuild.Stretch(g);
            int cols = Mathf.Max(1, config.columns);
            int rows = (cards.Length + cols - 1) / cols;
            var cell = config.cardSize + Vector2.one * config.cardSpacing;
            frames = new Image[cards.Length];
            faces = new Image[cards.Length];
            labels = new Text[cards.Length];
            for (int i = 0; i < cards.Length; i++)
            {
                int cx = i % cols, cy = i / cols;
                var pos = new Vector2(cell.x * (cx - (cols - 1) * 0.5f), -cell.y * (cy - (rows - 1) * 0.5f) + 16f);
                frames[i] = UiBuild.CreateImage("Card" + i, g, Color.clear);
                UiBuild.Place(frames[i].rectTransform, new Vector2(0.5f, 0.5f), pos, config.cardSize + Vector2.one * 10f);
                faces[i] = UiBuild.CreateImage("Face", frames[i].rectTransform, config.cardBackColor);
                UiBuild.Place(faces[i].rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, config.cardSize);
                labels[i] = T("Text", faces[i].rectTransform, config.cardFontSize, config.textColor, TextAnchor.MiddleCenter);
                labels[i].horizontalOverflow = HorizontalWrapMode.Wrap;
                labels[i].resizeTextForBestFit = true;
                labels[i].resizeTextMinSize = config.smallFontSize - 6;
                labels[i].resizeTextMaxSize = config.cardFontSize;
                UiBuild.Place(labels[i].rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, config.cardSize - new Vector2(24f, 16f));
            }

            status = T("Status", board, config.bodyFontSize, config.goodColor, TextAnchor.MiddleCenter);
            UiBuild.Place(status.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 76f), new Vector2(inner, 44f));
            hint = T("Hint", board, config.smallFontSize, config.mutedColor, TextAnchor.MiddleCenter);
            UiBuild.Place(hint.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 36f), new Vector2(inner, 40f));
            hint.text = Loc.Get("vocab.hint_continue");
            grid.SetActive(false);
            Refresh();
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

        static bool ContinuePressed() => EnterPressed();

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
