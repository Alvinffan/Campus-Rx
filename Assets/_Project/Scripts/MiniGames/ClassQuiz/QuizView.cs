using CampusRx.UI;
using UnityEngine;
using UnityEngine.UI;

namespace CampusRx.MiniGames.ClassQuiz
{
    /// <summary>
    /// The quiz's screen-space UI: a framed blackboard with a title line, timer, body text, four options,
    /// feedback and a hint line. Built from code (like the HUD); <see cref="QuizController"/> fills in the text.
    /// </summary>
    public sealed class QuizView
    {
        readonly QuizConfig config;
        readonly Font font;
        readonly bool ownsFont;
        readonly GameObject root;

        public Text Title { get; }
        public Text Timer { get; }
        public Text Body { get; }
        public Text Feedback { get; }
        public Text Hint { get; }
        public Text[] Options { get; }

        readonly GameObject timerBar;
        readonly Image timerFill;

        public QuizView(Transform parent, QuizConfig config)
        {
            this.config = config;
            font = UiFont.Create(config.fontNames, config.fontBaseSize, out ownsFont);

            var canvasRect = UiBuild.CreateRect("QuizCanvas", parent);
            root = canvasRect.gameObject;
            var canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = config.sortingOrder;
            var scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = config.referenceResolution;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = config.matchWidthOrHeight;
            // No GraphicRaycaster: the quiz is keyboard / gamepad only.

            UiBuild.Stretch(UiBuild.CreateImage("Backdrop", canvasRect, config.backdropColor).rectTransform);

            var center = new Vector2(0.5f, 0.5f);
            var frame = UiBuild.CreateImage("Frame", canvasRect, config.frameColor).rectTransform;
            UiBuild.Place(frame, center, Vector2.zero, config.boardSize + Vector2.one * (2f * config.frameThickness));
            var board = UiBuild.CreateImage("Board", canvasRect, config.boardColor).rectTransform;
            UiBuild.Place(board, center, Vector2.zero, config.boardSize);

            float innerWidth = config.boardSize.x - 2f * config.padding;
            var topLeft = new Vector2(0f, 1f);
            var topRight = new Vector2(1f, 1f);

            Title = Line("Title", board, config.titleFontSize, config.accentColor, TextAnchor.UpperLeft);
            UiBuild.Place(Title.rectTransform, topLeft, new Vector2(config.padding, -config.titleTop), new Vector2(innerWidth, config.titleFontSize * config.lineHeight));

            Timer = Line("Timer", board, config.timerFontSize, config.chalkColor, TextAnchor.UpperRight);
            UiBuild.Place(Timer.rectTransform, topRight, new Vector2(-config.padding, -config.titleTop), new Vector2(innerWidth * 0.3f, config.timerFontSize * config.lineHeight));

            var barBack = UiBuild.CreateImage("TimerBar", board, config.timerBackColor);
            UiBuild.Place(barBack.rectTransform, topLeft, new Vector2(config.padding, -(config.titleTop + config.timerBarGap)), new Vector2(innerWidth, config.timerBarHeight));
            timerBar = barBack.gameObject;
            timerFill = UiBuild.CreateImage("Fill", barBack.rectTransform, config.timerColor);
            var fillRect = timerFill.rectTransform;
            UiBuild.Stretch(fillRect);
            fillRect.anchorMax = new Vector2(1f, 1f);

            Body = Block("Body", board, config.bodyFontSize, config.chalkColor, TextAnchor.UpperLeft);
            UiBuild.Place(Body.rectTransform, topLeft, new Vector2(config.padding, -config.bodyTop), new Vector2(innerWidth, config.bodyHeight));

            Options = new Text[QuizQuestion.OptionCount];
            for (int i = 0; i < Options.Length; i++)
            {
                var option = Block("Option" + (i + 1), board, config.optionFontSize, config.chalkColor, TextAnchor.MiddleLeft);
                UiBuild.Place(option.rectTransform, topLeft,
                    new Vector2(config.padding, -(config.optionsTop + i * config.optionSpacing)),
                    new Vector2(innerWidth, config.optionSpacing));
                Options[i] = option;
            }

            Feedback = Block("Feedback", board, config.feedbackFontSize, config.chalkColor, TextAnchor.UpperLeft);
            UiBuild.Place(Feedback.rectTransform, topLeft, new Vector2(config.padding, -config.feedbackTop), new Vector2(innerWidth, config.feedbackHeight));

            Hint = Line("Hint", board, config.hintFontSize, config.hintColor, TextAnchor.LowerCenter);
            UiBuild.Place(Hint.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, config.hintBottom), new Vector2(innerWidth, config.hintFontSize * config.lineHeight));

            SetVisible(false);
        }

        public void SetVisible(bool visible)
        {
            if (root != null) // may already be gone while the scene unloads
                root.SetActive(visible);
        }

        public void ShowTimer(bool visible)
        {
            Timer.gameObject.SetActive(visible);
            timerBar.SetActive(visible);
        }

        /// <summary>Remaining fraction 0..1 of the question timer. No allocation.</summary>
        public void SetTimerFraction(float fraction, bool warning)
        {
            timerFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(fraction), 1f);
            timerFill.color = warning ? config.timerWarningColor : config.timerColor;
            Timer.color = warning ? config.timerWarningColor : config.chalkColor;
        }

        public void ShowOptions(bool visible)
        {
            foreach (var option in Options)
                option.gameObject.SetActive(visible);
        }

        public void Destroy()
        {
            if (ownsFont && font != null)
                Object.Destroy(font);
            if (root != null)
                Object.Destroy(root);
        }

        Text Line(string name, Transform parent, int size, Color color, TextAnchor anchor) =>
            UiBuild.CreateText(name, parent, font, size, color, anchor, null);

        /// <summary>Multi-line text that wraps inside its rect.</summary>
        Text Block(string name, Transform parent, int size, Color color, TextAnchor anchor)
        {
            var text = Line(name, parent, size, color, anchor);
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.lineSpacing = config.wrappedLineSpacing;
            return text;
        }
    }
}
