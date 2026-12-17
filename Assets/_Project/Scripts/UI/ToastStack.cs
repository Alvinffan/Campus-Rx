using UnityEngine;
using UnityEngine.UI;

namespace CampusRx.UI
{
    /// <summary>
    /// A fixed pool of toast boxes stacked downward from the top-centre of the screen, newest at the bottom.
    /// Built once; <see cref="Tick"/> animates them without allocating.
    /// </summary>
    public sealed class ToastStack
    {
        sealed class Slot
        {
            public RectTransform rect;
            public Text text;
            public CanvasGroup group;
            public float age;
        }

        readonly HudStyle style;
        readonly Slot[] slots;   // [0, count) are visible, oldest first; the rest are idle.
        int count;

        public ToastStack(RectTransform parent, Font font, HudStyle style)
        {
            this.style = style;
            int max = Mathf.Max(1, style.maxToasts);
            slots = new Slot[max];
            for (int i = 0; i < max; i++)
            {
                var back = UiBuild.CreateImage("Toast" + i, parent, style.toastBackColor);
                var rect = back.rectTransform;
                UiBuild.Place(rect, new Vector2(0.5f, 1f), new Vector2(0f, -TargetY(i)),
                    new Vector2(100f, style.toastFontSize * style.lineHeight + style.boxPadding.y * 2f));
                var group = rect.gameObject.AddComponent<CanvasGroup>();
                group.interactable = false;
                group.blocksRaycasts = false;
                var text = UiBuild.CreateText("Text", rect, font, style.toastFontSize, style.toastTextColor, TextAnchor.MiddleCenter, style);
                UiBuild.Stretch(text.rectTransform);
                rect.gameObject.SetActive(false);
                slots[i] = new Slot { rect = rect, text = text, group = group };
            }
        }

        float TargetY(int index) => style.toastTopOffset + index * style.toastSpacing;

        public void Push(string message)
        {
            if (string.IsNullOrEmpty(message))
                return;
            Slot slot;
            if (count == slots.Length)
            {
                slot = slots[0];
                RemoveAt(0);
            }
            else
            {
                slot = slots[count];
            }
            // Insert as newest.
            slots[count] = slot;
            count++;

            slot.age = 0f;
            slot.text.text = message;
            slot.rect.gameObject.SetActive(true); // active before measuring, so the text finds its canvas scale
            float width = slot.text.preferredWidth + style.boxPadding.x * 2f;
            slot.rect.sizeDelta = new Vector2(width, slot.rect.sizeDelta.y);
            // New toasts appear in place; older ones slide.
            slot.rect.anchoredPosition = new Vector2(0f, -TargetY(count - 1));
            slot.group.alpha = 0f;
            slot.rect.SetAsLastSibling();
        }

        /// <summary>Removes the visible slot at <paramref name="index"/>, keeping order, and parks it after the visible ones.</summary>
        void RemoveAt(int index)
        {
            var removed = slots[index];
            for (int i = index; i < count - 1; i++)
                slots[i] = slots[i + 1];
            count--;
            slots[count] = removed;
            removed.rect.gameObject.SetActive(false);
        }

        public void Clear()
        {
            while (count > 0)
                RemoveAt(0);
        }

        public void Tick(float deltaTime)
        {
            if (count == 0)
                return;
            float life = style.toastSeconds;
            float fadeIn = style.toastFadeInSeconds;
            float fadeOut = Mathf.Min(style.toastFadeOutSeconds, life);
            float slide = 1f - Mathf.Exp(-style.toastSlideSharpness * deltaTime);

            // Expire the oldest first (all share one lifetime, so expiry is in order).
            while (count > 0 && slots[0].age + deltaTime >= life)
                RemoveAt(0);

            for (int i = 0; i < count; i++)
            {
                var s = slots[i];
                s.age += deltaTime;
                float alpha = 1f;
                if (fadeIn > 0f && s.age < fadeIn)
                    alpha = s.age / fadeIn;
                float remaining = life - s.age;
                if (remaining < fadeOut)
                    alpha = Mathf.Min(alpha, remaining / fadeOut);
                s.group.alpha = Mathf.Clamp01(alpha);

                var pos = s.rect.anchoredPosition;
                float target = -TargetY(i);
                if (!Mathf.Approximately(pos.y, target))
                    s.rect.anchoredPosition = new Vector2(0f, Mathf.Lerp(pos.y, target, slide));
            }
        }
    }
}
