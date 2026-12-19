using System.Collections.Generic;
using CampusRx.Core;
using CampusRx.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace CampusRx.MiniGames.DrugSort
{
    /// <summary>
    /// 药理学 · 药物归类 (pharmacology class): drug cards fall one at a time towards four class bins (抗菌药, 降糖药 …).
    /// Number keys 1–4 drop the card straight into that bin; ←/→ steer it and Enter / ↓ drops it; a card that reaches
    /// the bottom lands in the lane it is over. Right = 1 point, right while still in the top
    /// <see cref="DrugSortConfig.fastFraction"/> of the fall = 2. Each card then shows how the drug works.
    /// </summary>
    public sealed class DrugSortController : MiniGameController
    {
        [SerializeField] DrugSortConfig config;

        enum Phase { Intro, Fall, Feedback, Summary }

        Phase phase;
        float phaseTimer, fallTime, fallDuration;
        readonly List<DrugClass> binClasses = new List<DrugClass>();
        readonly List<DrugCard> order = new List<DrugCard>();
        System.Random rng;
        int card, lane, points, right;

        // view
        GameObject root;
        Font font;
        bool ownsFont;
        Text title, counter, intro, hint, feedback, note;
        GameObject play;
        RectTransform area;
        Image cardBack;
        Text cardText;
        Image[] binBacks, laneBacks;
        Text[] binTexts;

        public int CardIndex => card;
        public int CardCount => order.Count;
        public int Points => points;
        public int MaxPoints => order.Count * 2;
        public bool IsFalling => phase == Phase.Fall;
        public string CurrentId => card < order.Count ? order[card].id : null;
        public int BinCount => binClasses.Count;
        /// <summary>The bin the current card belongs in.</summary>
        public int CorrectBin => card < order.Count ? binClasses.FindIndex(c => c.id == order[card].classId) : -1;

        protected override void OnBegin(MiniGameRequest request)
        {
            if (config == null || config.classes.Length < 2 || config.drugs.Length == 0)
            {
                Debug.LogError("[Campus Rx] DrugSort: no DrugSortConfig / too few classes.", this);
                Complete(MiniGameResult.Aborted());
                return;
            }
            rng = new System.Random(request.seed);
            // Bins: classes that have enough drugs, picked at random, in random order.
            var candidates = new List<DrugClass>();
            foreach (var c in config.classes)
                if (c != null && CountDrugs(c.id) >= 1) candidates.Add(c);
            binClasses.Clear();
            int bins = Mathf.Min(config.bins, candidates.Count);
            for (int i = 0; i < bins; i++)
            {
                int k = rng.Next(candidates.Count);
                binClasses.Add(candidates[k]);
                candidates.RemoveAt(k);
            }
            order.Clear();
            foreach (var c in binClasses)
            {
                var pool = new List<DrugCard>();
                foreach (var d in config.drugs) if (d != null && d.classId == c.id) pool.Add(d);
                for (int i = 0; i < config.cardsPerClass && pool.Count > 0; i++)
                {
                    int k = rng.Next(pool.Count);
                    order.Add(pool[k]);
                    pool.RemoveAt(k);
                }
            }
            for (int i = order.Count - 1; i > 0; i--)
            {
                int k = rng.Next(i + 1);
                (order[i], order[k]) = (order[k], order[i]);
            }
            card = points = right = 0;
            BuildView();
            intro.text = Loc.Get("drugsort.intro", order.Count, binClasses.Count);
            Enter(Phase.Intro, config.introSeconds);
        }

        int CountDrugs(string classId)
        {
            int n = 0;
            foreach (var d in config.drugs) if (d != null && d.classId == classId) n++;
            return n;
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
                    if (phaseTimer <= 0f || EnterPressed()) Drop();
                    break;
                case Phase.Fall:
                    fallTime += dt;
                    int num = NumberPressed();
                    if (num >= 0 && num < binClasses.Count) { lane = num; Sort(lane); break; }
                    int move = MovePressed();
                    if (move != 0) lane = Mathf.Clamp(lane + move, 0, binClasses.Count - 1);
                    if (EnterPressed() || DownPressed() || fallTime >= fallDuration) { Sort(lane); break; }
                    PlaceCard();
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

        public void DebugStart() { if (phase == Phase.Intro) Drop(); }

        /// <summary>Tests: sort the current card into <paramref name="bin"/> after <paramref name="fallFraction"/> of its fall.</summary>
        public void DebugSort(int bin, float fallFraction = 0.1f)
        {
            if (phase == Phase.Intro) Drop();
            if (phase == Phase.Feedback) Next();
            if (phase != Phase.Fall) return;
            fallTime = fallDuration * fallFraction;
            lane = Mathf.Clamp(bin, 0, binClasses.Count - 1);
            Sort(lane);
        }

        public void DebugContinue()
        {
            if (phase == Phase.Feedback) Next();
            else if (phase == Phase.Summary) phaseTimer = 0f;
        }

        // ------------------------------------------------------------------ rules

        void Drop()
        {
            var d = order[card];
            float t = order.Count > 1 ? card / (float)(order.Count - 1) : 0f;
            fallDuration = Mathf.Lerp(config.startFallSeconds, config.endFallSeconds, t);
            fallTime = 0f;
            lane = rng.Next(binClasses.Count);
            cardText.text = Loc.Get(d.nameKey);
            cardBack.color = config.cardColor;
            cardBack.gameObject.SetActive(true);
            for (int i = 0; i < binBacks.Length; i++) binBacks[i].color = BinColor(i);
            counter.text = Loc.Get("drugsort.counter", card + 1, order.Count, points);
            feedback.text = "";
            note.text = "";
            Enter(Phase.Fall, 0f);
            PlaceCard();
        }

        void Sort(int bin)
        {
            var d = order[card];
            int correct = CorrectBin;
            bool ok = bin == correct;
            bool fast = ok && fallTime <= fallDuration * config.fastFraction;
            if (ok) { right++; points += fast ? 2 : 1; }
            string cls = Loc.Get(binClasses[correct].nameKey);
            feedback.text = ok ? Loc.Get(fast ? "drugsort.right_fast" : "drugsort.right", Loc.Get(d.nameKey), cls)
                               : Loc.Get("drugsort.wrong", Loc.Get(d.nameKey), cls);
            feedback.color = ok ? config.goodColor : config.badColor;
            note.text = Loc.Get(d.noteKey);
            counter.text = Loc.Get("drugsort.counter", card + 1, order.Count, points);
            // The card drops into the chosen bin; colour the bins right / wrong.
            fallTime = fallDuration;
            PlaceCard();
            for (int i = 0; i < binBacks.Length; i++)
                binBacks[i].color = i == correct ? config.rightColor : i == bin ? config.wrongColor : BinColor(i);
            cardBack.color = ok ? config.rightColor : config.wrongColor;
            Enter(Phase.Feedback, config.feedbackSeconds);
        }

        void Next()
        {
            card++;
            if (card < order.Count) Drop();
            else Finish();
        }

        void Finish()
        {
            play.SetActive(false);
            intro.gameObject.SetActive(true);
            string grade = points >= MaxPoints ? Loc.Get("drugsort.grade_perfect")
                : points * 3 >= MaxPoints * 2 ? Loc.Get("drugsort.grade_good") : Loc.Get("drugsort.grade_poor");
            intro.text = Loc.Get("drugsort.summary", right, order.Count, points, MaxPoints, grade);
            hint.text = Loc.Get("drugsort.hint_continue");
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
                summaryKey = "drugsort.result_toast",
                summaryArgs = new object[] { right, order.Count, points, MaxPoints, credits },
            });
        }

        void Enter(Phase p, float seconds)
        {
            phase = p;
            phaseTimer = seconds;
            if (p == Phase.Fall)
            {
                intro.gameObject.SetActive(false);
                play.SetActive(true);
                hint.text = Loc.Get("drugsort.hint_play");
            }
        }

        Color BinColor(int i) => config.binColors != null && config.binColors.Length > 0 ? config.binColors[i % config.binColors.Length] : Color.white;

        // ------------------------------------------------------------------ view

        float LaneX(int i) => (i - (binClasses.Count - 1) * 0.5f) * (config.binSize.x + 16f);

        void PlaceCard()
        {
            float k = fallDuration > 0f ? Mathf.Clamp01(fallTime / fallDuration) : 1f;
            float top = -10f, bottom = -config.areaSize.y + config.cardSize.y + 10f; // pivot = top edge (UiBuild.Place)
            var rt = cardBack.rectTransform;
            rt.anchoredPosition = new Vector2(LaneX(lane), Mathf.Lerp(top, bottom, k));
            for (int i = 0; i < laneBacks.Length; i++)
                laneBacks[i].color = i == lane && phase == Phase.Fall ? Color.Lerp(config.laneColor, config.cardColor, 0.35f) : config.laneColor;
        }

        void BuildView()
        {
            font = UiFont.Create(config.fontNames, config.fontBaseSize, out ownsFont);
            var canvasRect = UiBuild.CreateRect("DrugSortCanvas", transform);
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
            title.text = Loc.Get("drugsort.title");
            counter = T("Counter", board, config.bodyFontSize, config.mutedColor, TextAnchor.MiddleRight);
            UiBuild.Place(counter.rectTransform, top, new Vector2(0f, -30f), new Vector2(inner, 60f));

            intro = T("Intro", board, config.bodyFontSize, config.textColor, TextAnchor.MiddleCenter);
            intro.horizontalOverflow = HorizontalWrapMode.Wrap;
            UiBuild.Place(intro.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(inner - 200f, 600f));

            play = UiBuild.CreateRect("Play", board).gameObject;
            var pg = (RectTransform)play.transform;
            UiBuild.Stretch(pg);
            area = UiBuild.CreateImage("Area", pg, config.areaColor).rectTransform;
            UiBuild.Place(area, top, new Vector2(0f, -100f), config.areaSize);

            int n = binClasses.Count;
            laneBacks = new Image[n];
            for (int i = 0; i < n; i++)
            {
                laneBacks[i] = UiBuild.CreateImage("Lane" + i, area, config.laneColor);
                UiBuild.Place(laneBacks[i].rectTransform, top, new Vector2(LaneX(i), 0f), new Vector2(config.binSize.x, config.areaSize.y));
            }
            cardBack = UiBuild.CreateImage("Card", area, config.cardColor);
            UiBuild.Place(cardBack.rectTransform, top, Vector2.zero, config.cardSize);
            cardText = T("Text", cardBack.rectTransform, config.cardFontSize, config.textColor, TextAnchor.MiddleCenter);
            cardText.fontStyle = FontStyle.Bold;
            UiBuild.Place(cardText.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, config.cardSize - new Vector2(16f, 0f));
            cardText.resizeTextForBestFit = true;
            cardText.resizeTextMinSize = 18;
            cardText.resizeTextMaxSize = config.cardFontSize;

            float binTop = -100f - config.areaSize.y - 12f;
            binBacks = new Image[n];
            binTexts = new Text[n];
            for (int i = 0; i < n; i++)
            {
                binBacks[i] = UiBuild.CreateImage("Bin" + i, pg, BinColor(i));
                UiBuild.Place(binBacks[i].rectTransform, top, new Vector2(LaneX(i), binTop), config.binSize);
                binTexts[i] = T("Text", binBacks[i].rectTransform, config.binFontSize, config.textColor, TextAnchor.MiddleCenter);
                binTexts[i].horizontalOverflow = HorizontalWrapMode.Wrap;
                UiBuild.Place(binTexts[i].rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, config.binSize - new Vector2(20f, 10f));
                binTexts[i].text = Loc.Get("drugsort.bin", i + 1, Loc.Get(binClasses[i].nameKey));
            }
            float fbTop = binTop - config.binSize.y - 14f;
            feedback = T("Feedback", pg, config.bodyFontSize, config.goodColor, TextAnchor.MiddleCenter);
            UiBuild.Place(feedback.rectTransform, top, new Vector2(0f, fbTop), new Vector2(inner, 44f));
            note = T("Note", pg, config.smallFontSize, config.mutedColor, TextAnchor.MiddleCenter);
            UiBuild.Place(note.rectTransform, top, new Vector2(0f, fbTop - 44f), new Vector2(inner, 40f));

            hint = T("Hint", board, config.smallFontSize, config.mutedColor, TextAnchor.MiddleCenter);
            UiBuild.Place(hint.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 26f), new Vector2(inner, 40f));
            hint.text = Loc.Get("drugsort.hint_continue");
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

        static bool DownPressed()
        {
            var kb = Keyboard.current;
            if (kb != null && (kb.downArrowKey.wasPressedThisFrame || kb.sKey.wasPressedThisFrame)) return true;
            var pad = Gamepad.current;
            return pad != null && pad.dpad.down.wasPressedThisFrame;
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
    }
}
