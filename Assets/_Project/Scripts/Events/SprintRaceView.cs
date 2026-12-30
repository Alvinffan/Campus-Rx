using System;
using CampusRx.Core;
using CampusRx.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace CampusRx.Events
{
    /// <summary>
    /// 百米赛跑 (校运会): an overlay race. 各就位 — 预备 — 跑！ then alternate left / right (A D, ← →, LB RB) as fast as
    /// you can; each alternating press adds speed, the same key twice adds little, speed fades. Eight lanes, the
    /// player in lane 4, rivals with random finishing times. Pressing before 跑 is a false start (one is forgiven).
    /// Then a result card; Enter closes it and the callback gets (rank, seconds) — rank 0 = disqualified.
    /// </summary>
    public sealed class SprintRaceView : MonoBehaviour
    {
        [SerializeField] GameSession session;
        [SerializeField] HudStyle style;
        [SerializeField] InputActionAsset inputActions;

        const float Distance = 100f, W = 980f, LaneH = 46f, TrackX0 = -400f, TrackX1 = 400f;
        static readonly Color Bg = new Color(0.08f, 0.1f, 0.13f, 0.92f), Track = new Color(0.72f, 0.28f, 0.22f),
            LaneLine = new Color(1f, 1f, 1f, 0.75f), Me = new Color(1f, 0.85f, 0.2f), Rival = new Color(0.85f, 0.88f, 0.92f);

        enum Phase { Closed, Marks, Set, Run, Result }

        Phase phase;
        InputAction submit;
        Font font;
        bool ownsFont;
        GameObject root;
        RectTransform panel;
        Text title, call, timer, hint, result;
        RectTransform[] dots;
        Text[] laneLabels;
        float phaseEnd, t, speed, myPos, myTime;
        float[] rivalVmax, rivalTimes, rivalPos;
        int last = 0, falseStarts, rank;
        bool finished, dq;
        Action<int, float> onDone;
        SportsMeetConfig cfg;
        float energy01 = 1f;
        float autoRate, autoNext; // tests: simulated presses per second
        int autoDue = 1;           // tests: presses due this frame
        int autoSide = 1;

        public bool IsOpen => phase != Phase.Closed;
        public int Rank => rank;
        public float MyTime => myTime;

        void Awake()
        {
            if (session == null || style == null || inputActions == null) { enabled = false; return; }
            submit = inputActions.FindAction("UI/Submit", throwIfNotFound: false);
            Build();
            root.SetActive(false);
        }

        void OnDestroy() { if (ownsFont && font != null) Destroy(font); }

        /// <summary>Start a race; <paramref name="done"/> gets (rank, seconds) when the result card is closed.</summary>
        public void Open(SportsMeetConfig config, Action<int, float> done)
        {
            if (root == null || config == null) return;
            cfg = config;
            onDone = done;
            falseStarts = 0; dq = false;
            energy01 = Mathf.Clamp01(session.Stats != null ? session.Stats.energy / Mathf.Max(1f, cfg.tiredBelowEnergy) : 1f);
            int n = Mathf.Clamp(cfg.lanes, 2, dots.Length);
            rivalVmax = new float[n]; rivalTimes = new float[n]; rivalPos = new float[n];
            for (int i = 0; i < n; i++)
            {
                rivalTimes[i] = UnityEngine.Random.Range(cfg.rivalTimes.x, cfg.rivalTimes.y);
                // d(t) = v (t - tau (1 - e^{-t/tau})), tau = 1.1 s: solve v so that d(T) = 100.
                const float tau = 1.1f;
                float T = rivalTimes[i];
                rivalVmax[i] = Distance / (T - tau * (1f - Mathf.Exp(-T / tau)));
            }
            for (int i = 0; i < dots.Length; i++) dots[i].gameObject.SetActive(i < n);
            title.text = Loc.Get("sports.race.title");
            root.SetActive(true);
            session.SetUiOpen(true);
            submit?.Enable();
            StartCountdown();
        }

        /// <summary>Playtest: mash automatically at this many presses per second (0 = off).</summary>
        public void DebugAutoRun(float pressesPerSecond) { autoRate = pressesPerSecond; autoNext = 0f; }

        void StartCountdown()
        {
            phase = Phase.Marks;
            phaseEnd = Time.unscaledTime + 1.2f;
            t = 0f; speed = 0f; myPos = 0f; myTime = 0f; last = 0; finished = false; rank = 0;
            for (int i = 0; i < rivalPos.Length; i++) rivalPos[i] = 0f;
            call.text = Loc.Get("sports.race.marks");
            result.text = "";
            hint.text = Loc.Get("sports.race.hint");
            Draw();
        }

        int PressedSide()
        {
            if (autoRate > 0f && phase == Phase.Run)
            {
                if (Time.unscaledTime < autoNext) return 0;
                // Count every press due since the last frame, so a slow editor frame rate doesn't slow the runner.
                autoDue = 0;
                if (autoNext <= 0f) autoNext = Time.unscaledTime;
                while (autoNext <= Time.unscaledTime && autoDue < 20) { autoNext += 1f / autoRate; autoDue++; }
                autoSide = -autoSide;
                return autoSide;
            }
            var k = Keyboard.current;
            var g = Gamepad.current;
            bool left = (k != null && (k.aKey.wasPressedThisFrame || k.leftArrowKey.wasPressedThisFrame))
                        || (g != null && (g.leftShoulder.wasPressedThisFrame || g.leftTrigger.wasPressedThisFrame || g.dpad.left.wasPressedThisFrame));
            bool right = (k != null && (k.dKey.wasPressedThisFrame || k.rightArrowKey.wasPressedThisFrame))
                         || (g != null && (g.rightShoulder.wasPressedThisFrame || g.rightTrigger.wasPressedThisFrame || g.dpad.right.wasPressedThisFrame));
            if (left && !right) return -1;
            if (right && !left) return 1;
            return 0;
        }

        void Update()
        {
            if (phase == Phase.Closed) return;
            float now = Time.unscaledTime, dt = Time.unscaledDeltaTime;
            int press = PressedSide();
            switch (phase)
            {
                case Phase.Marks:
                    if (now >= phaseEnd) { phase = Phase.Set; phaseEnd = now + UnityEngine.Random.Range(1.0f, 2.2f); call.text = Loc.Get("sports.race.set"); }
                    break;
                case Phase.Set:
                    if (press != 0 && autoRate <= 0f)
                    {
                        falseStarts++;
                        if (falseStarts > cfg.falseStartsAllowed) { dq = true; ShowResult(); }
                        else { call.text = Loc.Get("sports.race.false_start"); phase = Phase.Marks; phaseEnd = now + 1.6f; }
                        break;
                    }
                    if (now >= phaseEnd) { phase = Phase.Run; call.text = Loc.Get("sports.race.go"); CampusRx.Audio.EventSfx.Play(CampusRx.Audio.EventSfx.Kind.Pistol, 0.8f); }
                    break;
                case Phase.Run:
                    t += dt;
                    {
                        // Exponential decay (frame-rate independent); simulated presses are spread over the frame.
                        int n = press != 0 && autoRate > 0f ? Mathf.Max(1, autoDue) : 1;
                        float decay = Mathf.Exp(-dt / n / Mathf.Max(0.05f, cfg.decaySeconds));
                        for (int k = 0; k < n; k++)
                        {
                            if (press != 0) speed += cfg.impulse * (press != last || n > 1 ? 1f : cfg.sameKeyFactor);
                            speed *= decay;
                        }
                        if (press != 0) last = press;
                    }
                    float cap = cfg.maxSpeed * Mathf.Lerp(0.8f, 1f, energy01);
                    speed = Mathf.Clamp(speed, 0f, cap);
                    if (!finished)
                    {
                        myPos += speed * dt;
                        if (myPos >= Distance) { myPos = Distance; finished = true; myTime = t; CampusRx.Audio.EventSfx.Play(CampusRx.Audio.EventSfx.Kind.Cheer, 0.7f); }
                    }
                    const float tau = 1.1f;
                    for (int i = 0; i < rivalPos.Length; i++)
                        rivalPos[i] = Mathf.Min(Distance, rivalVmax[i] * (t - tau * (1f - Mathf.Exp(-t / tau))));
                    timer.text = t.ToString("0.00") + " s";
                    if (t > 0.6f) call.text = "";
                    if (finished || t > 30f) { if (!finished) myTime = 30f; ShowResult(); }
                    Draw();
                    break;
                case Phase.Result:
                    if (submit != null && submit.WasPressedThisFrame() && now > phaseEnd) Close();
                    else if (autoRate > 0f && now > phaseEnd + 0.5f) Close();
                    break;
            }
        }

        void ShowResult()
        {
            phase = Phase.Result;
            phaseEnd = Time.unscaledTime + 0.6f;
            if (dq) { rank = 0; result.text = Loc.Get("sports.race.dq"); }
            else
            {
                rank = 1;
                foreach (var rt in rivalTimes) if (rt < myTime) rank++;
                result.text = Loc.Get("sports.race.result", rank, myTime.ToString("0.00"), Loc.Get("sports.medal." + Mathf.Clamp(rank, 1, 4)));
            }
            call.text = "";
            hint.text = Loc.Get("sports.race.close");
        }

        void Close()
        {
            phase = Phase.Closed;
            autoRate = 0f;
            root.SetActive(false);
            session.SetUiOpen(false);
            var cb = onDone;
            onDone = null;
            cb?.Invoke(rank, myTime);
        }

        void Draw()
        {
            int n = rivalPos.Length;
            int meLane = n / 2 - 1; // lane 4 of 8 (index 3)
            for (int i = 0; i < n; i++)
            {
                float d = i == meLane ? myPos : rivalPos[i];
                var p = dots[i].anchoredPosition;
                p.x = Mathf.Lerp(TrackX0, TrackX1, d / Distance);
                dots[i].anchoredPosition = p;
                dots[i].GetComponent<Image>().color = i == meLane ? Me : Rival;
                laneLabels[i].text = i == meLane ? Loc.Get("sports.race.you") : (i + 1).ToString();
            }
        }

        // ------------------------------------------------------------------ UI

        Text Label(string n, int size, Color c, TextAnchor a, Vector2 pos, Vector2 sz)
        {
            var tx = UiBuild.CreateText(n, panel, font, size, c, a, null);
            tx.rectTransform.anchorMin = tx.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            tx.rectTransform.sizeDelta = sz;
            tx.rectTransform.anchoredPosition = pos;
            tx.horizontalOverflow = HorizontalWrapMode.Wrap;
            return tx;
        }

        Image Box(string n, Color c, Vector2 pos, Vector2 sz)
        {
            var img = UiBuild.CreateImage(n, panel, c);
            img.rectTransform.anchorMin = img.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            img.rectTransform.sizeDelta = sz;
            img.rectTransform.anchoredPosition = pos;
            return img;
        }

        void Build()
        {
            font = UiFont.Create(style.fontNames, style.fontBaseSize, out ownsFont);
            var canvasRt = UiBuild.CreateRect("SprintRaceCanvas", transform);
            root = canvasRt.gameObject;
            var canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 255;
            var scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = style.referenceResolution;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = style.matchWidthOrHeight;
            var p = UiBuild.CreateImage("Panel", canvasRt, Bg);
            panel = p.rectTransform;
            UiBuild.Place(panel, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(W, 640f));

            title = Label("Title", 30, Color.white, TextAnchor.MiddleCenter, new Vector2(0f, 270f), new Vector2(W - 60f, 44f));
            timer = Label("Timer", 26, Me, TextAnchor.MiddleRight, new Vector2(0f, 228f), new Vector2(W - 80f, 36f));
            const int lanes = 8;
            float top = 175f;
            Box("Track", Track, new Vector2(0f, top - LaneH * lanes * 0.5f), new Vector2(TrackX1 - TrackX0 + 60f, LaneH * lanes));
            dots = new RectTransform[lanes];
            laneLabels = new Text[lanes];
            for (int i = 0; i <= lanes; i++)
                Box("LaneLine", LaneLine, new Vector2(0f, top - i * LaneH), new Vector2(TrackX1 - TrackX0 + 60f, 2f));
            Box("Start", Color.white, new Vector2(TrackX0, top - LaneH * lanes * 0.5f), new Vector2(4f, LaneH * lanes));
            Box("Finish", Color.white, new Vector2(TrackX1, top - LaneH * lanes * 0.5f), new Vector2(8f, LaneH * lanes));
            for (int i = 0; i < lanes; i++)
            {
                float y = top - (i + 0.5f) * LaneH;
                dots[i] = Box("Runner_" + i, Rival, new Vector2(TrackX0, y), new Vector2(26f, 26f)).rectTransform;
                laneLabels[i] = Label("Lane_" + i, 18, Color.white, TextAnchor.MiddleRight, new Vector2(TrackX0 - 70f, y), new Vector2(80f, 30f));
            }
            call = Label("Call", 54, Color.white, TextAnchor.MiddleCenter, new Vector2(0f, top - LaneH * lanes * 0.5f), new Vector2(W, 80f));
            call.GetComponent<Text>().fontStyle = FontStyle.Bold;
            result = Label("Result", 26, Color.white, TextAnchor.MiddleCenter, new Vector2(0f, -240f), new Vector2(W - 80f, 70f));
            hint = Label("Hint", 20, new Color(0.8f, 0.82f, 0.86f), TextAnchor.MiddleCenter, new Vector2(0f, -290f), new Vector2(W - 80f, 30f));
        }

#if UNITY_EDITOR
        public void Configure(GameSession s, HudStyle h, InputActionAsset a) { session = s; style = h; inputActions = a; }
#endif
    }
}
