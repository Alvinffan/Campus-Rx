using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CampusRx.Core
{
    /// <summary>
    /// Player-rebindable keyboard keys (设置 → 按键设置). Overrides are kept in PlayerPrefs (not the save), applied to the
    /// project's input actions by <see cref="InputDeviceWatcher"/>; scripts that build their own actions from config
    /// (map, navigation line, bike, drone) ask <see cref="Path"/> and listen to <see cref="Changed"/>.
    /// </summary>
    public static class KeyBindings
    {
        public sealed class Entry
        {
            public readonly string id, defaultPath, actionPath;
            public Entry(string id, string defaultPath, string actionPath) { this.id = id; this.defaultPath = defaultPath; this.actionPath = actionPath; }
        }

        /// <summary>Rebindable keys, in the order the settings page lists them.</summary>
        public static readonly Entry[] All =
        {
            new Entry("interact", "<Keyboard>/e", "Player/Interact"),
            new Entry("jump", "<Keyboard>/space", "Player/Jump"),
            new Entry("sprint", "<Keyboard>/leftShift", "Player/Sprint"),
            new Entry("phone", "<Keyboard>/tab", "Player/Phone"),
            new Entry("map", "<Keyboard>/m", null),
            new Entry("nav", "<Keyboard>/n", null),
            new Entry("bike", "<Keyboard>/b", null),
            new Entry("drone", "<Keyboard>/g", null),
        };

        const string Prefix = "campusrx.key.";

        public static event Action Changed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Changed = null;

        public static Entry Find(string id)
        {
            foreach (var e in All) if (e.id == id) return e;
            return null;
        }

        /// <summary>The keyboard binding path for <paramref name="id"/>: the player's override, else <paramref name="fallback"/> (or the default).</summary>
        public static string Path(string id, string fallback = null)
        {
            string saved = PlayerPrefs.GetString(Prefix + id, "");
            if (!string.IsNullOrEmpty(saved)) return saved;
            return !string.IsNullOrEmpty(fallback) ? fallback : Find(id)?.defaultPath;
        }

        public static bool IsOverridden(string id) => !string.IsNullOrEmpty(PlayerPrefs.GetString(Prefix + id, ""));

        /// <summary>Bind <paramref name="id"/> to <paramref name="path"/>; a key another entry already uses is swapped over to it.</summary>
        public static void Set(string id, string path)
        {
            string old = Path(id);
            foreach (var e in All)
                if (e.id != id && string.Equals(Path(e.id), path, StringComparison.OrdinalIgnoreCase))
                    PlayerPrefs.SetString(Prefix + e.id, old);
            PlayerPrefs.SetString(Prefix + id, path);
            PlayerPrefs.Save();
            Changed?.Invoke();
        }

        public static void ResetAll()
        {
            foreach (var e in All) PlayerPrefs.DeleteKey(Prefix + e.id);
            PlayerPrefs.Save();
            Changed?.Invoke();
        }

        /// <summary>Point the keyboard binding (index 0 or the first &lt;Keyboard&gt; binding) of <paramref name="action"/> at the current key.</summary>
        public static void ApplyTo(InputAction action, string id, string fallback = null)
        {
            if (action == null) return;
            string path = Path(id, fallback);
            for (int i = 0; i < action.bindings.Count; i++)
            {
                var b = action.bindings[i];
                if (b.isComposite || b.isPartOfComposite) continue;
                if (b.path != null && b.path.StartsWith("<Keyboard>"))
                {
                    action.ApplyBindingOverride(i, path);
                    return;
                }
            }
        }

        /// <summary>A short label for a keyboard path: localised names for common keys (glyph.key.*), else the key's display name.</summary>
        public static string KeyLabel(string path)
        {
            if (string.IsNullOrEmpty(path)) return "?";
            int slash = path.LastIndexOf('/');
            string control = slash >= 0 ? path.Substring(slash + 1) : path;
            string key = "glyph.key." + control;
            if (Loc.Has(key)) return Loc.Get(key);
            string human = InputControlPath.ToHumanReadableString(path, InputControlPath.HumanReadableStringOptions.OmitDevice);
            return string.IsNullOrEmpty(human) ? control.ToUpperInvariant() : (human.Length == 1 ? human.ToUpperInvariant() : human);
        }
    }
}
