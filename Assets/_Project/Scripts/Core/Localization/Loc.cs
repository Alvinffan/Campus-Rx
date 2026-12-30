using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace CampusRx.Core
{
    /// <summary>
    /// Player-facing text lookup. Strings live in CSV tables under Assets/_Project/Localization/
    /// (header row: key,zh-Hans,en), listed in a <see cref="LocalizationConfig"/> asset.
    /// Code passes keys, never display text: <c>Loc.Get("hud.next_class", courseName, time)</c>.
    ///
    /// Why not the Localization package yet: string tables there load through Addressables
    /// (async, plus an Addressables build step). This keeps the same key/table workflow with zero setup;
    /// the CSVs can be imported into Unity Localization tables later (CSV import is built in).
    /// </summary>
    public static class Loc
    {
        const string LanguagePrefKey = "campusrx.language";

        static readonly Dictionary<string, string[]> Entries = new Dictionary<string, string[]>();
        static readonly List<string> Languages = new List<string>();
        static int current;

        /// <summary>Raised after the language changes; UI should re-read its text.</summary>
        public static event Action LanguageChanged;

        public static bool IsReady => Languages.Count > 0;

        /// <summary>
        /// Text variant (e.g. "f" when the player is a girl). <c>Get(key)</c> prefers a row <c>key#variant</c> when the
        /// tables have one, so gendered lines (roommate names, 兄弟/姐妹 ...) only need an extra CSV row.
        /// </summary>
        public static string Variant
        {
            get => variant;
            set
            {
                value ??= "";
                if (variant == value) return;
                variant = value;
                LanguageChanged?.Invoke();
            }
        }
        static string variant = "";
        public const char VariantSeparator = '#';
        public static string CurrentLanguage => IsReady ? Languages[current] : "";
        public static IReadOnlyList<string> AvailableLanguages => Languages;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            // Domain reload is disabled in this project (Enter Play Mode Options), so reset by hand.
            Entries.Clear();
            Languages.Clear();
            current = 0;
            variant = "";
            LanguageChanged = null;
        }

        public static void Init(LocalizationConfig config)
        {
            Entries.Clear();
            Languages.Clear();
            if (config == null || config.tables == null)
            {
                Debug.LogError("[Campus Rx] Loc.Init: no LocalizationConfig / tables.");
                return;
            }
            foreach (var table in config.tables)
                if (table != null)
                    LoadTable(table);
            if (Languages.Count == 0)
                return;

            string saved = PlayerPrefs.GetString(LanguagePrefKey, config.defaultLanguage);
            int index = Languages.IndexOf(saved);
            current = index >= 0 ? index : Mathf.Max(0, Languages.IndexOf(config.defaultLanguage));
        }

        /// <summary>The text for <paramref name="key"/> with @id@ key names filled in for the current device (InputGlyphs).</summary>
        public static string Get(string key) => InputGlyphs.Apply(Raw(key));

        /// <summary>Re-run every LanguageChanged listener (key hints switch between keyboard and gamepad this way).</summary>
        public static void NotifyChanged() => LanguageChanged?.Invoke();

        /// <summary>The text as written in the table (no key-name substitution).</summary>
        public static string Raw(string key)
        {
            if (string.IsNullOrEmpty(key))
                return "";
            if (variant.Length > 0 && Entries.TryGetValue(key + VariantSeparator + variant, out var variantValues))
            {
                string v = current < variantValues.Length ? variantValues[current] : null;
                if (!string.IsNullOrEmpty(v))
                    return v;
            }
            if (Entries.TryGetValue(key, out var values))
            {
                string text = current < values.Length ? values[current] : null;
                if (!string.IsNullOrEmpty(text))
                    return text;
                // Fall back to the first language that has it.
                foreach (var v in values)
                    if (!string.IsNullOrEmpty(v))
                        return v;
            }
            return $"#{key}";
        }

        public static string Get(string key, params object[] args)
        {
            string format = Get(key);
            try
            {
                return string.Format(format, args);
            }
            catch (FormatException)
            {
                Debug.LogWarning($"[Campus Rx] Bad format string for '{key}' in {CurrentLanguage}: {format}");
                return format;
            }
        }

        public static bool Has(string key) => Entries.ContainsKey(key);

        /// <summary>The text in the first language other than the current one (bilingual captions); "" when there is none.</summary>
        public static string OtherLanguage(string key)
        {
            if (string.IsNullOrEmpty(key) || Languages.Count < 2) return "";
            int other = current == 0 ? 1 : 0;
            if (variant.Length > 0 && Entries.TryGetValue(key + VariantSeparator + variant, out var vv) && other < vv.Length && !string.IsNullOrEmpty(vv[other]))
                return InputGlyphs.Apply(vv[other]);
            return Entries.TryGetValue(key, out var values) && other < values.Length && values[other] != null ? InputGlyphs.Apply(values[other]) : "";
        }

        public static void SetLanguage(string code)
        {
            int index = Languages.IndexOf(code);
            if (index < 0 || index == current)
                return;
            current = index;
            PlayerPrefs.SetString(LanguagePrefKey, code);
            LanguageChanged?.Invoke();
        }

        public static void CycleLanguage()
        {
            if (Languages.Count > 1)
                SetLanguage(Languages[(current + 1) % Languages.Count]);
        }

        // ------------------------------------------------------------------ CSV

        static void LoadTable(TextAsset table)
        {
            var rows = ParseCsv(table.text);
            if (rows.Count == 0)
                return;
            var header = rows[0];
            // Map this table's language columns onto the global language list.
            var columnToLanguage = new int[header.Count];
            for (int c = 1; c < header.Count; c++)
            {
                string code = header[c].Trim();
                int index = Languages.IndexOf(code);
                if (index < 0)
                {
                    Languages.Add(code);
                    index = Languages.Count - 1;
                }
                columnToLanguage[c] = index;
            }
            for (int r = 1; r < rows.Count; r++)
            {
                var row = rows[r];
                if (row.Count == 0 || string.IsNullOrWhiteSpace(row[0]) || row[0].StartsWith("#"))
                    continue;
                string key = row[0].Trim();
                if (!Entries.TryGetValue(key, out var values))
                {
                    values = new string[Languages.Count];
                    Entries[key] = values;
                }
                else if (!string.IsNullOrEmpty(values[0]))
                {
                    Debug.LogWarning($"[Campus Rx] Duplicate localization key '{key}' in {table.name}.");
                }
                if (values.Length < Languages.Count)
                {
                    Array.Resize(ref values, Languages.Count);
                    Entries[key] = values;
                }
                for (int c = 1; c < row.Count && c < columnToLanguage.Length; c++)
                    values[columnToLanguage[c]] = row[c].Replace("\\n", "\n");
            }
        }

        /// <summary>RFC 4180-ish: commas, double-quoted fields, "" escapes, newlines inside quotes.</summary>
        static List<List<string>> ParseCsv(string text)
        {
            var rows = new List<List<string>>();
            var row = new List<string>();
            var field = new StringBuilder();
            bool quoted = false;
            for (int i = 0; i < text.Length; i++)
            {
                char ch = text[i];
                if (quoted)
                {
                    if (ch == '"')
                    {
                        if (i + 1 < text.Length && text[i + 1] == '"')
                        {
                            field.Append('"');
                            i++;
                        }
                        else
                        {
                            quoted = false;
                        }
                    }
                    else
                    {
                        field.Append(ch);
                    }
                    continue;
                }
                switch (ch)
                {
                    case '"':
                        quoted = true;
                        break;
                    case ',':
                        row.Add(field.ToString());
                        field.Clear();
                        break;
                    case '\r':
                        break;
                    case '\n':
                        row.Add(field.ToString());
                        field.Clear();
                        rows.Add(row);
                        row = new List<string>();
                        break;
                    default:
                        field.Append(ch);
                        break;
                }
            }
            if (field.Length > 0 || row.Count > 0)
            {
                row.Add(field.ToString());
                rows.Add(row);
            }
            return rows;
        }
    }
}
