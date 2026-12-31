using CampusRx.Core;
using CampusRx.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace CampusRx.Events
{
    /// <summary>
    /// 寒假 / 暑假 story cards (built in code): a full-screen coloured page with a big watermark character, a title,
    /// the text and up to 4 choices (↑↓ / 1–4 / Enter, d-pad / A); after a choice the result replaces the choices and
    /// Enter continues.
    /// </summary>
    public sealed class HomeBreakView : MonoBehaviour
    {
        [SerializeField] string[] fontNames = { "PingFang SC", "Hiragino Sans GB", "Microsoft YaHei", "Noto Sans CJK SC", "Arial Unicode MS", "Arial" };
        [SerializeField, Min(8)] int fontSize = 40;
        [SerializeField] int sortingOrder = 400;
        [SerializeField] Color winterBack = new Color(0.50f, 0.07f, 0.07f, 1f);
        [SerializeField] Color winterText = new Color(1f, 0.86f, 0.52f);
        [SerializeField] Color summerBack = new Color(0.07f, 0.30f, 0.36f, 1f);
        [SerializeField] Color summerText = new Color(0.98f, 0.95f, 0.84f);

        GameObject root;
        Text glyph, header, title, body, result, hint;
        Text[] optionTexts;
        Font font;
        bool ownsFont;
        Color textColor;
        string[] options;
        int selected;
        bool showingResult;
        System.Action<int> onChoose;
        System.Action onContinue;
        float inputBlockUntil;

        public bool IsShowing => root != null;
        public bool ShowingResult => root != null && showingResult;
        public int OptionCount => options != null ? options.Length : 0;

        public void Open(bool winter) =>
            Open(winter ? winterBack : summerBack, winter ? winterText : summerText, winter ? "home.glyph.winter" : "home.glyph.summer", winter);

        /// <summary>Open with any colours (考研 / 求职 cards too); <paramref name="doufang"/> draws the 福 diamond.</summary>
        public void Open(Color backColor, Color fontColor, string glyphKey, bool doufang)
        {
            Close();
            bool winter = doufang;
            textColor = fontColor;
            font = UiFont.Create(fontNames, fontSize, out ownsFont);
            var canvasRect = UiBuild.CreateRect("HomeBreakCanvas", transform);
            root = canvasRect.gameObject;
            var canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;
            var scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            UiBuild.Stretch(UiBuild.CreateImage("Back", canvasRect, backColor).rectTransform);

            // A thin inner frame.
            var frame = UiBuild.CreateImage("Frame", canvasRect, new Color(textColor.r, textColor.g, textColor.b, 0.35f));
            UiBuild.Place(frame.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1800f, 960f));
            var inner = UiBuild.CreateImage("Inner", canvasRect, backColor);
            UiBuild.Place(inner.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1792f, 952f));

            var glyphPos = new Vector2(-420f, 0f);
            if (winter)
            {
                // 斗方: a gold-edged red diamond like the 福 pasted on doors at New Year.
                var edge = UiBuild.CreateImage("DoufangEdge", canvasRect, textColor);
                UiBuild.Place(edge.rectTransform, new Vector2(1f, 0.5f), glyphPos, new Vector2(400f, 400f));
                edge.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                edge.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
                var paper = UiBuild.CreateImage("DoufangPaper", canvasRect, new Color(0.78f, 0.10f, 0.09f, 1f));
                UiBuild.Place(paper.rectTransform, new Vector2(1f, 0.5f), glyphPos, new Vector2(384f, 384f));
                paper.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                paper.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
                var line = UiBuild.CreateImage("DoufangLine", canvasRect, new Color(textColor.r, textColor.g, textColor.b, 0.6f));
                UiBuild.Place(line.rectTransform, new Vector2(1f, 0.5f), glyphPos, new Vector2(350f, 350f));
                line.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                line.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
                var inner2 = UiBuild.CreateImage("DoufangInner", canvasRect, new Color(0.78f, 0.10f, 0.09f, 1f));
                UiBuild.Place(inner2.rectTransform, new Vector2(1f, 0.5f), glyphPos, new Vector2(344f, 344f));
                inner2.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                inner2.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            }
            glyph = MakeText("Glyph", winter ? 300 : 520, winter ? textColor : new Color(textColor.r, textColor.g, textColor.b, 0.08f), TextAnchor.MiddleCenter);
            UiBuild.Place(glyph.rectTransform, new Vector2(1f, 0.5f), glyphPos, new Vector2(700f, 700f));
            glyph.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            glyph.text = Loc.Get(glyphKey);
            glyph.horizontalOverflow = HorizontalWrapMode.Overflow; // English glyphs ("CET", "Zzz") stay on one line
            if (glyph.text.Length > 1) glyph.fontSize = Mathf.RoundToInt(glyph.fontSize * 1.7f / glyph.text.Length);

            header = MakeText("Header", Mathf.RoundToInt(fontSize * 0.75f), new Color(textColor.r, textColor.g, textColor.b, 0.7f), TextAnchor.UpperLeft);
            UiBuild.Place(header.rectTransform, new Vector2(0f, 1f), new Vector2(200f, -110f), new Vector2(1200f, 40f));
            title = MakeText("Title", Mathf.RoundToInt(fontSize * 1.6f), textColor, TextAnchor.UpperLeft);
            UiBuild.Place(title.rectTransform, new Vector2(0f, 1f), new Vector2(200f, -165f), new Vector2(1100f, 90f));
            Shrink(title, 0.6f);
            body = MakeText("Body", fontSize, textColor, TextAnchor.UpperLeft);
            body.lineSpacing = 1.3f;
            UiBuild.Place(body.rectTransform, new Vector2(0f, 1f), new Vector2(200f, -280f), new Vector2(1020f, 330f));
            Shrink(body, 0.7f);

            optionTexts = new Text[4];
            for (int i = 0; i < optionTexts.Length; i++)
            {
                optionTexts[i] = MakeText("Option" + i, fontSize, textColor, TextAnchor.MiddleLeft);
                UiBuild.Place(optionTexts[i].rectTransform, new Vector2(0f, 1f), new Vector2(200f, -630f - i * 72f), new Vector2(1020f, 66f));
                Shrink(optionTexts[i], 0.65f);
            }
            result = MakeText("Result", fontSize, textColor, TextAnchor.UpperLeft);
            result.lineSpacing = 1.3f;
            UiBuild.Place(result.rectTransform, new Vector2(0f, 1f), new Vector2(200f, -630f), new Vector2(1020f, 260f));
            Shrink(result, 0.7f);

            hint = MakeText("Hint", Mathf.RoundToInt(fontSize * 0.75f), new Color(textColor.r, textColor.g, textColor.b, 0.6f), TextAnchor.LowerRight);
            UiBuild.Place(hint.rectTransform, new Vector2(1f, 0f), new Vector2(-150f, 80f), new Vector2(900f, 50f));
        }

        /// <summary>Long (usually English) text shrinks to fit its box instead of running into the next one.</summary>
        static void Shrink(Text t, float minScale)
        {
            t.verticalOverflow = VerticalWrapMode.Truncate;
            t.resizeTextForBestFit = true;
            t.resizeTextMaxSize = t.fontSize;
            t.resizeTextMinSize = Mathf.Max(8, Mathf.RoundToInt(t.fontSize * minScale));
        }

        Text MakeText(string name, int size, Color color, TextAnchor anchor)
        {
            var t = UiBuild.CreateText(name, root.transform, font, size, color, anchor, null);
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }

        /// <summary>Show a card; <paramref name="choose"/> gets the picked option index.</summary>
        public void ShowCard(string headerText, string titleText, string bodyText, string[] optionLabels, System.Action<int> choose)
        {
            if (root == null) return;
            header.text = headerText;
            title.text = titleText;
            body.text = bodyText;
            options = optionLabels ?? new string[0];
            selected = 0;
            showingResult = false;
            onChoose = choose;
            onContinue = null;
            result.text = "";
            hint.text = Loc.Get(options.Length > 1 ? "home.hint_choose" : "home.hint_continue");
            CampusRx.Audio.EventSfx.Play(CampusRx.Audio.EventSfx.Kind.Page, 0.25f);
            inputBlockUntil = Time.unscaledTime + 0.35f;
            Refresh();
        }

        /// <summary>Replace the choices with the result text; Enter continues.</summary>
        public void ShowResult(string text, System.Action next)
        {
            if (root == null) return;
            showingResult = true;
            options = new string[0];
            result.text = text;
            onContinue = next;
            hint.text = Loc.Get("home.hint_continue");
            inputBlockUntil = Time.unscaledTime + 0.35f;
            Refresh();
        }

        void Refresh()
        {
            for (int i = 0; i < optionTexts.Length; i++)
            {
                bool on = !showingResult && i < options.Length;
                optionTexts[i].gameObject.SetActive(on);
                if (!on) continue;
                bool sel = i == selected;
                optionTexts[i].text = (sel ? "▶ " : "　 ") + (options.Length > 1 ? (i + 1) + ". " : "") + options[i];
                optionTexts[i].color = sel ? textColor : new Color(textColor.r, textColor.g, textColor.b, 0.6f);
            }
            result.gameObject.SetActive(showingResult);
        }

        void Update()
        {
            if (root == null || Time.unscaledTime < inputBlockUntil) return;
            var kb = Keyboard.current;
            var pad = Gamepad.current;
            if (showingResult)
            {
                if (Confirm(kb, pad)) Continue();
                return;
            }
            if (options.Length == 0) return;
            int move = 0;
            if (kb != null && (kb.upArrowKey.wasPressedThisFrame || kb.wKey.wasPressedThisFrame)) move = -1;
            if (kb != null && (kb.downArrowKey.wasPressedThisFrame || kb.sKey.wasPressedThisFrame)) move = 1;
            if (pad != null && pad.dpad.up.wasPressedThisFrame) move = -1;
            if (pad != null && pad.dpad.down.wasPressedThisFrame) move = 1;
            if (move != 0) { selected = (selected + move + options.Length) % options.Length; Refresh(); }
            if (kb != null)
                for (int i = 0; i < options.Length && i < 4; i++)
                    if (kb[(Key)((int)Key.Digit1 + i)].wasPressedThisFrame) { Choose(i); return; }
            if (Confirm(kb, pad)) Choose(selected);
        }

        static bool Confirm(Keyboard kb, Gamepad pad) =>
            (kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame))
            || (pad != null && pad.buttonSouth.wasPressedThisFrame);

        void Choose(int i)
        {
            var cb = onChoose;
            onChoose = null;
            cb?.Invoke(Mathf.Clamp(i, 0, Mathf.Max(0, options.Length - 1)));
        }

        void Continue()
        {
            var cb = onContinue;
            onContinue = null;
            cb?.Invoke();
        }

        /// <summary>Tests: pick an option / press Enter on the result.</summary>
        public void DebugChoose(int i) { if (root != null && !showingResult && options.Length > 0) Choose(i); }
        public void DebugContinue() { if (root != null && showingResult) Continue(); }

        public void Close()
        {
            if (root != null) Destroy(root);
            root = null;
            if (ownsFont && font != null) Destroy(font);
            font = null;
            onChoose = null;
            onContinue = null;
        }

        void OnDestroy() => Close();
    }
}
