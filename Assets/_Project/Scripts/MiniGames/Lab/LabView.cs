using CampusRx.UI;
using UnityEngine;
using UnityEngine.UI;

namespace CampusRx.MiniGames.Lab
{
    /// <summary>
    /// Screen-space UI of the lab mini-game: a white bench card with title, prompt, a horizontal gauge with the
    /// target band, a vessel swatch (colour cue), the reading, three options, feedback and a hint line.
    /// </summary>
    public sealed class LabView
    {
        readonly LabConfig config;
        readonly Font font;
        readonly bool ownsFont;
        readonly GameObject root;
        readonly GameObject gaugeRoot;
        readonly RectTransform gaugeFill;
        readonly RectTransform targetBand;
        readonly Image vessel;
        readonly RectTransform vesselLiquid;
        readonly Image vesselLiquidImage;

        public Text Title { get; }
        public Text Body { get; }
        public Text Reading { get; }
        public Text Feedback { get; }
        public Text Hint { get; }
        public Text[] Options { get; }

        public LabView(Transform parent, LabConfig config)
        {
            this.config = config;
            font = UiFont.Create(config.fontNames, config.fontBaseSize, out ownsFont);

            var canvasRect = UiBuild.CreateRect("LabCanvas", parent);
            root = canvasRect.gameObject;
            var canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = config.sortingOrder;
            var scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = config.referenceResolution;
            scaler.matchWidthOrHeight = config.matchWidthOrHeight;

            UiBuild.Stretch(UiBuild.CreateImage("Backdrop", canvasRect, config.backdropColor).rectTransform);
            var center = new Vector2(0.5f, 0.5f);
            UiBuild.Place(UiBuild.CreateImage("Frame", canvasRect, config.frameColor).rectTransform, center, Vector2.zero,
                config.boardSize + Vector2.one * (2f * config.frameThickness));
            var board = UiBuild.CreateImage("Board", canvasRect, config.boardColor).rectTransform;
            UiBuild.Place(board, center, Vector2.zero, config.boardSize);

            float inner = config.boardSize.x - 2f * config.padding;
            var topLeft = new Vector2(0f, 1f);
            var top = new Vector2(0.5f, 1f);

            Title = Text("Title", board, config.titleFontSize, config.accentColor, TextAnchor.UpperLeft);
            UiBuild.Place(Title.rectTransform, topLeft, new Vector2(config.padding, -40f), new Vector2(inner, 50f));
            Body = Text("Body", board, config.bodyFontSize, config.textColor, TextAnchor.UpperLeft);
            Wrap(Body);
            UiBuild.Place(Body.rectTransform, topLeft, new Vector2(config.padding, -110f), new Vector2(inner, 170f));

            // Gauge + vessel + reading.
            gaugeRoot = UiBuild.CreateRect("Measure", board).gameObject;
            var gr = (RectTransform)gaugeRoot.transform;
            UiBuild.Stretch(gr);
            float vesselW = config.vesselSize.x;
            float gaugeX = config.padding + vesselW + 50f;
            var gaugeBack = UiBuild.CreateImage("Gauge", gr, config.gaugeBackColor).rectTransform;
            UiBuild.Place(gaugeBack, topLeft, new Vector2(gaugeX, -config.gaugeTop), config.gaugeSize);
            targetBand = UiBuild.CreateImage("Target", gaugeBack, config.targetBandColor).rectTransform;
            targetBand.anchorMin = new Vector2(0f, 0f);
            targetBand.anchorMax = new Vector2(0f, 1f);
            targetBand.offsetMin = targetBand.offsetMax = Vector2.zero;
            gaugeFill = UiBuild.CreateImage("Fill", gaugeBack, config.gaugeFillColor).rectTransform;
            gaugeFill.anchorMin = Vector2.zero;
            gaugeFill.anchorMax = new Vector2(0f, 1f);
            gaugeFill.offsetMin = gaugeFill.offsetMax = Vector2.zero;
            gaugeFill.offsetMin = new Vector2(0f, 10f);
            gaugeFill.offsetMax = new Vector2(0f, -10f);

            vessel = UiBuild.CreateImage("Vessel", gr, config.vesselColor);
            UiBuild.Place(vessel.rectTransform, topLeft, new Vector2(config.padding, -(config.gaugeTop - 70f)), config.vesselSize);
            vesselLiquidImage = UiBuild.CreateImage("Liquid", vessel.rectTransform, config.gaugeFillColor);
            vesselLiquid = vesselLiquidImage.rectTransform;
            vesselLiquid.anchorMin = Vector2.zero;
            vesselLiquid.anchorMax = new Vector2(1f, 0f);
            vesselLiquid.offsetMin = new Vector2(8f, 8f);
            vesselLiquid.offsetMax = new Vector2(-8f, 8f);

            Reading = Text("Reading", gr, config.readingFontSize, config.textColor, TextAnchor.MiddleLeft);
            UiBuild.Place(Reading.rectTransform, topLeft, new Vector2(gaugeX, -(config.gaugeTop + config.gaugeSize.y + 20f)), new Vector2(config.gaugeSize.x, 90f));

            Options = new Text[3];
            for (int i = 0; i < Options.Length; i++)
            {
                Options[i] = Text("Option" + (i + 1), board, config.optionFontSize, config.textColor, TextAnchor.MiddleLeft);
                Wrap(Options[i]);
                UiBuild.Place(Options[i].rectTransform, topLeft, new Vector2(config.padding, -(config.optionsTop + i * config.optionSpacing)), new Vector2(inner, config.optionSpacing));
            }

            Feedback = Text("Feedback", board, config.feedbackFontSize, config.textColor, TextAnchor.UpperLeft);
            Wrap(Feedback);
            UiBuild.Place(Feedback.rectTransform, topLeft, new Vector2(config.padding, -config.feedbackTop), new Vector2(inner, 160f));
            Hint = Text("Hint", board, config.hintFontSize, config.hintColor, TextAnchor.LowerCenter);
            UiBuild.Place(Hint.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 30f), new Vector2(inner, 40f));

