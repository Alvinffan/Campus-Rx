using System.Collections.Generic;
using CampusRx.Core;
using CampusRx.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace CampusRx.MiniGames.Shelving
{
    /// <summary>
    /// 整理书籍: a cart of returned books, one at a time. Each card shows the title and the call number (索书号);
    /// pick the shelf whose class letter matches (←/→ then Enter, or 1–n). Some labels are smudged, so only the
    /// title tells where the book goes. Wrong shelves cost seconds. Score = books shelved correctly.
    /// The library job pays by the score (LibraryDesk); this game only reports it.
    /// </summary>
    public sealed class ShelvingController : MiniGameController
    {
        [SerializeField] ShelvingConfig config;

        enum Phase { Intro, Play, Feedback, Summary }

        Phase phase;
        float phaseTimer, timeLeft;
        readonly List<ShelvingBook> cart = new List<ShelvingBook>();
        readonly List<string> callNumbers = new List<string>();
        int index, selected, score;
        bool lastCorrect;

        // view
        GameObject root;
        Font font;
        bool ownsFont;
        Text title, timer, counter, bookTitle, callNumber, feedback, hint, intro;
        GameObject playGroup;
        Image[] shelfFrames;

        public int Score => score;
        public int BookCount => cart.Count;
        public bool IsPlaying => phase == Phase.Play;
        /// <summary>Tests: the shelf index the current book belongs on.</summary>
        public int DebugCorrectShelf => index < cart.Count ? SectionIndex(cart[index].letter) : -1;

        protected override void OnBegin(MiniGameRequest request)
        {
            if (config == null || config.sections.Length == 0 || config.books.Length == 0)
            {
                Debug.LogError("[Campus Rx] Shelving: no ShelvingConfig / sections / books.", this);
                Complete(MiniGameResult.Aborted());
                return;
            }
            var rng = new System.Random(request.seed);
            var pool = new List<ShelvingBook>(config.books);
            int count = request.questionCount > 0 ? request.questionCount : config.booksPerRound;
            cart.Clear(); callNumbers.Clear();
            for (int i = 0; i < count; i++)
            {
                if (pool.Count == 0) pool.AddRange(config.books);
                int k = rng.Next(pool.Count);
                var book = pool[k];
                pool.RemoveAt(k);
                cart.Add(book);
                callNumbers.Add($"{book.letter}{rng.Next(1, 99)}/{rng.Next(100, 9999):0000}");
            }
            index = 0; score = 0; selected = 0;
            timeLeft = config.timeLimit;
            BuildView();
            SetPhase(Phase.Intro, config.introSeconds);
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
            switch (phase)
            {
                case Phase.Intro:
                    phaseTimer -= dt;
                    if (phaseTimer <= 0f || ContinuePressed()) { SetPhase(Phase.Play, 0f); ShowBook(); }
                    break;
                case Phase.Play:
                    timeLeft -= dt;
                    if (timeLeft <= 0f) { timeLeft = 0f; Finish(); break; }
                    int move = MovePressed();
                    if (move != 0) { selected = (selected + move + config.sections.Length) % config.sections.Length; RefreshShelves(); }
                    int pick = NumberPressed();
                    if (pick >= 0 && pick < config.sections.Length) { selected = pick; RefreshShelves(); Shelve(); }
                    else if (ContinuePressed()) Shelve();
                    break;
                case Phase.Feedback:
                    timeLeft -= dt;
                    phaseTimer -= dt;
                    if (timeLeft <= 0f) { timeLeft = 0f; Finish(); break; }
                    if (phaseTimer <= 0f)
                    {
                        index++;
                        if (index >= cart.Count) Finish();
                        else { SetPhase(Phase.Play, 0f); ShowBook(); }
                    }
                    break;
                case Phase.Summary:
                    phaseTimer -= dt;
                    if (phaseTimer <= 0f || ContinuePressed())
                        Complete(new MiniGameResult { outcome = MiniGameOutcome.Completed, score = score, maxScore = cart.Count });
                    break;
            }
            if (timer != null) timer.text = Loc.Get("shelving.time", Mathf.CeilToInt(timeLeft));
        }

        /// <summary>Tests / gamepad-less automation: shelve the current book on shelf <paramref name="shelf"/>.</summary>
        public void DebugShelve(int shelf)
        {
            if (phase == Phase.Intro) { SetPhase(Phase.Play, 0f); ShowBook(); }
            if (phase != Phase.Play) return;
            selected = Mathf.Clamp(shelf, 0, config.sections.Length - 1);
            Shelve();
        }

        /// <summary>Tests: leave the summary now.</summary>
        public void DebugContinue() { if (phase == Phase.Summary) phaseTimer = 0f; }

        /// <summary>Tests: skip the feedback pause.</summary>
        public void DebugSkipFeedback() { if (phase == Phase.Feedback) phaseTimer = 0f; }

        void Shelve()
        {
            var book = cart[index];
            lastCorrect = config.sections[selected].letter == book.letter;
            if (lastCorrect)
            {
                score++;
                feedback.color = config.goodColor;
                feedback.text = Loc.Get("shelving.right");
            }
            else
            {
                timeLeft -= config.wrongPenaltySeconds;
                int right = SectionIndex(book.letter);
                feedback.color = config.badColor;
                feedback.text = Loc.Get("shelving.wrong", right >= 0 ? config.sections[right].letter : "?",
                    right >= 0 ? Loc.Get(config.sections[right].nameKey) : "", config.wrongPenaltySeconds);
            }
            SetPhase(Phase.Feedback, config.feedbackSeconds);
        }

        void Finish()
        {
            playGroup.SetActive(false);
            intro.gameObject.SetActive(true);
            string grade = score >= cart.Count ? Loc.Get("shelving.grade_perfect")
                : score * 3 >= cart.Count * 2 ? Loc.Get("shelving.grade_good") : Loc.Get("shelving.grade_poor");
            intro.text = Loc.Get("shelving.summary", score, cart.Count, grade);
            hint.text = Loc.Get("shelving.hint_continue");
            SetPhase(Phase.Summary, config.summarySeconds);
        }

        void SetPhase(Phase p, float seconds)
        {
            phase = p;
            phaseTimer = seconds;
            if (p == Phase.Play)
            {
                intro.gameObject.SetActive(false);
                playGroup.SetActive(true);
                feedback.text = "";
                hint.text = Loc.Get("shelving.hint", config.sections.Length);
            }
        }

        void ShowBook()
        {
            var book = cart[index];
            bookTitle.text = Loc.Get(book.titleKey);
            bool smudged = config.smudgeEvery > 0 && (index + 1) % config.smudgeEvery == 0;
            callNumber.text = smudged ? Loc.Get("shelving.smudged") : Loc.Get("shelving.call", callNumbers[index]);
            counter.text = Loc.Get("shelving.counter", index + 1, cart.Count, score);
            RefreshShelves();
        }

        void RefreshShelves()
        {
            for (int i = 0; i < shelfFrames.Length; i++)
                shelfFrames[i].color = i == selected ? config.selectedColor : new Color(0f, 0f, 0f, 0f);
        }

        int SectionIndex(string letter)
        {
            for (int i = 0; i < config.sections.Length; i++)
                if (config.sections[i].letter == letter) return i;
            return -1;
        }

        // ------------------------------------------------------------------ view

        void BuildView()
        {
            font = UiFont.Create(config.fontNames, config.fontBaseSize, out ownsFont);
            var canvasRect = UiBuild.CreateRect("ShelvingCanvas", transform);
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
            float inner = config.boardSize.x - 120f;
            var top = new Vector2(0.5f, 1f);

            title = T("Title", board, config.titleFontSize, config.accentColor, TextAnchor.MiddleLeft);
            UiBuild.Place(title.rectTransform, top, new Vector2(0f, -55f), new Vector2(inner, 60f));
            title.text = Loc.Get("shelving.title");
            timer = T("Timer", board, config.titleFontSize, config.badColor, TextAnchor.MiddleRight);
            UiBuild.Place(timer.rectTransform, top, new Vector2(0f, -55f), new Vector2(inner, 60f));

            intro = T("Intro", board, config.callFontSize, config.textColor, TextAnchor.MiddleCenter);
            intro.horizontalOverflow = HorizontalWrapMode.Wrap;
            UiBuild.Place(intro.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 20f), new Vector2(inner - 100f, 520f));
            var lines = new System.Text.StringBuilder(Loc.Get("shelving.intro", config.timeLimit, config.wrongPenaltySeconds));
            foreach (var s in config.sections) lines.Append('\n').Append(s.letter).Append("  ").Append(Loc.Get(s.nameKey));
            intro.text = lines.ToString();

            playGroup = UiBuild.CreateRect("Play", board).gameObject;
            var pg = (RectTransform)playGroup.transform;
            UiBuild.Stretch(pg);
            counter = T("Counter", pg, config.smallFontSize, config.mutedColor, TextAnchor.MiddleLeft);
            UiBuild.Place(counter.rectTransform, top, new Vector2(0f, -110f), new Vector2(inner, 40f));
            var card = UiBuild.CreateImage("Card", pg, config.cardColor).rectTransform;
            UiBuild.Place(card, top, new Vector2(0f, -150f - config.bookCardSize.y * 0.5f), config.bookCardSize);
            var spine = UiBuild.CreateImage("Spine", card, config.accentColor).rectTransform;
            spine.anchorMin = new Vector2(0f, 0f); spine.anchorMax = new Vector2(0f, 1f);
            spine.offsetMin = Vector2.zero; spine.offsetMax = new Vector2(26f, 0f);
            bookTitle = T("BookTitle", card, config.bookFontSize, config.textColor, TextAnchor.MiddleCenter);
            UiBuild.Place(bookTitle.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(13f, 35f), new Vector2(config.bookCardSize.x - 60f, 80f));
            callNumber = T("Call", card, config.callFontSize, config.mutedColor, TextAnchor.MiddleCenter);
            UiBuild.Place(callNumber.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(13f, -50f), new Vector2(config.bookCardSize.x - 60f, 60f));
            feedback = T("Feedback", pg, config.callFontSize, config.goodColor, TextAnchor.MiddleCenter);
            UiBuild.Place(feedback.rectTransform, top, new Vector2(0f, -150f - config.bookCardSize.y - 40f), new Vector2(inner, 50f));

            int n = config.sections.Length;
            float total = n * config.shelfSize.x + (n - 1) * config.shelfSpacing;
            shelfFrames = new Image[n];
            for (int i = 0; i < n; i++)
            {
                var s = config.sections[i];
                float x = -total * 0.5f + config.shelfSize.x * 0.5f + i * (config.shelfSize.x + config.shelfSpacing);
                var frame = UiBuild.CreateImage("Shelf" + i, pg, Color.clear);
                UiBuild.Place(frame.rectTransform, new Vector2(0.5f, 0f), new Vector2(x, 90f + config.shelfSize.y * 0.5f), config.shelfSize + Vector2.one * 16f);
                shelfFrames[i] = frame;
                var body = UiBuild.CreateImage("Body", frame.rectTransform, s.color).rectTransform;
                UiBuild.Place(body, new Vector2(0.5f, 0.5f), Vector2.zero, config.shelfSize);
                var letter = T("Letter", body, config.bookFontSize + 10, Color.white, TextAnchor.MiddleCenter);
                UiBuild.Place(letter.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -60f), new Vector2(config.shelfSize.x, 90f));
                letter.text = s.letter;
                var name = T("Name", body, config.shelfFontSize, Color.white, TextAnchor.MiddleCenter);
                name.horizontalOverflow = HorizontalWrapMode.Wrap;
                UiBuild.Place(name.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, -20f), new Vector2(config.shelfSize.x - 20f, 90f));
                name.text = Loc.Get(s.nameKey);
                var key = T("Key", body, config.smallFontSize, new Color(1f, 1f, 1f, 0.8f), TextAnchor.MiddleCenter);
                UiBuild.Place(key.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 30f), new Vector2(config.shelfSize.x, 40f));
                key.text = (i + 1).ToString();
            }
            hint = T("Hint", board, config.smallFontSize, config.mutedColor, TextAnchor.MiddleCenter);
            UiBuild.Place(hint.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 40f), new Vector2(inner, 40f));
            hint.text = Loc.Get("shelving.hint_continue");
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

        static bool ContinuePressed()
        {
            var kb = Keyboard.current;
            if (kb != null && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame))
                return true;
            var pad = Gamepad.current;
            return pad != null && pad.buttonSouth.wasPressedThisFrame;
        }

        static int MovePressed()
        {
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.leftArrowKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame) return -1;
                if (kb.rightArrowKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame) return 1;
            }
            var pad = Gamepad.current;
            if (pad != null)
            {
                if (pad.dpad.left.wasPressedThisFrame) return -1;
                if (pad.dpad.right.wasPressedThisFrame) return 1;
            }
            return 0;
        }

        static int NumberPressed()
        {
            var kb = Keyboard.current;
            if (kb == null) return -1;
            if (kb.digit1Key.wasPressedThisFrame) return 0;
            if (kb.digit2Key.wasPressedThisFrame) return 1;
            if (kb.digit3Key.wasPressedThisFrame) return 2;
            if (kb.digit4Key.wasPressedThisFrame) return 3;
            if (kb.digit5Key.wasPressedThisFrame) return 4;
            if (kb.digit6Key.wasPressedThisFrame) return 5;
            return -1;
        }
    }
}
