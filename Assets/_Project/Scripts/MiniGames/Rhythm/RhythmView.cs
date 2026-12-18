using CampusRx.UI;
using UnityEngine;
using UnityEngine.UI;

namespace CampusRx.MiniGames.Rhythm
{
    /// <summary>
    /// UI of the rhythm game: a vertical note highway (1 or 4 lanes) with a judge line and key labels, pooled note
    /// sprites (with a character on them when dubbing), score / combo / judgement texts, the script subtitle,
    /// and a centre panel for the intro and the results.
    /// </summary>
    public sealed class RhythmView
    {
        public const int PoolSize = 64;

        readonly RhythmConfig config;
        readonly Font font;
        readonly bool ownsFont;
        readonly GameObject root;
        readonly RectTransform highway;
        readonly Image[] lanes = new Image[RhythmChart.BandLanes];
        readonly Text[] keyLabels = new Text[RhythmChart.BandLanes];
        readonly Image[] notes = new Image[PoolSize];
        readonly Text[] noteTexts = new Text[PoolSize];
        readonly GameObject panel;
        int laneCount = RhythmChart.BandLanes;
        bool dub;

        public Text Title { get; }
        public Text Score { get; }
        public Text Combo { get; }
        public Text Judgement { get; }
        public Text Speaker { get; }
        public Text Subtitle { get; }
        public Text PanelText { get; }
        public Text Hint { get; }

        public RhythmView(Transform parent, RhythmConfig config)
        {
            this.config = config;
            font = UiFont.Create(config.fontNames, config.fontBaseSize, out ownsFont);
            var canvasRect = UiBuild.CreateRect("RhythmCanvas", parent);
            root = canvasRect.gameObject;
            var canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = config.sortingOrder;
            var scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = config.referenceResolution;
            scaler.matchWidthOrHeight = config.matchWidthOrHeight;
            UiBuild.Stretch(UiBuild.CreateImage("Backdrop", canvasRect, config.backdropColor).rectTransform);

            var bottom = new Vector2(0.5f, 0f);
            highway = UiBuild.CreateRect("Highway", canvasRect);
            UiBuild.Place(highway, bottom, new Vector2(0f, 60f), new Vector2(config.laneWidth * RhythmChart.BandLanes, config.highwayHeight));
            for (int i = 0; i < lanes.Length; i++)
            {
                lanes[i] = UiBuild.CreateImage("Lane" + i, highway, config.laneColor);
                keyLabels[i] = UiBuild.CreateText("Key" + i, highway, font, 30, config.textColor, TextAnchor.MiddleCenter, null);
            }
            var judge = UiBuild.CreateImage("JudgeLine", highway, config.judgeLineColor).rectTransform;
            judge.anchorMin = new Vector2(0f, 0f);
            judge.anchorMax = new Vector2(1f, 0f);
            judge.pivot = new Vector2(0.5f, 0.5f);
            judge.anchoredPosition = new Vector2(0f, config.judgeLineY);
            judge.sizeDelta = new Vector2(16f, 6f);

            for (int i = 0; i < PoolSize; i++)
            {
                notes[i] = UiBuild.CreateImage("Note" + i, highway, Color.white);
                var rt = notes[i].rectTransform;
                rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
                noteTexts[i] = UiBuild.CreateText("Text", rt, font, 52, new Color(0.15f, 0.12f, 0.2f), TextAnchor.MiddleCenter, null);
                UiBuild.Stretch(noteTexts[i].rectTransform);
                notes[i].gameObject.SetActive(false);
            }

            // Song info to the right of the highway (the HUD keeps the screen corners).
            var mid = new Vector2(0.5f, 0.5f);
            Title = UiBuild.CreateText("Title", canvasRect, font, 34, config.textColor, TextAnchor.UpperLeft, null);
            UiBuild.Place(Title.rectTransform, mid, new Vector2(560f, 160f), new Vector2(560f, 50f));
            Score = UiBuild.CreateText("Score", canvasRect, font, 48, config.textColor, TextAnchor.UpperLeft, null);
            UiBuild.Place(Score.rectTransform, mid, new Vector2(560f, 95f), new Vector2(560f, 64f));
            Combo = UiBuild.CreateText("Combo", canvasRect, font, 40, config.perfectColor, TextAnchor.UpperLeft, null);
            UiBuild.Place(Combo.rectTransform, mid, new Vector2(560f, 25f), new Vector2(560f, 56f));

            Judgement = UiBuild.CreateText("Judgement", highway, font, 54, config.perfectColor, TextAnchor.MiddleCenter, null);
            UiBuild.Place(Judgement.rectTransform, bottom, new Vector2(0f, config.judgeLineY + 190f), new Vector2(600f, 80f));

            var top = new Vector2(0.5f, 1f);
            Speaker = UiBuild.CreateText("Speaker", canvasRect, font, 30, config.goodColor, TextAnchor.UpperCenter, null);
            UiBuild.Place(Speaker.rectTransform, top, new Vector2(0f, -40f), new Vector2(1200f, 44f));
            Subtitle = UiBuild.CreateText("Subtitle", canvasRect, font, 46, config.textColor, TextAnchor.UpperCenter, null);
            Subtitle.supportRichText = true;
            Subtitle.horizontalOverflow = HorizontalWrapMode.Wrap;
            UiBuild.Place(Subtitle.rectTransform, top, new Vector2(0f, -90f), new Vector2(1300f, 140f));

            var center = new Vector2(0.5f, 0.5f);
            var panelImage = UiBuild.CreateImage("Panel", canvasRect, new Color(0.06f, 0.05f, 0.12f, 0.94f));
            panel = panelImage.gameObject;
            UiBuild.Place(panelImage.rectTransform, center, Vector2.zero, new Vector2(1000f, 620f));
            PanelText = UiBuild.CreateText("PanelText", panelImage.rectTransform, font, 38, config.textColor, TextAnchor.MiddleCenter, null);
            PanelText.horizontalOverflow = HorizontalWrapMode.Wrap;
            PanelText.lineSpacing = 1.15f;
            PanelText.supportRichText = true;
            UiBuild.Place(PanelText.rectTransform, center, Vector2.zero, new Vector2(900f, 560f));

            Hint = UiBuild.CreateText("Hint", canvasRect, font, 24, config.unsungColor, TextAnchor.LowerRight, null);
            UiBuild.Place(Hint.rectTransform, new Vector2(1f, 0f), new Vector2(-50f, 30f), new Vector2(800f, 40f));

            SetVisible(false);
        }

