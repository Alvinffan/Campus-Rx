using System;
using System.Collections.Generic;
using System.Text;
using CampusRx.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CampusRx.MiniGames.Rhythm
{
    /// <summary>
    /// Rhythm game for the music club stage (乐队演出, four lanes: D F J K / arrows / d-pad left, down + A, B) and
    /// the dubbing club (配音, one lane: Space; each note is a character of the script and the subtitle lights up as
    /// you hit it). The song is picked by <see cref="MiniGameRequest.courseId"/>: a song id, or "band" / "dub" for a
    /// random song of that mode. Music and hit sounds are synthesised (<see cref="RhythmSynth"/>), timing follows the
    /// audio DSP clock. Esc quits without rewards. Rewards: mood by accuracy, minus energy.
    /// </summary>
    public sealed class RhythmController : MiniGameController
    {
        enum Phase { Idle, Intro, Playing, Results }
        enum Grade { Perfect, Great, Good, Miss }
        static readonly string[] GradeKeys = { "rhythm.grade_perfect", "rhythm.grade_great", "rhythm.grade_good", "rhythm.grade_miss" };

        [SerializeField] RhythmConfig config;
        [Header("Standalone testing")]
        [SerializeField] string standaloneSong = "band";

        readonly List<RhythmNote> notes = new List<RhythmNote>();
        readonly List<List<string>> tokensPerLine = new List<List<string>>();
        readonly List<string> lineTexts = new List<string>();
        readonly float[] laneFlash = new float[RhythmChart.BandLanes];
        readonly int[] gradeCounts = new int[4];
        readonly StringBuilder sb = new StringBuilder(256);
        byte[] state; // per note: 0 = pending, 1 = hit, 2 = missed

        RhythmView view;
        bool subscribed;
        Phase phase = Phase.Idle;
        float phaseTime;
        RhythmSong song;
        int totalBeats;
        AudioSource music, sfx;
        AudioClip backing;
        readonly List<AudioClip> hitClips = new List<AudioClip>();
        double startDsp, lastDsp;
        float songTime;
        float songLength;
        int next;
        int score, combo, maxCombo;
        int shownLine = -2;
        float judgementTimer;
        bool subtitleDirty;

        public bool DebugAutoPlay { get; set; }
        public string PhaseName => phase.ToString();
        public RhythmSong Song => song;
        public int NoteCount => notes.Count;
        public float SongTime => songTime;

        protected override MiniGameRequest CreateStandaloneRequest() =>
            new MiniGameRequest(null, standaloneSong, null, 1, Environment.TickCount) { standalone = true };

        bool Dub => song.mode == RhythmMode.Dub;

        protected override void OnBegin(MiniGameRequest request)
        {
            if (config == null || config.songs == null || config.songs.Length == 0)
            {
                Debug.LogError($"[Campus Rx] {nameof(RhythmController)} on '{name}' needs a RhythmConfig with songs.", this);
                Complete(MiniGameResult.Aborted());
                return;
            }
            song = PickSong(request.courseId, request.seed);
            view ??= new RhythmView(transform, config);
            view.SetVisible(true);
            if (!subscribed)
            {
                Loc.LanguageChanged += OnLanguageChanged;
                subscribed = true;
            }
            DebugAutoPlay = false;
            Enter(Phase.Intro);
        }

        RhythmSong PickSong(string wanted, int seed)
        {
            foreach (var s in config.songs)
                if (s != null && s.id == wanted)
                    return s;
            var pool = new List<RhythmSong>();
            foreach (var s in config.songs)
                if (s != null && (string.IsNullOrEmpty(wanted) || string.Equals(s.mode.ToString(), wanted, StringComparison.OrdinalIgnoreCase)))
                    pool.Add(s);
            if (pool.Count == 0)
                pool.AddRange(config.songs);
            return pool[new System.Random(seed).Next(pool.Count)];
        }

        protected override void OnEnd()
        {
            phase = Phase.Idle;
            StopAudio();
            view?.SetVisible(false);
            Unsubscribe();
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
            Unsubscribe();
            StopAudio();
            view?.Destroy();
            view = null;
        }

        void Unsubscribe()
        {
            if (!subscribed)
                return;
            Loc.LanguageChanged -= OnLanguageChanged;
            subscribed = false;
        }

        void OnLanguageChanged()
        {
            if (phase == Phase.Intro || phase == Phase.Results)
                Render();
            subtitleDirty = true;
        }

        // ------------------------------------------------------------------ flow

        void Enter(Phase p)
        {
            phase = p;
            phaseTime = 0f;
            Render();
        }

        void Update()
        {
            if (phase == Phase.Idle)
                return;
            float dt = Time.unscaledDeltaTime;
            phaseTime += dt;

            if (QuitPressed())
            {
                Complete(MiniGameResult.Aborted());
                return;
            }
            switch (phase)
            {
                case Phase.Intro:
                    if (phaseTime >= config.introSeconds || (phaseTime > 0.4f && ContinuePressed()))
                        StartSong();
                    break;
                case Phase.Playing:
                    Tick(dt);
                    break;
                case Phase.Results:
                    if (phaseTime >= config.summarySeconds || (phaseTime > 0.8f && ContinuePressed()))
                        Finish();
                    break;
            }
        }

        void StartSong()
        {
            lineTexts.Clear();
            if (Dub)
            {
                foreach (var key in song.lineKeys)
                    lineTexts.Add(Loc.Get(key));
                totalBeats = RhythmChart.Dub(lineTexts, config.leadInBeats, song.bpm, notes, tokensPerLine);
            }
            else
            {
                tokensPerLine.Clear();
                totalBeats = RhythmChart.Band(song, config.leadInBeats, notes);
            }
            state = new byte[notes.Count];
            Array.Clear(gradeCounts, 0, gradeCounts.Length);
            score = combo = maxCombo = 0;
            next = 0;
            shownLine = -2;
            judgementTimer = 0f;

            EnsureAudio();
            backing = RhythmSynth.Backing(song, totalBeats, config.leadInBeats, config.sampleRate);
            songLength = backing.length;
            hitClips.Clear();
            if (Dub)
                for (int i = 0; i < 5; i++)
                    hitClips.Add(RhythmSynth.Hit("Voice" + i, RhythmSynth.Midi(song.tonic + 12 + RhythmSynth.Degree(i)), true, config.sampleRate));
            else
                foreach (int degree in new[] { 0, 1, 2, 4 })
                    hitClips.Add(RhythmSynth.Hit("Lane" + degree, RhythmSynth.Midi(song.tonic + 12 + RhythmSynth.Degree(degree)), false, config.sampleRate));

            music.clip = backing;
            music.volume = config.musicVolume * CampusRx.Core.GameSettings.MusicVolume;
            startDsp = AudioSettings.dspTime + 0.15;
            lastDsp = AudioSettings.dspTime;
            songTime = -0.15f;
            music.PlayScheduled(startDsp);

            view.ShowPanel(false);
            view.SetupLanes(Dub ? 1 : RhythmChart.BandLanes, Dub, Dub
                ? new[] { Loc.Get("rhythm.key_dub") }
                : new[] { "D", "F", "J", "K" });
            view.Judgement.text = "";
            view.Hint.text = Loc.Get(Dub ? "rhythm.hint_dub" : "rhythm.hint_band");
            view.Speaker.text = "";
            view.Subtitle.text = "";
            subtitleDirty = true;
            UpdateScoreText();
            phase = Phase.Playing;
            phaseTime = 0f;
        }

        void Tick(float dt)
        {
            double dsp = AudioSettings.dspTime;
            if (dsp != lastDsp)
            {
                lastDsp = dsp;
                float fromDsp = (float)(dsp - startDsp);
                // DSP time moves in buffer-sized steps: follow it, but smoothly.
                songTime = Mathf.Abs(fromDsp - songTime) > 0.1f ? fromDsp : Mathf.Lerp(songTime + dt, fromDsp, 0.2f);
            }
            else
            {
                songTime += dt;
            }
            float t = songTime - config.inputOffset;

            // Input.
            if (Dub)
            {
                if (DubPressed())
                    Press(0, t);
            }
            else
            {
                for (int lane = 0; lane < RhythmChart.BandLanes; lane++)
                    if (LanePressed(lane))
                        Press(lane, t);
            }
            if (DebugAutoPlay)
                for (int i = next; i < notes.Count && notes[i].time <= t; i++)
                    if (state[i] == 0)
                        Judge(i, Grade.Perfect);

            // Misses.
            for (int i = next; i < notes.Count && notes[i].time < t - config.goodWindow; i++)
                if (state[i] == 0)
                    Judge(i, Grade.Miss);
            while (next < notes.Count && state[next] != 0)
                next++;

            RenderNotes(t, dt);
            if (Dub)
                RenderSubtitle();

            bool allDone = next >= notes.Count;
            float lastNote = notes.Count > 0 ? notes[notes.Count - 1].time : 0f;
            if (songTime >= songLength || (allDone && songTime > lastNote + 1.5f))
            {
                StopAudio();
                view.HideAllNotes();
                Enter(Phase.Results);
            }
        }

        void Press(int lane, float t)
        {
            laneFlash[lane] = 1f;
            int best = -1;
            float bestErr = float.MaxValue;
            for (int i = next; i < notes.Count && notes[i].time <= t + config.goodWindow; i++)
            {
                if (state[i] != 0 || notes[i].lane != lane)
                    continue;
                float err = Mathf.Abs(notes[i].time - t);
                if (err < bestErr)
                {
                    best = i;
                    bestErr = err;
                }
            }
            if (best < 0 || bestErr > config.goodWindow)
                return; // a stray press costs nothing
            Judge(best, bestErr <= config.perfectWindow ? Grade.Perfect : bestErr <= config.greatWindow ? Grade.Great : Grade.Good);
        }

        void Judge(int i, Grade grade)
        {
            state[i] = grade == Grade.Miss ? (byte)2 : (byte)1;
            gradeCounts[(int)grade]++;
            if (grade == Grade.Miss)
            {
                combo = 0;
            }
            else
            {
                combo++;
                maxCombo = Mathf.Max(maxCombo, combo);
                score += grade == Grade.Perfect ? config.perfectPoints : grade == Grade.Great ? config.greatPoints : config.goodPoints;
                if (sfx != null && hitClips.Count > 0)
                {
                    var n = notes[i];
                    var clip = Dub ? hitClips[n.token % hitClips.Count] : hitClips[n.lane % hitClips.Count];
                    sfx.PlayOneShot(clip, config.hitVolume * CampusRx.Core.GameSettings.EffectsVolume);
                }
            }
            view.Judgement.text = Loc.Get(GradeKeys[(int)grade]);
            view.Judgement.color = grade switch
            {
                Grade.Perfect => config.perfectColor,
                Grade.Great => config.greatColor,
                Grade.Good => config.goodColor,
                _ => config.missColor,
            };
            judgementTimer = 0.6f;
            subtitleDirty = true;
            UpdateScoreText();
        }

        void UpdateScoreText()
        {
            view.Score.text = Loc.Get("rhythm.score", score);
            view.Combo.text = combo >= 3 ? Loc.Get("rhythm.combo", combo) : "";
        }

        void Finish()
        {
            float acc = Accuracy;
            Complete(new MiniGameResult
            {
                outcome = MiniGameOutcome.Completed,
                score = score,
                maxScore = notes.Count * config.perfectPoints,
                moodDelta = Mathf.Lerp(config.moodAtZero, config.moodAtFull, acc),
                energyDelta = -config.energyCost,
                summaryKey = "rhythm.result_toast",
                summaryArgs = new object[] { Loc.Get(song.titleKey), GradeLetter(acc), Mathf.RoundToInt(acc * 100f) },
            });
        }

        float Accuracy => notes.Count == 0 ? 0f : score / (float)(notes.Count * config.perfectPoints);

        string GradeLetter(float acc) => acc >= config.gradeS ? "S" : acc >= config.gradeA ? "A" : acc >= config.gradeB ? "B" : "C";

        /// <summary>Test hook: jump to the end, counting every remaining note as Perfect.</summary>
        public void DebugFinishPerfect()
        {
            if (phase == Phase.Intro)
                StartSong();
            if (phase != Phase.Playing)
                return;
            for (int i = 0; i < notes.Count; i++)
                if (state[i] == 0)
                    Judge(i, Grade.Perfect);
            // songTime follows the DSP clock every frame, so go straight to the results.
            StopAudio();
            view.HideAllNotes();
            Enter(Phase.Results);
        }

        /// <summary>Test hook: leave the intro / results now.</summary>
        public void DebugContinue() => phaseTime = 1e6f;

        // ------------------------------------------------------------------ audio

        void EnsureAudio()
        {
            if (music == null)
            {
                music = gameObject.AddComponent<AudioSource>();
                music.playOnAwake = false;
                music.spatialBlend = 0f;
                sfx = gameObject.AddComponent<AudioSource>();
                sfx.playOnAwake = false;
                sfx.spatialBlend = 0f;
            }
            if (FindAnyObjectByType<AudioListener>() == null)
                gameObject.AddComponent<AudioListener>(); // the campus camera normally has one
        }

        void StopAudio()
        {
            if (music != null)
            {
                music.Stop();
                music.clip = null;
            }
            if (backing != null)
                Destroy(backing);
            backing = null;
            foreach (var c in hitClips)
                if (c != null)
                    Destroy(c);
            hitClips.Clear();
        }

        // ------------------------------------------------------------------ input

        static bool LanePressed(int lane)
        {
            var kb = Keyboard.current;
            var pad = Gamepad.current;
            switch (lane)
            {
                case 0: return (kb != null && (kb.dKey.wasPressedThisFrame || kb.leftArrowKey.wasPressedThisFrame)) || (pad != null && pad.dpad.left.wasPressedThisFrame);
                case 1: return (kb != null && (kb.fKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame)) || (pad != null && pad.dpad.down.wasPressedThisFrame);
                case 2: return (kb != null && (kb.jKey.wasPressedThisFrame || kb.upArrowKey.wasPressedThisFrame)) || (pad != null && pad.buttonSouth.wasPressedThisFrame);
                default: return (kb != null && (kb.kKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame)) || (pad != null && pad.buttonEast.wasPressedThisFrame);
            }
        }

        static bool DubPressed()
        {
            var kb = Keyboard.current;
            if (kb != null && (kb.spaceKey.wasPressedThisFrame || kb.jKey.wasPressedThisFrame || kb.fKey.wasPressedThisFrame))
                return true;
            var pad = Gamepad.current;
            return pad != null && (pad.buttonSouth.wasPressedThisFrame || pad.rightTrigger.wasPressedThisFrame);
        }

        static bool ContinuePressed()
        {
            var kb = Keyboard.current;
            if (kb != null && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame))
                return true;
            var pad = Gamepad.current;
            return pad != null && pad.buttonSouth.wasPressedThisFrame;
        }

        static bool QuitPressed()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame)
                return true;
            var pad = Gamepad.current;
            return pad != null && pad.startButton.wasPressedThisFrame;
        }

        // ------------------------------------------------------------------ view

        void RenderNotes(float t, float dt)
        {
            int slot = 0;
            for (int i = next; i < notes.Count && slot < RhythmView.PoolSize; i++)
            {
                var n = notes[i];
                float along = (n.time - t) / config.approachSeconds;
                if (along > 1.05f)
                    break;
                if (state[i] != 0)
                    continue;
                Color c = Dub ? config.dubNoteColor : config.laneNoteColors[n.lane % config.laneNoteColors.Length];
                view.ShowNote(slot++, n.lane, along, Dub ? n.text : null, c);
            }
            for (; slot < RhythmView.PoolSize; slot++)
                view.HideNote(slot);

            int lanes = Dub ? 1 : RhythmChart.BandLanes;
            for (int lane = 0; lane < lanes; lane++)
            {
                laneFlash[lane] = Mathf.Max(0f, laneFlash[lane] - dt * 5f);
                view.SetLaneFlash(lane, laneFlash[lane]);
            }
            if (judgementTimer > 0f)
            {
                judgementTimer -= dt;
                if (judgementTimer <= 0f)
                    view.Judgement.text = "";
            }
        }

        void RenderSubtitle()
        {
            int line = next < notes.Count ? notes[next].line : tokensPerLine.Count - 1;
            // Keep showing the finished line until the next one is close.
            if (next < notes.Count && next > 0 && notes[next - 1].line != line && notes[next].time - songTime > 1.2f)
                line = notes[next - 1].line;
            if (line == shownLine && !subtitleDirty)
                return;
            shownLine = line;
            subtitleDirty = false;
            if (line < 0 || line >= tokensPerLine.Count)
            {
                view.Subtitle.text = "";
                view.Speaker.text = "";
                return;
            }
            view.Speaker.text = song.speakerKeys != null && line < song.speakerKeys.Length && !string.IsNullOrEmpty(song.speakerKeys[line])
                ? Loc.Get(song.speakerKeys[line]) : "";
            var tokens = tokensPerLine[line];
            bool words = lineTexts[line].IndexOf(' ') >= 0;
            sb.Clear();
            int first = FirstNoteOfLine(line);
            for (int k = 0; k < tokens.Count; k++)
            {
                byte st = first >= 0 && first + k < state.Length ? state[first + k] : (byte)0;
                Color c = st == 1 ? config.sungColor : st == 2 ? config.missColor : config.unsungColor;
                sb.Append("<color=#").Append(ColorUtility.ToHtmlStringRGBA(c)).Append('>').Append(tokens[k]).Append("</color>");
                if (words && k + 1 < tokens.Count)
                    sb.Append(' ');
            }
            view.Subtitle.text = sb.ToString();
        }

        int FirstNoteOfLine(int line)
        {
            for (int i = 0; i < notes.Count; i++)
                if (notes[i].line == line)
                    return i;
            return -1;
        }

        void Render()
        {
            if (view == null)
                return;
            switch (phase)
            {
                case Phase.Intro:
                    view.SetupLanes(Dub ? 1 : RhythmChart.BandLanes, Dub, null);
                    view.ShowPanel(true);
                    view.Title.text = Loc.Get(song.titleKey);
                    view.Score.text = "";
                    view.Combo.text = "";
                    view.Speaker.text = "";
                    view.Subtitle.text = "";
                    view.PanelText.text = Loc.Get("rhythm.intro_title", Loc.Get(song.titleKey), Mathf.RoundToInt(song.bpm)) + "\n\n" +
                                          Loc.Get(Dub ? "rhythm.intro_dub" : "rhythm.intro_band");
                    view.Hint.text = Loc.Get("rhythm.hint_start");
                    break;
                case Phase.Results:
                    float acc = Accuracy;
                    view.ShowPanel(true);
                    view.Speaker.text = "";
                    view.Subtitle.text = "";
                    view.Judgement.text = "";
                    view.PanelText.text =
                        Loc.Get("rhythm.result_title", Loc.Get(song.titleKey)) + "\n\n" +
                        Loc.Get("rhythm.result_grade", GradeLetter(acc), Mathf.RoundToInt(acc * 100f)) + "\n" +
                        Loc.Get("rhythm.result_counts", gradeCounts[0], gradeCounts[1], gradeCounts[2], gradeCounts[3]) + "\n" +
                        Loc.Get("rhythm.result_combo", maxCombo) + "\n\n" +
                        Loc.Get(acc >= config.gradeA ? "rhythm.comment_great" : acc >= config.gradeB ? "rhythm.comment_ok" : "rhythm.comment_poor");
                    view.Hint.text = Loc.Get("rhythm.hint_finish");
                    break;
            }
        }
    }
}
