using System.Text;
using UnityEngine;

namespace CampusRx.Core
{
    /// <summary>
    /// Key names in player-visible text follow the device in use: strings write <c>@id@</c> (for example
    /// <c>[@interact@] {0}</c>) and <see cref="Loc.Get(string)"/> replaces it with the keyboard key (honouring
    /// <see cref="KeyBindings"/>) or the gamepad button (glyph.&lt;id&gt;.pad). Ids that are not rebindable read
    /// glyph.&lt;id&gt;.kb / glyph.&lt;id&gt;.pad (confirm, back, arrows, updown, leftright, settings, move, look, map_zoom…).
    /// </summary>
    public static class InputGlyphs
    {
        public static bool UsingGamepad { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => UsingGamepad = false;

        /// <summary>Switch the labels (InputDeviceWatcher calls this); text refreshes through Loc.LanguageChanged.</summary>
        public static void SetGamepad(bool value)
        {
            if (UsingGamepad == value) return;
            UsingGamepad = value;
            Loc.NotifyChanged();
        }

        public static string Label(string id)
        {
            if (UsingGamepad)
            {
                string pad = "glyph." + id + ".pad";
                if (Loc.Has(pad)) return Loc.Raw(pad);
            }
            if (KeyBindings.Find(id) != null) return KeyBindings.KeyLabel(KeyBindings.Path(id));
            string kb = "glyph." + id + ".kb";
            return Loc.Has(kb) ? Loc.Raw(kb) : id;
        }

        /// <summary>Replace every @id@ token (id = lower-case letters / digits / '_').</summary>
        public static string Apply(string text)
        {
            if (string.IsNullOrEmpty(text) || text.IndexOf('@') < 0) return text;
            StringBuilder sb = null;
            int i = 0, copied = 0;
            while (i < text.Length)
            {
                int a = text.IndexOf('@', i);
                if (a < 0) break;
                int b = text.IndexOf('@', a + 1);
                if (b < 0) break;
                if (b > a + 1 && IsId(text, a + 1, b))
                {
                    sb ??= new StringBuilder(text.Length + 16);
                    sb.Append(text, copied, a - copied);
                    sb.Append(Label(text.Substring(a + 1, b - a - 1)));
                    copied = b + 1;
                    i = b + 1;
                }
                else i = a + 1;
            }
            if (sb == null) return text;
            sb.Append(text, copied, text.Length - copied);
            return sb.ToString();
        }

        static bool IsId(string s, int from, int to)
        {
            for (int k = from; k < to; k++)
            {
                char c = s[k];
                if (!(c >= 'a' && c <= 'z' || c >= '0' && c <= '9' || c == '_')) return false;
            }
            return true;
        }
    }
}
