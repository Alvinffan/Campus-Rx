using System;
using System.Collections;
using System.Collections.Generic;
using CampusRx.Audio;
using CampusRx.Core;
using CampusRx.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace CampusRx.Story
{
    /// <summary>
    /// New-game prologue 「毕业第七年」: a flat blue-grey silhouette short in five panels (city morning → subway → the office
    /// emptying around you → asleep at the desk on a rainy night, the phone's 「那年今日」 memory lights up → one pink
    /// cherry petal, white) that hands over to the 3D campus on the first morning of freshman year.
    /// Drawn on its own overlay canvas (built on Play, destroyed after), runs on unscaled time, hold a key to skip.
    /// </summary>
    public sealed class PrologueView : MonoBehaviour
    {
        [SerializeField] PrologueConfig config;
        [SerializeField] HudStyle style;

        const float SW = 1920f, SH = 1080f;
        const int SampleRate = 22050;

        GameObject canvasGo;
        RectTransform stage, panel;
        Image fade, skipFill, backdrop;
        Text caption, skipHint;
        Font font;
        bool ownsFont, skipRequested;
        float skipHeld;
        AudioSource loop, shot, music, voice;
        float musicLevel, musicFadeFrom = -1f, musicFadeTime, musicFadeLen;
        readonly List<AudioClip> clips = new List<AudioClip>();
        Action onDone;

        public bool IsPlaying { get; private set; }
        /// <summary>0 = black pre-roll, 1 city, 2 subway, 3 office, 4 rain, 5 petal, 6 waking (white fade over the campus).</summary>
        public int Panel { get; private set; }
        /// <summary>Seconds (unscaled) into the current panel.</summary>
        public float PanelTime { get; private set; }

        /// <summary>Play the prologue; <paramref name="done"/> runs once the screen is white (campus can be set up under it).</summary>
        public void Play(Action done)
        {
            if (IsPlaying || config == null) { done?.Invoke(); return; }
            onDone = done;
            IsPlaying = true;
            skipRequested = false;
            skipHeld = 0f;
            Build();
            StartCoroutine(Run());
        }

        /// <summary>Jump to the end (also the playtest hook).</summary>
        public void Skip() => skipRequested = true;

        void OnDestroy() => Cleanup();

        void Update()
        {
            if (!IsPlaying || skipRequested || Panel >= 6) return;
            var kb = Keyboard.current;
            var pad = Gamepad.current;
            bool held = (kb != null && (kb.enterKey.isPressed || kb.spaceKey.isPressed || kb.escapeKey.isPressed))
                        || (pad != null && (pad.buttonSouth.isPressed || pad.startButton.isPressed));
            skipHeld = held ? skipHeld + Time.unscaledDeltaTime : Mathf.Max(0f, skipHeld - Time.unscaledDeltaTime * 2f);
            if (skipFill != null)
            {
                skipFill.fillAmount = skipHeld / config.skipHoldSeconds;
                skipHint.color = new Color(1f, 1f, 1f, held || skipHeld > 0f ? 0.9f : 0.45f);
            }
            if (skipHeld >= config.skipHoldSeconds) skipRequested = true;
        }

        // ------------------------------------------------------------------ timeline

        IEnumerator Run()
        {
            Panel = 0;
            PlayOnce(SoundSynth.Alarm(SampleRate), 0.55f);
            yield return Hold(2.4f, t => SetCaption(null, 0f));
            if (!skipRequested) { Panel = 1; StartMusic(); PlayLoop(SoundSynth.CityLoop(SampleRate), 0.4f); yield return City(); }
            if (!skipRequested) { Panel = 2; yield return Subway(); }
            if (!skipRequested) { Panel = 3; yield return Office(); }
            if (!skipRequested) { Panel = 4; yield return Rain(); }
            if (!skipRequested) { Panel = 5; yield return Petal(); }

            // White, then the campus fades in underneath: the first morning of freshman year.
            Panel = 6;
            ClearPanel();
            loop.Stop();
            FadeMusic(skipRequested ? 1.2f : 2.5f);
            backdrop.enabled = false; // the campus shows through as the white fades
            fade.color = Color.white;
            caption.color = Color.clear;
            if (skipHint != null) skipHint.transform.parent.gameObject.SetActive(false);
            SetLetterbox(false);
            var cb = onDone;
            onDone = null;
            cb?.Invoke();
            yield return null;
            float d = config.wakeFadeSeconds;
            caption.text = Bilingual("prologue.wake");
            caption.rectTransform.anchoredPosition = new Vector2(0f, 300f);
            for (float t = 0f; t < d + 2f; t += Time.unscaledDeltaTime)
            {
                fade.color = new Color(1f, 1f, 1f, 1f - Smooth(t / d));
                float a = Mathf.Clamp01(t / 0.6f) * Mathf.Clamp01((d + 2f - t) / 0.8f);
                var tc = Color.Lerp(new Color(0.2f, 0.21f, 0.24f), Color.white, Smooth(t / d));
                caption.color = new Color(tc.r, tc.g, tc.b, a);
                yield return null;
            }
            Cleanup();
            IsPlaying = false;
        }

        IEnumerator City()
        {
            var far = Layer(config.cityFar, panel);
            var mid = Layer(config.cityMid, panel);
            var front = Layer(config.cityFront, panel);
            var crowd = new List<(RectTransform rt, RawImage img, float speed, float phase)>();
            var rng = new System.Random(3);
            for (int i = 0; i < 16; i++)
            {
                float s = 0.75f + (float)rng.NextDouble() * 0.3f;
                var img = Sprite(config.walkerA, panel, new Vector2(220f, 460f) * s, new Vector2(-1100f + i * 150f + (float)rng.NextDouble() * 60f, -400f + 230f * s), new Vector2(0.5f, 0.5f));
                float speed = 140f + (float)rng.NextDouble() * 70f;
                crowd.Add((img.rectTransform, img, speed, (float)rng.NextDouble()));
            }
            var hero = Sprite(config.heroA, panel, new Vector2(220f, 460f) * 1.05f, new Vector2(120f, -400f + 240f), new Vector2(0.5f, 0.5f));
            float dur = config.citySeconds;
            yield return Hold(dur, t =>
            {
                float u = t / dur;
                far.rectTransform.anchoredPosition = new Vector2(Mathf.Lerp(50f, -50f, u), 0f);
                mid.rectTransform.anchoredPosition = new Vector2(Mathf.Lerp(130f, -130f, u), 0f);
                front.rectTransform.anchoredPosition = new Vector2(Mathf.Lerp(200f, -200f, u), 0f);
                foreach (var c in crowd)
                {
                    var p = c.rt.anchoredPosition;
                    p.x -= c.speed * Time.unscaledDeltaTime;
                    if (p.x < -1150f) p.x += 2300f;
                    c.rt.anchoredPosition = p;
                    c.img.texture = Mathf.Repeat(t * 4.2f + c.phase, 1f) < 0.5f ? config.walkerA : config.walkerB;
                }
                hero.rectTransform.anchoredPosition = new Vector2(120f - 40f * t, -400f + 240f + Mathf.Abs(Mathf.Sin(t * 5.6f)) * 3f);
                hero.texture = Mathf.Repeat(t * 2.8f, 1f) < 0.5f ? config.heroA : config.heroB;
                Captions(t, ("prologue.city.1", 0.6f, 4.0f), ("prologue.city.2", 4.4f, dur - 0.5f));
            });
        }

        IEnumerator Subway()
        {
            var tunnel = Image(panel, new Color(0.06f, 0.08f, 0.11f), Vector2.zero, new Vector2(SW + 300f, SH + 200f));
            var streaks = new List<RectTransform>();
            var rng = new System.Random(8);
            for (int i = 0; i < 12; i++)
            {
                bool warm = rng.NextDouble() < 0.5;
                var s = Sprite(config.softDot, panel, new Vector2(260f + (float)rng.NextDouble() * 300f, 10f + (float)rng.NextDouble() * 10f),
                    new Vector2(-1100f + (float)rng.NextDouble() * 2200f, 150f - (float)rng.NextDouble() * 250f), new Vector2(0.5f, 0.5f));
                s.color = warm ? new Color(0.85f, 0.7f, 0.45f, 0.55f) : new Color(0.6f, 0.75f, 0.85f, 0.45f);
                streaks.Add(s.rectTransform);
            }
            var car = Layer(config.subwayCar, panel);
            float[] xs = { -760f, -400f, 20f, 420f, 780f };
            var riders = new List<RectTransform>();
            for (int i = 0; i < xs.Length; i++)
            {
                var tex = i == 2 ? config.riderPhone : i % 2 == 0 ? config.riderHold : config.riderHold2;
                var r = Sprite(tex, panel, new Vector2(420f, 1100f) * (i == 2 ? 0.86f : 0.82f), new Vector2(xs[i], -560f), new Vector2(0.5f, 0f));
                if (i == 4 || i == 1) r.rectTransform.localScale = new Vector3(-1f, 1f, 1f);
                riders.Add(r.rectTransform);
            }
            var glow = Sprite(config.softDot, riders[2], new Vector2(80f, 56f), new Vector2(0f, 95f), new Vector2(0.5f, 0.5f));
            glow.color = config.screenGlow;
            PlayLoop(SoundSynth.TrainLoop(SampleRate), 0.55f);
            float dur = config.subwaySeconds;
            yield return Hold(dur, t =>
            {
                foreach (var s in streaks)
                {
                    var p = s.anchoredPosition;
                    p.x -= 2600f * Time.unscaledDeltaTime;
                    if (p.x < -1300f) p.x += 2600f;
                    s.anchoredPosition = p;
                }
                float shake = Mathf.Sin(t * 53f) * 1.5f + Mathf.Sin(t * 1.7f) * 4f;
                car.rectTransform.anchoredPosition = new Vector2(0f, shake);
                for (int i = 0; i < riders.Count; i++)
                    riders[i].localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 1.7f + i * 0.4f) * 1.4f);
                glow.color = new Color(config.screenGlow.r, config.screenGlow.g, config.screenGlow.b, config.screenGlow.a * (0.5f + 0.1f * Mathf.Sin(t * 3f)));
                Captions(t, ("prologue.subway.1", 0.6f, 4.2f), ("prologue.subway.2", 4.6f, dur - 0.5f));
            });
            FadeLoop();
        }

        IEnumerator Office()
        {
            var zoom = UiBuild.CreateRect("Zoom", panel);
            zoom.sizeDelta = config.layerSize;
            var back = Layer(config.officeBack, zoom);
            var glows = new List<(Image img, float off)>();
            var rng = new System.Random(12);
            for (int i = 0; i < config.officeMonitors.Length; i++)
            {
                var m = config.officeMonitors[i];
                var g = new GameObject("Glow", typeof(RectTransform)).AddComponent<Image>();
                g.rectTransform.SetParent(back.rectTransform, false);
                g.sprite = config.rounded;
                g.type = UnityEngine.UI.Image.Type.Sliced;
                g.raycastTarget = false;
                At(g.rectTransform, back.rectTransform, m.x, m.y, m.z, m.w);
                g.color = config.screenGlow;
                glows.Add((g, i == 0 ? 999f : 1.5f + (float)rng.NextDouble() * 7.5f));
            }
            var clock = Sprite(config.clockFace, back.rectTransform, new Vector2(120f, 120f), Vector2.zero, new Vector2(0.5f, 0.5f));
            At(clock.rectTransform, back.rectTransform, config.officeClock.x - 60f, config.officeClock.y - 60f, 120f, 120f);
            var hourHand = Image(clock.rectTransform, new Color(0.15f, 0.16f, 0.18f), Vector2.zero, new Vector2(6f, 30f));
            var minHand = Image(clock.rectTransform, new Color(0.15f, 0.16f, 0.18f), Vector2.zero, new Vector2(3.5f, 44f));
            hourHand.rectTransform.pivot = minHand.rectTransform.pivot = new Vector2(0.5f, 0.1f);
            hourHand.rectTransform.anchoredPosition = minHand.rectTransform.anchoredPosition = Vector2.zero;
            var front = Layer(config.officeFront, zoom);
            var screenLight = Sprite(config.softDot, zoom, new Vector2(1500f, 900f), new Vector2(0f, -60f), new Vector2(0.5f, 0.5f));
            screenLight.color = new Color(config.screenGlow.r, config.screenGlow.g, config.screenGlow.b, 0.10f);
            screenLight.transform.SetSiblingIndex(front.transform.GetSiblingIndex());
            PlayLoop(SoundSynth.TypingLoop(SampleRate), 0.22f);
            var tick = SoundSynth.ClockTick(SampleRate);
            clips.Add(tick);
            float dur = config.officeSeconds, nextTick = 0.3f;
            yield return Hold(dur, t =>
            {
                float u = t / dur;
                float s = Mathf.Lerp(1f, 1.07f, Smooth(u));
                zoom.localScale = new Vector3(s, s, 1f);
                float minutes = Mathf.Lerp(9f * 60f, 23f * 60f + 40f, Smooth(Mathf.Clamp01((t - 0.5f) / (dur - 1.5f))));
                hourHand.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -(minutes / 60f % 12f) * 30f);
                minHand.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -(minutes % 60f) * 6f);
                foreach (var g in glows)
                {
                    float a = g.off > 900f ? 0.85f + 0.05f * Mathf.Sin(t * 7f) : 1f - Mathf.Clamp01((t - g.off) / 0.25f);
                    g.img.color = new Color(config.screenGlow.r, config.screenGlow.g, config.screenGlow.b, config.screenGlow.a * a);
                }
                if (t >= nextTick) { shot.PlayOneShot(tick, Volume(0.16f)); nextTick += 1f; }
                Captions(t, ("prologue.office.1", 0.6f, 4.8f), ("prologue.office.2", 5.6f, dur - 0.5f));
            });
            FadeLoop();
        }

        IEnumerator Rain()
        {
            var back = Layer(config.rainBack, panel);
            var drops = new List<(RectTransform rt, float speed)>();
            var rng = new System.Random(21);
            for (int i = 0; i < 45; i++)
            {
                var d = Sprite(config.softDot, panel, Vector2.one * (6f + (float)rng.NextDouble() * 10f),
                    new Vector2(-960f + (float)rng.NextDouble() * 1920f, -300f + (float)rng.NextDouble() * 800f), new Vector2(0.5f, 0.5f));
                d.color = new Color(0.75f, 0.82f, 0.9f, 0.25f);
            }
            for (int i = 0; i < 80; i++)
            {
                var r = Image(panel, new Color(0.75f, 0.82f, 0.9f, 0.10f + (float)rng.NextDouble() * 0.16f),
                    new Vector2(-1000f + (float)rng.NextDouble() * 2000f, -600f + (float)rng.NextDouble() * 1300f), new Vector2(2f, 50f + (float)rng.NextDouble() * 90f));
                r.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -8f);
                drops.Add((r.rectTransform, 900f + (float)rng.NextDouble() * 700f));
            }
            var monitorLight = Sprite(config.softDot, panel, new Vector2(1300f, 1300f), new Vector2(-980f, -150f), new Vector2(0.5f, 0.5f));
            monitorLight.color = new Color(config.screenGlow.r, config.screenGlow.g, config.screenGlow.b, 0.16f);
            var front = Layer(config.rainFront, panel);
            front.rectTransform.anchoredPosition = new Vector2(0f, 80f); // desk clear of the letterbox
            // phone lying on the desk and its lock-screen memory card
            var phone = new GameObject("Phone", typeof(RectTransform)).AddComponent<Image>();
            phone.rectTransform.SetParent(front.rectTransform, false);
            phone.sprite = config.rounded; phone.type = UnityEngine.UI.Image.Type.Sliced; phone.raycastTarget = false;
            At(phone.rectTransform, front.rectTransform, config.phoneSpot.x - 110f, config.phoneSpot.y - 22f, 220f, 22f);
            phone.color = new Color(0.02f, 0.03f, 0.04f);
            var phoneGlow = Sprite(config.softDot, front.rectTransform, new Vector2(320f, 120f), Vector2.zero, new Vector2(0.5f, 0.5f));
            At(phoneGlow.rectTransform, front.rectTransform, config.phoneSpot.x - 160f, config.phoneSpot.y - 80f, 320f, 120f);
            phoneGlow.color = Color.clear;
            var card = UiBuild.CreateRect("MemoryCard", panel);
            UiBuild.Place(card, new Vector2(0.5f, 0.5f), new Vector2(430f, 150f), new Vector2(560f, 150f));
            var cardBg = card.gameObject.AddComponent<Image>();
            cardBg.sprite = config.rounded; cardBg.type = UnityEngine.UI.Image.Type.Sliced; cardBg.raycastTarget = false;
            var thumb = Image(card, new Color(0.78f, 0.62f, 0.66f), new Vector2(-205f, 0f), new Vector2(100f, 100f));
            var cardTitle = UiBuild.CreateText("Title", card, font, 26, Color.white, TextAnchor.UpperLeft, null);
            UiBuild.Place(cardTitle.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(65f, 22f), new Vector2(380f, 40f));
            var cardText = UiBuild.CreateText("Text", card, font, 22, Color.white, TextAnchor.UpperLeft, null);
            UiBuild.Place(cardText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(65f, -24f), new Vector2(380f, 60f));
            cardTitle.text = Loc.Get("prologue.memory.title");
            cardText.text = Loc.Get("prologue.memory.text");
            var notify = SoundSynth.Notify(SampleRate);
            clips.Add(notify);
            bool rang = false;
            PlayLoop(SoundSynth.RainLoop(SampleRate), 0.3f);
            float dur = config.rainSeconds, cardAt = 4.2f, cardEnd = 9.2f;
            yield return Hold(dur, t =>
            {
                back.rectTransform.anchoredPosition = new Vector2(Mathf.Lerp(40f, -40f, t / dur), 0f);
                foreach (var d in drops)
                {
                    var p = d.rt.anchoredPosition;
                    p.y -= d.speed * Time.unscaledDeltaTime;
                    p.x -= d.speed * 0.14f * Time.unscaledDeltaTime;
                    if (p.y < -700f) { p.y += 1400f; p.x += 196f; }
                    d.rt.anchoredPosition = p;
                }
                if (!rang && t >= cardAt) { rang = true; shot.PlayOneShot(notify, Volume(0.5f)); }
                float lit = Mathf.Clamp01((t - cardAt) / 0.3f) * Mathf.Clamp01((cardEnd + 0.8f - t) / 0.8f);
                phoneGlow.color = new Color(0.75f, 0.85f, 0.95f, 0.45f * lit);
                float ca = Mathf.Clamp01((t - cardAt - 0.2f) / 0.5f) * Mathf.Clamp01((cardEnd - t) / 0.6f);
                cardBg.color = new Color(0.16f, 0.18f, 0.22f, 0.85f * ca);
                thumb.color = new Color(0.82f, 0.62f, 0.68f, ca);
                cardTitle.color = new Color(1f, 1f, 1f, ca);
                cardText.color = new Color(0.85f, 0.87f, 0.9f, ca);
                card.anchoredPosition = new Vector2(430f, 150f + 20f * (1f - ca));
                Captions(t, ("prologue.rain.1", 0.6f, 3.8f), ("prologue.rain.2", 9.0f, dur - 0.4f));
            });
        }

        IEnumerator Petal()
        {
            var dark = Image(panel, Color.black, Vector2.zero, new Vector2(SW + 400f, SH + 400f));
            var petalGlow = Sprite(config.softDot, panel, new Vector2(150f, 150f), Vector2.zero, new Vector2(0.5f, 0.5f));
            var petal = Sprite(config.petal, panel, new Vector2(54f, 54f), Vector2.zero, new Vector2(0.5f, 0.5f));
            petal.color = config.petalColor;
            var more = new List<(RawImage img, Vector2 start, float speed, float spin, float delay)>();
            var rng = new System.Random(4);
            for (int i = 0; i < 40; i++)
            {
                var p = Sprite(config.petal, panel, Vector2.one * (24f + (float)rng.NextDouble() * 26f), new Vector2(0f, 900f), new Vector2(0.5f, 0.5f));
                p.color = Color.clear;
                more.Add((p, new Vector2(-1100f + (float)rng.NextDouble() * 2000f, 620f + (float)rng.NextDouble() * 300f), 120f + (float)rng.NextDouble() * 120f,
                    60f + (float)rng.NextDouble() * 200f, 3.2f + (float)rng.NextDouble() * 2.2f));
            }
            loop.Stop();
            FadeMusic(3.5f);
            var chord = SoundSynth.WarmChord(SampleRate);
            clips.Add(chord);
            var birds = new[] { SoundSynth.Bird(1, SampleRate), SoundSynth.Bird(4, SampleRate) };
            clips.AddRange(birds);
            bool chordPlayed = false, bird1 = false, bird2 = false;
            float dur = config.petalSeconds, whiteAt = dur - 2.8f;
            SetLetterbox(true);
            yield return Hold(dur, t =>
            {
                if (!chordPlayed && t > 0.6f) { chordPlayed = true; shot.PlayOneShot(chord, Volume(0.6f)); }
                if (!bird1 && t > whiteAt + 0.6f) { bird1 = true; shot.PlayOneShot(birds[0], Volume(0.35f)); }
                if (!bird2 && t > whiteAt + 1.6f) { bird2 = true; shot.PlayOneShot(birds[1], Volume(0.3f)); }
                float x = -620f + 230f * t + 70f * Mathf.Sin(t * 1.6f), y = 560f - 150f * t + 25f * Mathf.Sin(t * 2.3f);
                float a = Mathf.Clamp01(t / 1.2f);
                petal.rectTransform.anchoredPosition = petalGlow.rectTransform.anchoredPosition = new Vector2(x, y);
                petal.rectTransform.localRotation = Quaternion.Euler(0f, 0f, t * 70f);
                petal.rectTransform.localScale = new Vector3(Mathf.Cos(t * 2.1f) * 0.4f + 0.8f, 1f, 1f);
                petal.color = new Color(config.petalColor.r, config.petalColor.g, config.petalColor.b, a);
                // the petal's glow swells into the white: light breaking through rather than a grey fade
                float burst = Smooth(Mathf.Clamp01((t - whiteAt + 1.4f) / 2.2f));
                float gs = Mathf.Lerp(150f, 5200f, burst * burst);
                petalGlow.rectTransform.sizeDelta = new Vector2(gs, gs);
                var gc = Color.Lerp(config.petalColor, new Color(1f, 0.97f, 0.95f), burst);
                petalGlow.color = new Color(gc.r, gc.g, gc.b, Mathf.Lerp(0.35f * a, 1f, burst));
                foreach (var m in more)
                {
                    float lt = t - m.delay;
                    if (lt < 0f) continue;
                    m.img.rectTransform.anchoredPosition = m.start + new Vector2(90f * lt + 40f * Mathf.Sin(lt * 1.8f + m.spin), -m.speed * lt);
                    m.img.rectTransform.localRotation = Quaternion.Euler(0f, 0f, lt * m.spin);
                    m.img.color = new Color(config.petalColor.r, config.petalColor.g, config.petalColor.b, Mathf.Clamp01(lt / 0.8f));
                }
                fade.color = new Color(1f, 0.97f, 0.95f, Smooth(Mathf.Clamp01((t - whiteAt - 0.6f) / 1.8f)));
                Captions(t, ("prologue.petal.1", 1.6f, whiteAt));
            }, fadeIn: true, fadeOut: false);
        }

        // ------------------------------------------------------------------ helpers

        /// <summary>Run <paramref name="tick"/> every frame for <paramref name="seconds"/> (unscaled), with black fades at both ends.</summary>
        IEnumerator Hold(float seconds, Action<float> tick, bool fadeIn = true, bool fadeOut = true)
        {
            float f = config.panelFade;
            for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
            {
                if (skipRequested) break;
                PanelTime = t;
                tick(t);
                if (Panel > 0 && Panel < 5)
                {
                    float a = 0f;
                    if (fadeIn && t < f) a = 1f - t / f;
                    if (fadeOut && t > seconds - f) a = Mathf.Max(a, (t - (seconds - f)) / f);
                    fade.color = new Color(0f, 0f, 0f, a);
                }
                yield return null;
            }
            if (Panel > 0 && Panel < 5) { fade.color = Color.black; ClearPanel(); }
        }

        void Captions(float t, params (string key, float start, float end)[] lines)
        {
            foreach (var l in lines)
                if (t >= l.start && t <= l.end)
                {
                    float a = Mathf.Clamp01((t - l.start) / 0.5f) * Mathf.Clamp01((l.end - t) / 0.5f);
                    SetCaption(l.key, a);
                    return;
                }
            SetCaption(null, 0f);
        }

        string captionKey;

        /// <summary>Caption text: the current language, and (config.bilingualCaptions) the other language underneath in a smaller size.</summary>
        string Bilingual(string key)
        {
            string main = Loc.Get(key);
            string other = config.bilingualCaptions ? Loc.OtherLanguage(key) : "";
            return other.Length > 0 && other != main ? $"{main}\n<size={config.secondaryCaptionFontSize}>{other}</size>" : main;
        }

        void SetCaption(string key, float alpha)
        {
            if (key != captionKey) { captionKey = key; caption.text = key != null ? Bilingual(key) : ""; if (key != null) Narrate(key); }
            var c = config.captionColor;
            caption.color = new Color(c.r, c.g, c.b, c.a * alpha);
        }

        static float Smooth(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }

        float Volume(float v) => v * config.volume * GameSettings.MasterVolume * GameSettings.EffectsVolume;

        void PlayOnce(AudioClip clip, float v) { clips.Add(clip); shot.PlayOneShot(clip, Volume(v)); }

        void PlayLoop(AudioClip clip, float v)
        {
            clips.Add(clip);
            loop.clip = clip;
            loop.volume = Volume(v);
            loop.Play();
        }

        void FadeLoop() => loop.Stop();

        void StartMusic()
        {
            if (config.music == null || music == null) return;
            music.clip = config.music;
            musicLevel = config.musicVolume;
            musicFadeFrom = -1f;
            music.volume = MusicVolume(musicLevel);
            music.Play();
        }

        void FadeMusic(float seconds)
        {
            if (music == null || !music.isPlaying || musicFadeFrom >= 0f) return;
            musicFadeFrom = musicLevel;
            musicFadeTime = 0f;
            musicFadeLen = seconds;
        }

        void Narrate(string key)
        {
            if (voice == null || config.narration == null) return;
            bool en = Loc.CurrentLanguage.StartsWith("en");
            foreach (var line in config.narration)
                if (line.captionKey == key)
                {
                    var clip = en && line.en != null ? line.en : line.zh;
                    if (clip == null) return;
                    voice.Stop();
                    voice.clip = clip;
                    voice.volume = config.narrationVolume * GameSettings.MasterVolume;
                    voice.Play();
                    return;
                }
        }

        float MusicVolume(float v) => v * GameSettings.MasterVolume * GameSettings.MusicVolume;

        void LateUpdate()
        {
            if (music == null || !music.isPlaying) return;
            if (musicFadeFrom >= 0f)
            {
                musicFadeTime += Time.unscaledDeltaTime;
                musicLevel = musicFadeFrom * (1f - Mathf.Clamp01(musicFadeTime / musicFadeLen));
                if (musicFadeTime >= musicFadeLen) { music.Stop(); return; }
            }
            float duck = voice != null && voice.isPlaying ? config.musicDuck : 1f;
            music.volume = Mathf.MoveTowards(music.volume, MusicVolume(musicLevel * duck), Time.unscaledDeltaTime * 0.8f);
        }

        RawImage Layer(Texture2D tex, RectTransform parent)
        {
            var img = new GameObject(tex != null ? tex.name : "Layer", typeof(RectTransform)).AddComponent<RawImage>();
            img.rectTransform.SetParent(parent, false);
            img.texture = tex;
            img.raycastTarget = false;
            Vector2 size = tex != null ? new Vector2(tex.width, tex.height) : config.layerSize;
            UiBuild.Place(img.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, size);
            return img;
        }

        RawImage Sprite(Texture2D tex, Transform parent, Vector2 size, Vector2 pos, Vector2 pivot)
        {
            var img = new GameObject(tex != null ? tex.name : "Sprite", typeof(RectTransform)).AddComponent<RawImage>();
            var rt = img.rectTransform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            img.texture = tex;
            img.raycastTarget = false;
            return img;
        }

        static Image Image(Transform parent, Color color, Vector2 pos, Vector2 size)
        {
            var img = UiBuild.CreateImage("Rect", parent, color);
            UiBuild.Place(img.rectTransform, new Vector2(0.5f, 0.5f), pos, size);
            return img;
        }

        /// <summary>Place <paramref name="rt"/> at a rectangle given in its parent's texture pixels (origin top-left, y down).</summary>
        static void At(RectTransform rt, RectTransform parent, float x, float y, float w, float h)
        {
            Vector2 ps = parent.sizeDelta;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(x + w * 0.5f - ps.x * 0.5f, ps.y * 0.5f - (y + h * 0.5f));
            rt.sizeDelta = new Vector2(w, h);
        }

        void ClearPanel()
        {
            if (panel == null) return;
            for (int i = panel.childCount - 1; i >= 0; i--) Destroy(panel.GetChild(i).gameObject);
            SetCaption(null, 0f);
        }

        Image barTop, barBottom;

        void SetLetterbox(bool on) { if (barTop != null) { barTop.enabled = on; barBottom.enabled = on; } }

        void Build()
        {
            font = UiFont.Create(style != null ? style.fontNames : new[] { "PingFang SC", "Microsoft YaHei", "Arial" }, 32, out ownsFont);
            canvasGo = new GameObject("PrologueCanvas", typeof(RectTransform));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 500;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(SW, SH);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Shrink;
            var root = (RectTransform)canvasGo.transform;

            backdrop = UiBuild.CreateImage("Black", root, Color.black);
            UiBuild.Stretch(backdrop.rectTransform);
            stage = UiBuild.CreateRect("Stage", root);
            UiBuild.Place(stage, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(SW, SH));
            panel = UiBuild.CreateRect("Panel", stage);
            UiBuild.Place(panel, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(SW, SH));
            stage.gameObject.AddComponent<RectMask2D>();

            float bar = SH * config.letterboxHeight;
            barTop = UiBuild.CreateImage("BarTop", root, config.letterbox);
            barTop.rectTransform.anchorMin = new Vector2(0f, 1f); barTop.rectTransform.anchorMax = Vector2.one;
            barTop.rectTransform.pivot = new Vector2(0.5f, 1f); barTop.rectTransform.sizeDelta = new Vector2(0f, bar); barTop.rectTransform.anchoredPosition = Vector2.zero;
            barBottom = UiBuild.CreateImage("BarBottom", root, config.letterbox);
            barBottom.rectTransform.anchorMin = Vector2.zero; barBottom.rectTransform.anchorMax = new Vector2(1f, 0f);
            barBottom.rectTransform.pivot = new Vector2(0.5f, 0f); barBottom.rectTransform.sizeDelta = new Vector2(0f, bar); barBottom.rectTransform.anchoredPosition = Vector2.zero;

            fade = UiBuild.CreateImage("Fade", root, Color.black);
            UiBuild.Stretch(fade.rectTransform);

            caption = UiBuild.CreateText("Caption", root, font, config.captionFontSize, Color.clear, TextAnchor.MiddleCenter, null);
            UiBuild.Place(caption.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, -SH * 0.5f + bar * 0.5f), new Vector2(1700f, config.captionFontSize + config.secondaryCaptionFontSize + 40f));
            caption.supportRichText = true;
            caption.lineSpacing = 1.1f;

            var skip = UiBuild.CreateRect("Skip", root);
            UiBuild.Place(skip, new Vector2(1f, 0f), new Vector2(-40f, 26f), new Vector2(420f, 40f));
            skipHint = UiBuild.CreateText("Hint", skip, font, config.hintFontSize, new Color(1f, 1f, 1f, 0.45f), TextAnchor.MiddleRight, null);
            UiBuild.Stretch(skipHint.rectTransform);
            skipHint.text = Loc.Get("prologue.skip");
            skipFill = UiBuild.CreateImage("Fill", skip, new Color(1f, 1f, 1f, 0.7f));
            UiBuild.Place(skipFill.rectTransform, new Vector2(1f, 0f), new Vector2(0f, -6f), new Vector2(200f, 3f));
            skipFill.type = UnityEngine.UI.Image.Type.Filled;
            skipFill.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
            skipFill.fillOrigin = 1;
            skipFill.fillAmount = 0f;
            skipFill.sprite = config.rounded;

            loop = canvasGo.AddComponent<AudioSource>();
            loop.loop = true; loop.playOnAwake = false; loop.spatialBlend = 0f; loop.ignoreListenerPause = true;
            shot = canvasGo.AddComponent<AudioSource>();
            shot.playOnAwake = false; shot.spatialBlend = 0f; shot.ignoreListenerPause = true;
            music = canvasGo.AddComponent<AudioSource>();
            music.loop = false; music.playOnAwake = false; music.spatialBlend = 0f; music.ignoreListenerPause = true;
            voice = canvasGo.AddComponent<AudioSource>();
            voice.loop = false; voice.playOnAwake = false; voice.spatialBlend = 0f; voice.ignoreListenerPause = true;
        }

        void Cleanup()
        {
            if (canvasGo != null) Destroy(canvasGo);
            canvasGo = null;
            foreach (var c in clips) if (c != null) Destroy(c);
            clips.Clear();
            if (ownsFont && font != null) Destroy(font);
            font = null;
        }

#if UNITY_EDITOR
        public void Configure(PrologueConfig settings, HudStyle hudStyle) { config = settings; style = hudStyle; }
#endif
    }
}