        public void SetVisible(bool visible)
        {
            if (root != null)
                root.SetActive(visible);
        }

        public void ShowPanel(bool visible) => panel.SetActive(visible);

        /// <summary>Lay out <paramref name="count"/> lanes (1 for dubbing) with their key labels.</summary>
        public void SetupLanes(int count, bool dubMode, string[] labels)
        {
            laneCount = Mathf.Clamp(count, 1, lanes.Length);
            dub = dubMode;
            float width = dub ? config.dubNoteSize.x + 40f : config.laneWidth;
            highway.sizeDelta = new Vector2(width * laneCount, config.highwayHeight);
            for (int i = 0; i < lanes.Length; i++)
            {
                bool on = i < laneCount;
                lanes[i].gameObject.SetActive(on);
                keyLabels[i].gameObject.SetActive(on);
                if (!on)
                    continue;
                var rt = lanes[i].rectTransform;
                rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 0f);
                rt.anchoredPosition = new Vector2(i * width + 4f, 0f);
                rt.sizeDelta = new Vector2(width - 8f, config.highwayHeight);
                var kt = keyLabels[i].rectTransform;
                kt.anchorMin = kt.anchorMax = kt.pivot = new Vector2(0f, 0f);
                kt.anchoredPosition = new Vector2(i * width, config.judgeLineY - 70f);
                kt.sizeDelta = new Vector2(width, 50f);
                keyLabels[i].text = labels != null && i < labels.Length ? labels[i] : "";
            }
            HideAllNotes();
        }

        float LaneCenterX(int lane)
        {
            float width = highway.sizeDelta.x / laneCount;
            return (lane + 0.5f) * width - highway.sizeDelta.x * 0.5f;
        }

        /// <summary>Show pooled note <paramref name="slot"/> at <paramref name="along"/> (0 = judge line, 1 = top).</summary>
        public void ShowNote(int slot, int lane, float along, string text, Color color)
        {
            var img = notes[slot];
            if (!img.gameObject.activeSelf)
                img.gameObject.SetActive(true);
            var rt = img.rectTransform;
            rt.sizeDelta = dub ? config.dubNoteSize : config.noteSize;
            float y = config.judgeLineY + along * (config.highwayHeight - config.judgeLineY) - config.highwayHeight * 0.5f;
            rt.anchoredPosition = new Vector2(LaneCenterX(lane), y);
            img.color = color;
            if (noteTexts[slot].text != (text ?? ""))
                noteTexts[slot].text = text ?? "";
        }

        public void HideNote(int slot)
        {
            if (notes[slot].gameObject.activeSelf)
                notes[slot].gameObject.SetActive(false);
        }

        public void HideAllNotes()
        {
            for (int i = 0; i < PoolSize; i++)
                HideNote(i);
        }

        /// <summary>Lane highlight 0..1 (pressed keys light up and fade).</summary>
        public void SetLaneFlash(int lane, float amount) =>
            lanes[lane].color = Color.Lerp(config.laneColor, config.laneFlashColor, Mathf.Clamp01(amount));

        public void Destroy()
        {
            if (ownsFont && font != null)
                Object.Destroy(font);
            if (root != null)
                Object.Destroy(root);
        }
    }
}
