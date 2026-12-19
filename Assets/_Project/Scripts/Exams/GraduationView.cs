using CampusRx.Core;
using CampusRx.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace CampusRx.Exams
{
    /// <summary>毕业典礼: a full-screen roll of the four years (built in code), scrolling up; Enter skips to the end.</summary>
    public sealed class GraduationView : MonoBehaviour
    {
        [SerializeField] string[] fontNames = { "PingFang SC", "Hiragino Sans GB", "Microsoft YaHei", "Noto Sans CJK SC", "Arial Unicode MS", "Arial" };
        [SerializeField, Min(8)] int fontSize = 34;
        [SerializeField, Min(1f)] float scrollSpeed = 70f;
        [SerializeField] int sortingOrder = 400;
        [SerializeField] Color backColor = new Color(0.03f, 0.04f, 0.08f, 1f);
        [SerializeField] Color textColor = new Color(0.98f, 0.93f, 0.80f);

        GameObject root;
        RectTransform roll;
        Text body, hint;
        bool atEnd;
        Font font;
        bool ownsFont;
        float endY;
        System.Action done;

        public bool IsShowing => root != null;

        public void Show(string text, System.Action onDone)
        {
            Close();
            done = onDone;
            font = UiFont.Create(fontNames, fontSize, out ownsFont);
            var canvasRect = UiBuild.CreateRect("GraduationCanvas", transform);
            root = canvasRect.gameObject;
            var canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;
            var scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            UiBuild.Stretch(UiBuild.CreateImage("Back", canvasRect, backColor).rectTransform);
            body = UiBuild.CreateText("Roll", canvasRect, font, fontSize, textColor, TextAnchor.UpperCenter, null);
            body.horizontalOverflow = HorizontalWrapMode.Wrap;
            body.verticalOverflow = VerticalWrapMode.Overflow;
            body.lineSpacing = 1.35f;
            body.text = text;
            roll = body.rectTransform;
            hint = UiBuild.CreateText("Hint", canvasRect, font, Mathf.RoundToInt(fontSize * 0.6f), new Color(textColor.r, textColor.g, textColor.b, 0.55f), TextAnchor.LowerRight, null);
            UiBuild.Place(hint.rectTransform, new Vector2(1f, 0f), new Vector2(-40f, 24f), new Vector2(700f, 40f));
            hint.text = Loc.Get("grad.hint_skip");
            atEnd = false;
            UiBuild.Place(roll, new Vector2(0.5f, 1f), new Vector2(0f, -1080f), new Vector2(1500f, 10f));
            float height = body.preferredHeight;
            endY = height - 600f; // pivot = top edge: stops with the last line just above mid-screen
            roll.anchoredPosition = new Vector2(0f, -1080f);
        }

        void Update()
        {
            if (root == null) return;
            var p = roll.anchoredPosition;
            bool skip = EnterPressed();
            if (p.y < endY && !skip) { p.y = Mathf.Min(endY, p.y + scrollSpeed * Time.unscaledDeltaTime); roll.anchoredPosition = p; return; }
            if (skip && p.y < endY) { roll.anchoredPosition = new Vector2(0f, endY); }
            if ((p.y >= endY || skip) && !atEnd) { atEnd = true; hint.text = Loc.Get("grad.hint_continue"); }
            if (skip && p.y < endY) return;
            if (skip) Finish();
        }

        /// <summary>Tests: jump to the end and close.</summary>
        public void DebugFinish() { if (root != null) Finish(); }

        void Finish()
        {
            var cb = done;
            Close();
            cb?.Invoke();
        }

        void Close()
        {
            if (root != null) Destroy(root);
            root = null;
            if (ownsFont && font != null) Destroy(font);
            font = null;
            done = null;
        }

        static bool EnterPressed()
        {
            var kb = Keyboard.current;
            if (kb != null && (kb.enterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame)) return true;
            var pad = Gamepad.current;
            return pad != null && pad.buttonSouth.wasPressedThisFrame;
        }
    }
}
