using CampusRx.UI;
using UnityEngine;
using UnityEngine.UI;

namespace CampusRx.NPC
{
    /// <summary>
    /// One shared speech bubble for all students: a screen-space overlay label placed over the speaker's head with
    /// Camera.WorldToScreenPoint each frame (always faces the camera, one canvas instead of one per NPC).
    /// The canvas is built on the first line; showing a new line replaces the previous one.
    /// The component disables itself while nothing is shown, so LateUpdate costs nothing then.
    /// </summary>
    public sealed class NpcTalkBubble : MonoBehaviour
    {
        [SerializeField] NpcTalkConfig config;

        Canvas canvas;
        CanvasGroup group;
        RectTransform box;
        Text label;
        Font font;
        bool ownsFont;
        Camera cam;

        NpcAgent speaker;
        float shownAt;

        public void Initialize(NpcTalkConfig talkConfig)
        {
            config = talkConfig;
            enabled = false;
        }

        public void Show(NpcAgent npc, string message)
        {
            if (config == null || npc == null)
                return;
            EnsureBuilt();
            if (cam == null || !cam.isActiveAndEnabled)
                cam = Camera.main;

            label.text = message;
            Layout();
            speaker = npc;
            shownAt = Time.time;
            canvas.enabled = true;
            enabled = true;
            Place();
        }

        public void Hide()
        {
            speaker = null;
            if (canvas != null)
                canvas.enabled = false;
            enabled = false;
        }

        void LateUpdate()
        {
            if (speaker == null || speaker.IsHidden)
            {
                Hide();
                return;
            }
            Place();
        }

        void Place()
        {
            float t = Time.time - shownAt;
            float alpha = t <= config.bubbleSeconds ? 1f : 1f - (t - config.bubbleSeconds) / config.bubbleFadeSeconds;
            if (alpha <= 0f)
            {
                Hide();
                return;
            }
            if (cam == null)
            {
                group.alpha = 0f;
                return;
            }
            var world = speaker.transform.position + Vector3.up * config.bubbleHeight;
            var screen = cam.WorldToScreenPoint(world);
            if (screen.z <= 0f || screen.z > config.bubbleMaxDistance)
            {
                group.alpha = 0f;
                return;
            }
            box.position = new Vector3(screen.x, screen.y, 0f);
            group.alpha = alpha;
        }

        /// <summary>Size the box to the text, wrapping at maxTextWidth. Runs once per line.</summary>
        void Layout()
        {
            var pad = config.padding;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            float width = Mathf.Min(label.preferredWidth, config.maxTextWidth);
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            box.sizeDelta = new Vector2(width + pad.x * 2f, config.fontSize * 2f);
            float height = label.preferredHeight;
            box.sizeDelta = new Vector2(width + pad.x * 2f, height + pad.y * 2f);
        }

        void EnsureBuilt()
        {
            if (canvas != null)
                return;
            var root = new GameObject("NpcTalkBubbleCanvas");
            root.transform.SetParent(transform, false);
            canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = config.sortingOrder;
            var scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = config.referenceResolution;
            scaler.matchWidthOrHeight = config.matchWidthOrHeight;

            font = UiFont.Create(config.fontNames, config.fontSize, out ownsFont);
            var back = UiBuild.CreateImage("Bubble", root.transform, config.backColor);
            box = back.rectTransform;
            // Bottom-centre pivot: the bubble sits on top of the head point.
            box.anchorMin = box.anchorMax = new Vector2(0.5f, 0.5f);
            box.pivot = new Vector2(0.5f, 0f);
            group = back.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;

            label = UiBuild.CreateText("Line", box, font, config.fontSize, config.textColor, TextAnchor.MiddleCenter, null);
            UiBuild.Stretch(label.rectTransform);
            label.rectTransform.offsetMin = config.padding;
            label.rectTransform.offsetMax = -config.padding;
        }

        void OnDestroy()
        {
            if (ownsFont && font != null)
                Destroy(font);
            if (canvas != null)
                Destroy(canvas.gameObject);
        }
    }
}
