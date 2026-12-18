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
            public float height;
        }

        readonly HudStyle style;
        readonly RectTransform parent;
        readonly float defaultHeight;
        readonly Slot[] slots;   // [0, count) are visible, oldest first; the rest are idle.
        int count;

        public ToastStack(RectTransform parent, Font font, HudStyle style)
        {
            this.style = style;
            this.parent = parent;
            defaultHeight = style.toastFontSize * style.lineHeight + style.boxPadding.y * 2f;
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
                slots[i] = new Slot { rect = rect, text = text, group = group, height = defaultHeight };
            }
        }

        // Beside a panel the toasts start lower, clear of the clock / next-class lines at the top right.
        float TargetY(int index)
        {
            float y = style.toastTopOffset + (sideOffset > 0f ? 170f : 0f);
            float gap = style.toastSpacing - defaultHeight;
            for (int k = 0; k < index; k++)
                y += (slots != null && slots[k] != null ? slots[k].height : defaultHeight) + gap;
            return y;
        }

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
            slot.text.horizontalOverflow = HorizontalWrapMode.Overflow;
            float width = slot.text.preferredWidth + style.boxPadding.x * 2f;
            float height = defaultHeight;
            // Beside a panel there is only the right half of the screen: wrap long toasts onto more lines.
            float maxWidth = parent.rect.width * 0.5f - sideOffset - 20f;
            if (sideOffset > 0f && width > maxWidth && maxWidth > 120f)
            {
                width = maxWidth;
                slot.text.horizontalOverflow = HorizontalWrapMode.Wrap;
                var settings = slot.text.GetGenerationSettings(new Vector2(maxWidth - style.boxPadding.x * 2f, 0f));
                float textHeight = slot.text.cachedTextGeneratorForLayout.GetPreferredHeight(message, settings) / slot.text.pixelsPerUnit;
                height = Mathf.Max(defaultHeight, textHeight + style.boxPadding.y * 2f);
            }
            slot.height = height;
            slot.rect.sizeDelta = new Vector2(width, height);
            // New toasts appear in place; older ones slide.
            slot.rect.anchoredPosition = new Vector2(sideOffset, -TargetY(count - 1));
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

        float sideOffset;

        /// <param name="side">0 = centred; above 0 = left-aligned this far right of the screen centre.</param>
        public void Tick(float deltaTime, float side = 0f)
        {
            if (!Mathf.Approximately(side, sideOffset))
            {
                sideOffset = side;
                foreach (var s in slots)
                {
                    s.rect.pivot = new Vector2(side > 0f ? 0f : 0.5f, s.rect.pivot.y);
                }
                for (int i = 0; i < slots.Length; i++)
                    slots[i].rect.anchoredPosition = new Vector2(side, -TargetY(i));
            }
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
                    s.rect.anchoredPosition = new Vector2(sideOffset, Mathf.Lerp(pos.y, target, slide));
            }
        }
    }
}