            SetVisible(false);
        }

        public void SetVisible(bool visible)
        {
            if (root != null)
                root.SetActive(visible);
        }

        public void ShowMeasure(bool visible) => gaugeRoot.SetActive(visible);

        public void ShowOptions(bool visible)
        {
            foreach (var o in Options)
                o.gameObject.SetActive(visible);
        }

        /// <summary>Target band from <paramref name="lo"/> to <paramref name="hi"/> (fractions of full scale), or hidden.</summary>
        public void SetTarget(bool visible, float lo, float hi)
        {
            targetBand.gameObject.SetActive(visible);
            targetBand.anchorMin = new Vector2(Mathf.Clamp01(lo), 0f);
            targetBand.anchorMax = new Vector2(Mathf.Clamp01(hi), 1f);
        }

        /// <summary>Fill fraction 0..1 of the gauge and the vessel, and the liquid colour.</summary>
        public void SetLevel(float fraction, Color liquid)
        {
            fraction = Mathf.Clamp01(fraction);
            gaugeFill.anchorMax = new Vector2(fraction, 1f);
            float h = config.vesselSize.y - 16f;
            vesselLiquid.offsetMax = new Vector2(-8f, 8f + h * fraction);
            vesselLiquidImage.color = liquid;
        }

        public void Destroy()
        {
            if (ownsFont && font != null)
                Object.Destroy(font);
            if (root != null)
                Object.Destroy(root);
        }

        Text Text(string name, Transform parent, int size, Color color, TextAnchor anchor) =>
            UiBuild.CreateText(name, parent, font, size, color, anchor, null);

        static void Wrap(Text t)
        {
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.lineSpacing = 1.1f;
        }
    }
}
