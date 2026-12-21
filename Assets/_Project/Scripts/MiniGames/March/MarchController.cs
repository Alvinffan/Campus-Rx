using System.Collections.Generic;
using CampusRx.Core;
using CampusRx.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace CampusRx.MiniGames.March
{
    /// <summary>
    /// 踢正步 (军训, DESIGN.md: 踢正步节奏小游戏): the instructor calls commands, a drum keeps the beat, and step cues
    /// scroll along a track at the bottom of the screen (the campus stays visible above). Hit 左 / 右 (← → / A D /
    /// LB RB) and 敬礼 (↑ / W / Y) on the beat; during 立定 and 礼毕 stand still — moving costs a point.
    /// Normal drills mix 齐步走 / 正步走 / 立定 / 转向 (跑步走 after a few days); request.mode "review" is the longer,
    /// faster 汇报表演 with a salute to the reviewing stand. Perfect = 2 points, good = 1.
    /// </summary>
    public sealed class MarchController : MiniGameController
    {
        [SerializeField] MarchConfig config;

        public enum Step { Left, Right, Salute }
        public enum Judgement { None, Perfect, Good, Miss }

        sealed class Note
        {
            public float time;
            public Step step;
            public string labelKey;
            public Judgement result;
            public RectTransform view;
        }

        struct Section
        {
            public string commandKey;
            public float time;
        }

        struct Rest
        {
            public float from, to;
        }

        enum Phase { Intro, Play, Summary }

        Phase phase;
        float phaseTimer;
        readonly List<Note> notes = new List<Note>();
        readonly List<Section> sections = new List<Section>();
        readonly List<Rest> rests = new List<Rest>();
        System.Random rng;
        bool review;
        float beat, endTime;
        double startDsp;
        int points, combo, bestCombo, perfects, goods, misses, fidgets, nextJudge;
        float judgeShownUntil;

        GameObject root;
        Font font;
        bool ownsFont;
        RectTransform track;
        Text command, nextCommand, score, judgement, intro, hint, comboText;
        GameObject play;
        readonly List<Image> restBars = new List<Image>();
        AudioSource music, sfx;
        AudioClip drumClip, stepClip;

        public bool IsPlaying => phase == Phase.Play;
        public bool InSummary => phase == Phase.Summary;
        public bool IsReview => review;
        public int NoteCount => notes.Count;
        public int Points => points;
        public int MaxPoints => notes.Count * 2;
        public int Misses => misses;
        public int Fidgets => fidgets;
        public float Bpm => review ? config.reviewBpm : config.bpm;
        /// <summary>Hit every note perfectly when its time comes (playtest).</summary>
        public bool DebugAutoPlay { get; set; }

        float SongTime => (float)(AudioSettings.dspTime - startDsp);

        protected override void OnBegin(MiniGameRequest request)
        {
            if (config == null)
            {
                Debug.LogError("[Campus Rx] March: no MarchConfig.", this);
                Complete(MiniGameResult.Aborted());
                return;
            }
            review = request.mode == "review";
            rng = new System.Random(request.seed);
            beat = 60f / Bpm;
            BuildChart(Mathf.Max(1, request.difficulty));
            points = combo = bestCombo = perfects = goods = misses = fidgets = nextJudge = 0;
            BuildView();
            BuildAudio();
            intro.text = Loc.Get(review ? "march.intro_review" : "march.intro", notes.Count);
            hint.text = Loc.Get("march.hint_start");
            Enter(Phase.Intro, config.introSeconds);
        }

        protected override void OnEnd()
        {
            if (music != null) music.Stop();
            if (root != null) Destroy(root);
            root = null;
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
            if (root != null) Destroy(root);
            if (ownsFont && font != null) Destroy(font);
            if (drumClip != null) Destroy(drumClip);
            if (stepClip != null) Destroy(stepClip);
        }

        // ------------------------------------------------------------------ chart

        void BuildChart(int difficulty)
        {
            notes.Clear();
            sections.Clear();
            rests.Clear();
            int b = config.leadInBeats;
            int target = config.leadInBeats + (review ? config.reviewBeats : config.drillBeats);

            if (review)
            {
                b = March(b, "march.cmd.quick", 8, false);
                b = March(b, "march.cmd.goose", 8, false);
                b = Salute(b, "march.cmd.salute_stand");
                b = March(b, "march.cmd.goose", 8, false);
                b = Turn(b, "march.cmd.right", Step.Right);
                b = March(b, "march.cmd.quick", 4, false);
                b = March(b, "march.cmd.double", 4, true);
                b = Turn(b, "march.cmd.about", Step.Right, 2);
                b = March(b, "march.cmd.goose", 8, false);
            }
            else
            {
                b = March(b, "march.cmd.quick", 8, false);
                bool canRun = difficulty >= config.doubleTimeFromDifficulty;
                while (b < target - 4)
                {
                    switch (rng.Next(canRun ? 6 : 5))
                    {
                        case 0: b = March(b, "march.cmd.quick", 4 + 4 * rng.Next(2), false); break;
                        case 1: b = March(b, "march.cmd.goose", 4 + 4 * rng.Next(2), false); break;
                        case 2: b = Turn(b, rng.Next(2) == 0 ? "march.cmd.left" : "march.cmd.right", Step.Left); break;
                        case 3: b = Halt(b); break;
                        case 4: b = Salute(b, "march.cmd.salute"); break;
                        default: b = March(b, "march.cmd.double", 4, true); break;
                    }
                }
            }
            b = Halt(b);
            endTime = b * beat + 0.6f;
        }

        void Command(int b, string key) => sections.Add(new Section { commandKey = key, time = b * beat });

        void Add(float t, Step step, string label) => notes.Add(new Note { time = t, step = step, labelKey = label });

        int March(int b, string key, int beats, bool doubleTime)
        {
            Command(b, key);
            if (doubleTime)
            {
                for (int i = 0; i < beats * 2; i++)
                    Add((b + i * 0.5f) * beat, i % 2 == 0 ? Step.Left : Step.Right, i % 2 == 0 ? "march.note.left" : "march.note.right");
            }
            else
            {
                for (int i = 0; i < beats; i++)
                    Add((b + i) * beat, i % 2 == 0 ? Step.Left : Step.Right, i % 2 == 0 ? "march.note.left" : "march.note.right");
            }
            return b + beats;
        }

        int Turn(int b, string key, Step fallback, int count = 1)
        {
            Command(b, key);
            Step s = key == "march.cmd.left" ? Step.Left : key == "march.cmd.right" ? Step.Right : fallback;
            for (int i = 0; i < count; i++)
                Add((b + i) * beat, s, s == Step.Left ? "march.note.turn_left" : "march.note.turn_right");
            rests.Add(new Rest { from = (b + count - 1) * beat + config.missWindow, to = (b + count + 1) * beat - config.missWindow });
            return b + count + 1;
        }

        int Halt(int b)
        {
            Command(b, "march.cmd.halt");
            Add(b * beat, Step.Left, "march.note.halt1");
            Add((b + 1) * beat, Step.Right, "march.note.halt2");
            rests.Add(new Rest { from = (b + 1) * beat + config.missWindow, to = (b + 4) * beat - config.missWindow });
            return b + 4;
        }

        int Salute(int b, string key)
        {
            Command(b, key);
            Add(b * beat, Step.Salute, "march.note.salute");
            rests.Add(new Rest { from = b * beat + config.missWindow, to = (b + 3) * beat - config.missWindow });
            Command(b + 2, "march.cmd.salute_end");
            return b + 4;
        }

        // ------------------------------------------------------------------ loop

        void Update()
        {
            if (!IsRunning) return;
            float dt = Time.unscaledDeltaTime;
            switch (phase)
            {
                case Phase.Intro:
                    phaseTimer -= dt;
                    if (phaseTimer <= 0f || EnterPressed()) StartPlay();
                    break;
                case Phase.Play:
                    Tick();
                    break;
                case Phase.Summary:
                    phaseTimer -= dt;
                    if (phaseTimer <= 0f || EnterPressed()) Report();
                    break;
            }
        }

        void StartPlay()
        {
            intro.gameObject.SetActive(false);
            play.SetActive(true);
            hint.text = Loc.Get("march.hint_play");
            startDsp = AudioSettings.dspTime + 0.12;
            if (music != null && music.clip != null)
            {
                music.volume = config.volume * GameSettings.MusicVolume;
                music.PlayScheduled(startDsp);
            }
            phase = Phase.Play;
        }

        void Tick()
        {
            float t = SongTime;
            if (DebugAutoPlay)
                while (nextJudge < notes.Count && notes[nextJudge].result == Judgement.None && notes[nextJudge].time <= t)
                    Hit(notes[nextJudge], notes[nextJudge].step, 0f);

            var pressed = StepPressed();
            if (pressed.HasValue) Press(pressed.Value, t);

            // Late notes become misses.
            while (nextJudge < notes.Count && (notes[nextJudge].result != Judgement.None || t - notes[nextJudge].time > config.missWindow))
            {
                if (notes[nextJudge].result == Judgement.None) Judge(notes[nextJudge], Judgement.Miss);
                nextJudge++;
            }

            RefreshView(t);
            if (t >= endTime) Finish();
        }

        void Press(Step step, float t)
        {
            Note best = null;
            float bestDt = float.MaxValue;
            for (int i = nextJudge; i < notes.Count; i++)
            {
                var n = notes[i];
                if (n.time - t > config.missWindow) break;
                if (n.result != Judgement.None) continue;
                float d = Mathf.Abs(n.time - t);
                if (d <= config.missWindow && d < bestDt) { best = n; bestDt = d; }
            }
            if (best != null)
            {
                if (best.step == step) Hit(best, step, bestDt);
                else Judge(best, Judgement.Miss);
                return;
            }
            foreach (var r in rests)
                if (t >= r.from && t <= r.to)
                {
                    fidgets++;
                    points = Mathf.Max(0, points - config.fidgetPenalty);
                    combo = 0;
                    Flash(Loc.Get("march.judge.fidget"), config.missColor);
                    return;
                }
        }

        void Hit(Note n, Step step, float dt)
        {
            Judge(n, dt <= config.perfectWindow ? Judgement.Perfect : dt <= config.goodWindow ? Judgement.Good : Judgement.Miss);
            if (n.result != Judgement.Miss && sfx != null && stepClip != null)
                sfx.PlayOneShot(stepClip, config.volume * GameSettings.EffectsVolume);
        }

        void Judge(Note n, Judgement j)
        {
            n.result = j;
            switch (j)
            {
                case Judgement.Perfect: points += 2; perfects++; combo++; Flash(Loc.Get("march.judge.perfect"), config.perfectColor); break;
                case Judgement.Good: points += 1; goods++; combo++; Flash(Loc.Get("march.judge.good"), config.goodColor); break;
                default: misses++; combo = 0; Flash(Loc.Get("march.judge.miss"), config.missColor); break;
            }
            bestCombo = Mathf.Max(bestCombo, combo);
            if (n.view != null) n.view.gameObject.SetActive(j == Judgement.Miss ? n.view.gameObject.activeSelf : false);
        }

        void Flash(string text, Color color)
        {
            judgement.text = text;
            judgement.color = color;
            judgeShownUntil = Time.unscaledTime + 0.5f;
        }

        void Finish()
        {
            for (int i = nextJudge; i < notes.Count; i++)
                if (notes[i].result == Judgement.None) Judge(notes[i], Judgement.Miss);
            nextJudge = notes.Count;
            if (music != null) music.Stop();
            play.SetActive(false);
            intro.gameObject.SetActive(true);
            float r = MaxPoints > 0 ? (float)points / MaxPoints : 0f;
            string verdict = Loc.Get(r >= config.praiseRatio ? "march.verdict.good" : r >= config.okRatio ? "march.verdict.ok" : "march.verdict.bad");
            intro.text = Loc.Get("march.summary", points, MaxPoints, perfects, goods, misses, fidgets, bestCombo, verdict);
            hint.text = Loc.Get("march.hint_continue");
            Enter(Phase.Summary, config.summarySeconds);
        }

        void Report()
        {
            Complete(new MiniGameResult
            {
                outcome = MiniGameOutcome.Completed,
                score = points,
                maxScore = MaxPoints,
                tag = review ? "review" : "",
            });
        }

        void Enter(Phase p, float seconds) { phase = p; phaseTimer = seconds; }

        // ------------------------------------------------------------------ test hooks

        public void DebugContinue()
        {
            if (phase == Phase.Intro) StartPlay();
            else if (phase == Phase.Summary) phaseTimer = 0f;
        }

        /// <summary>Judge every remaining note perfect (or miss) and jump to the summary.</summary>
        public void DebugFinish(bool perfect)
        {
            if (phase == Phase.Intro) StartPlay();
            if (phase != Phase.Play) return;
            for (int i = nextJudge; i < notes.Count; i++)
                if (notes[i].result == Judgement.None) Judge(notes[i], perfect ? Judgement.Perfect : Judgement.Miss);
            Finish();
        }

        /// <summary>Press <paramref name="step"/> now (playtest), as if the key went down this frame.</summary>
        public void DebugPress(Step step) { if (phase == Phase.Play) Press(step, SongTime); }

        /// <summary>Seconds until the next unjudged note, its step; or false when none is left.</summary>
        public bool DebugNextNote(out float inSeconds, out Step step)
        {
            for (int i = nextJudge; i < notes.Count; i++)
                if (notes[i].result == Judgement.None)
                {
                    inSeconds = notes[i].time - SongTime;
                    step = notes[i].step;
                    return true;
                }
            inSeconds = 0f; step = Step.Left;
            return false;
        }

        /// <summary>True if <paramref name="time"/> seconds from now falls inside a 立定 / 礼毕 rest.</summary>
        public bool DebugInRest(float fromNow)
        {
            float t = SongTime + fromNow;
            foreach (var r in rests) if (t >= r.from && t <= r.to) return true;
            return false;
        }

        // ------------------------------------------------------------------ view

        void BuildView()
        {
            font = UiFont.Create(config.fontNames, config.fontBaseSize, out ownsFont);
            var canvasRect = UiBuild.CreateRect("MarchCanvas", transform);
            root = canvasRect.gameObject;
            var canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = config.sortingOrder;
            var scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = config.referenceResolution;
            scaler.matchWidthOrHeight = config.matchWidthOrHeight;

            float h = config.trackHeight;
            var panel = UiBuild.CreateImage("Panel", canvasRect, config.panelColor).rectTransform;
            panel.anchorMin = new Vector2(0f, 0f);
            panel.anchorMax = new Vector2(1f, 0f);
            panel.pivot = new Vector2(0.5f, 0f);
            panel.anchoredPosition = Vector2.zero;
            panel.sizeDelta = new Vector2(0f, h + 260f);

            var title = T("Title", panel, config.smallFontSize, config.mutedColor, TextAnchor.MiddleLeft);
            Anchor(title.rectTransform, new Vector2(0f, 1f), new Vector2(40f, -14f), new Vector2(900f, 40f));
            title.text = Loc.Get(review ? "march.title_review" : "march.title");

            intro = T("Intro", panel, config.smallFontSize + 4, config.textColor, TextAnchor.MiddleCenter);
            intro.horizontalOverflow = HorizontalWrapMode.Wrap;
            intro.rectTransform.anchorMin = new Vector2(0f, 0f);
            intro.rectTransform.anchorMax = new Vector2(1f, 1f);
            intro.rectTransform.offsetMin = new Vector2(160f, 54f);
            intro.rectTransform.offsetMax = new Vector2(-160f, -54f);

            play = UiBuild.CreateRect("Play", panel).gameObject;
            var pg = (RectTransform)play.transform;
            UiBuild.Stretch(pg);

            command = T("Command", pg, config.commandFontSize, config.commandColor, TextAnchor.MiddleCenter);
            Anchor(command.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -56f), new Vector2(1200f, 90f));
            nextCommand = T("Next", pg, config.smallFontSize, config.mutedColor, TextAnchor.MiddleRight);
            Anchor(nextCommand.rectTransform, new Vector2(1f, 1f), new Vector2(-40f, -14f), new Vector2(700f, 40f));
            score = T("Score", pg, config.smallFontSize + 4, config.textColor, TextAnchor.MiddleRight);
            Anchor(score.rectTransform, new Vector2(1f, 1f), new Vector2(-40f, -70f), new Vector2(500f, 44f));
            comboText = T("Combo", pg, config.smallFontSize, config.mutedColor, TextAnchor.MiddleRight);
            Anchor(comboText.rectTransform, new Vector2(1f, 1f), new Vector2(-40f, -114f), new Vector2(500f, 36f));
            judgement = T("Judgement", pg, config.noteFontSize + 6, config.perfectColor, TextAnchor.MiddleLeft);
            Anchor(judgement.rectTransform, new Vector2(0f, 1f), new Vector2(40f, -70f), new Vector2(500f, 60f));

            track = UiBuild.CreateImage("Track", pg, config.trackColor).rectTransform;
            track.anchorMin = new Vector2(0f, 0f);
            track.anchorMax = new Vector2(1f, 0f);
            track.pivot = new Vector2(0.5f, 0f);
            track.anchoredPosition = new Vector2(0f, 56f);
            track.sizeDelta = new Vector2(0f, h);

            foreach (var r in rests)
            {
                var bar = UiBuild.CreateImage("Rest", track, config.restColor);
                var label = T("Label", bar.rectTransform, config.smallFontSize, config.mutedColor, TextAnchor.MiddleCenter);
                UiBuild.Stretch(label.rectTransform);
                label.text = Loc.Get("march.rest");
                restBars.Add(bar);
            }

            var marker = UiBuild.CreateImage("HitMarker", track, config.hitColor).rectTransform;
            Center(marker, new Vector2(config.hitX, h * 0.5f), new Vector2(config.noteSize.x + 18f, config.noteSize.y + 18f));
            var inner = UiBuild.CreateImage("HitInner", marker, config.trackColor).rectTransform;
            Center(inner, new Vector2((config.noteSize.x + 18f) * 0.5f, (config.noteSize.y + 18f) * 0.5f), config.noteSize + new Vector2(6f, 6f));
            inner.anchorMin = inner.anchorMax = Vector2.zero;

            foreach (var n in notes)
            {
                var img = UiBuild.CreateImage("Note", track, n.step == Step.Left ? config.leftColor : n.step == Step.Right ? config.rightColor : config.saluteColor);
                n.view = img.rectTransform;
                Center(n.view, new Vector2(-1000f, h * 0.5f), config.noteSize);
                var label = T("Label", n.view, config.noteFontSize, config.textColor, TextAnchor.MiddleCenter);
                label.resizeTextForBestFit = true;
                label.resizeTextMinSize = 16;
                label.resizeTextMaxSize = config.noteFontSize;
                UiBuild.Stretch(label.rectTransform);
                label.text = Loc.Get(n.labelKey);
                n.view.gameObject.SetActive(false);
            }

            hint = T("Hint", panel, config.smallFontSize, config.mutedColor, TextAnchor.MiddleCenter);
            Anchor(hint.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 12f), new Vector2(1600f, 40f));
            play.SetActive(false);
        }

        void RefreshView(float t)
        {
            float w = track.rect.width;
            float h = config.trackHeight;
            float pps = config.pixelsPerSecond;
            for (int i = 0; i < notes.Count; i++)
            {
                var n = notes[i];
                if (n.view == null) continue;
                float x = config.hitX + (n.time - t) * pps;
                bool visible = x > -config.noteSize.x && x < w + config.noteSize.x && (n.result == Judgement.None || n.result == Judgement.Miss);
                if (n.result == Judgement.Miss && t - n.time > 0.6f) visible = false;
                if (n.view.gameObject.activeSelf != visible) n.view.gameObject.SetActive(visible);
                if (visible) n.view.anchoredPosition = new Vector2(x, h * 0.5f);
            }
            for (int i = 0; i < rests.Count; i++)
            {
                float x0 = config.hitX + (rests[i].from - t) * pps, x1 = config.hitX + (rests[i].to - t) * pps;
                bool visible = x1 > 0f && x0 < w;
                var rt = restBars[i].rectTransform;
                if (rt.gameObject.activeSelf != visible) rt.gameObject.SetActive(visible);
                if (!visible) continue;
                rt.anchorMin = rt.anchorMax = Vector2.zero;
                rt.pivot = new Vector2(0f, 0.5f);
                rt.anchoredPosition = new Vector2(x0, h * 0.5f);
                rt.sizeDelta = new Vector2(Mathf.Max(8f, x1 - x0), h - 20f);
            }
            // The instructor calls each command a beat ahead.
            string current = "", next = "";
            for (int i = 0; i < sections.Count; i++)
            {
                if (sections[i].time - beat <= t) current = sections[i].commandKey;
                else { next = sections[i].commandKey; break; }
            }
            if (t < config.leadInBeats * beat - beat)
                current = "march.count." + Mathf.Clamp(Mathf.FloorToInt(t / beat) + 1, 1, 4);
            command.text = string.IsNullOrEmpty(current) ? "" : Loc.Get(current);
            nextCommand.text = string.IsNullOrEmpty(next) ? "" : Loc.Get("march.next", Loc.Get(next));
            score.text = Loc.Get("march.score", points, MaxPoints);
            comboText.text = combo >= 4 ? Loc.Get("march.combo", combo) : "";
            if (Time.unscaledTime > judgeShownUntil && judgement.text.Length > 0) judgement.text = "";
        }

        static void Anchor(RectTransform rt, Vector2 anchor, Vector2 pos, Vector2 size) => UiBuild.Place(rt, anchor, pos, size);

        static void Center(RectTransform rt, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = Vector2.zero;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }

        Text T(string name, Transform parent, int size, Color color, TextAnchor anchor) =>
            UiBuild.CreateText(name, parent, font, size, color, anchor, null);

        // ------------------------------------------------------------------ audio

        void BuildAudio()
        {
            int sr = config.sampleRate;
            music = gameObject.AddComponent<AudioSource>();
            music.playOnAwake = false;
            music.spatialBlend = 0f;
            sfx = gameObject.AddComponent<AudioSource>();
            sfx.playOnAwake = false;
            sfx.spatialBlend = 0f;
            int length = Mathf.CeilToInt((endTime + 0.5f) * sr);
            var d = new float[length];
            int beats = Mathf.CeilToInt(endTime / beat);
            for (int b = 0; b < beats; b++)
            {
                float t = b * beat;
                if (b < config.leadInBeats) { Click(d, sr, t, b == 0 ? 1600f : 1200f, 0.5f); continue; }
                Drum(d, sr, t, (b - config.leadInBeats) % 2 == 0 ? 1f : 0.7f, (b - config.leadInBeats) % 2 == 0 ? 70f : 95f);
            }
            foreach (var s in sections) Whistle(d, sr, s.time - beat);
            Normalize(d, 0.9f);
            drumClip = AudioClip.Create("March_Drum", length, 1, sr, false);
            drumClip.SetData(d, 0);
            music.clip = drumClip;

            int sl = Mathf.CeilToInt(0.12f * sr);
            var s2 = new float[sl];
            var noise = new System.Random(5);
            for (int i = 0; i < sl; i++)
            {
                float t = i / (float)sr;
                s2[i] = Mathf.Exp(-t * 45f) * ((float)noise.NextDouble() * 2f - 1f) * 0.6f + Mathf.Exp(-t * 30f) * Mathf.Sin(2f * Mathf.PI * 110f * t);
            }
            Normalize(s2, 0.7f);
            stepClip = AudioClip.Create("March_Step", sl, 1, sr, false);
            stepClip.SetData(s2, 0);
        }

        static void Drum(float[] d, int sr, float start, float amp, float freq)
        {
            int s = Mathf.FloorToInt(start * sr), n = Mathf.Min(d.Length - s, Mathf.CeilToInt(0.35f * sr));
            for (int i = 0; i < n && s + i >= 0; i++)
            {
                float t = i / (float)sr;
                float f = freq * (1f + 1.5f * Mathf.Exp(-t * 40f));
                d[s + i] += amp * Mathf.Exp(-t * 9f) * Mathf.Sin(2f * Mathf.PI * f * t);
            }
        }

        static void Click(float[] d, int sr, float start, float freq, float amp)
        {
            int s = Mathf.FloorToInt(start * sr), n = Mathf.Min(d.Length - s, Mathf.CeilToInt(0.06f * sr));
            for (int i = 0; i < n && s + i >= 0; i++)
            {
                float t = i / (float)sr;
                d[s + i] += amp * Mathf.Exp(-t * 60f) * Mathf.Sin(2f * Mathf.PI * freq * t);
            }
        }

        static void Whistle(float[] d, int sr, float start)
        {
            if (start < 0f) start = 0f;
            int s = Mathf.FloorToInt(start * sr), n = Mathf.Min(d.Length - s, Mathf.CeilToInt(0.28f * sr));
            for (int i = 0; i < n && s + i >= 0; i++)
            {
                float t = i / (float)sr;
                float env = Mathf.Min(1f, t * 80f) * Mathf.Min(1f, (0.28f - t) * 30f);
                float trill = 1f + 0.04f * Mathf.Sin(2f * Mathf.PI * 28f * t);
                d[s + i] += 0.22f * env * Mathf.Sin(2f * Mathf.PI * 2900f * trill * t);
            }
        }

        static void Normalize(float[] d, float peak)
        {
            float m = 0f;
            foreach (var v in d) m = Mathf.Max(m, Mathf.Abs(v));
            if (m <= 0f) return;
            float k = peak / m;
            for (int i = 0; i < d.Length; i++) d[i] *= k;
        }

        // ------------------------------------------------------------------ input

        static bool EnterPressed()
        {
            var kb = Keyboard.current;
            if (kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame)) return true;
            var pad = Gamepad.current;
            return pad != null && pad.buttonSouth.wasPressedThisFrame;
        }

        static Step? StepPressed()
        {
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.leftArrowKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame) return Step.Left;
                if (kb.rightArrowKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame) return Step.Right;
                if (kb.upArrowKey.wasPressedThisFrame || kb.wKey.wasPressedThisFrame) return Step.Salute;
            }
            var pad = Gamepad.current;
            if (pad != null)
            {
                if (pad.leftShoulder.wasPressedThisFrame || pad.dpad.left.wasPressedThisFrame) return Step.Left;
                if (pad.rightShoulder.wasPressedThisFrame || pad.dpad.right.wasPressedThisFrame) return Step.Right;
                if (pad.buttonNorth.wasPressedThisFrame || pad.dpad.up.wasPressedThisFrame) return Step.Salute;
            }
            return null;
        }
    }
}
