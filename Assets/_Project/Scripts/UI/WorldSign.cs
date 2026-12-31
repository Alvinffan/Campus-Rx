using CampusRx.Core;
using UnityEngine;

namespace CampusRx.UI
{
    /// <summary>
    /// Localized 3D lettering on a building (school name on the gate, later plaques). Uses a legacy
    /// <see cref="TextMesh"/> with a dynamic OS font, because no CJK TextMeshPro font asset exists yet.
    /// The text follows the language setting.
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(TextMesh), typeof(MeshRenderer))]
    public sealed class WorldSign : MonoBehaviour
    {
        [SerializeField] string textKey = "campus.school_name";
        [Tooltip("Optional {0} argument for the text, e.g. a room number for \"dorm.door_plate\".")]
        [SerializeField] string textArg;
        [Tooltip("OS fonts tried in order; serif first, to match the carved-name look of the sheet.")]
        [SerializeField] string[] fontNames = { "Songti SC", "STSong", "SimSun", "Noto Serif CJK SC", "PingFang SC", "Microsoft YaHei" };
        [SerializeField] Color color = new Color(0.48f, 0.16f, 0.13f);
        [Tooltip("CampusRx/WorldText: depth-tested font shader (the built-in GUI/Text one shows through walls).")]
        [SerializeField] Shader shader;
        [Tooltip("Font raster size; higher is sharper up close.")]
        [SerializeField, Min(8)] int fontSize = 96;
        [Tooltip("Height of one line of text in metres.")]
        [SerializeField, Min(0.05f)] float letterHeight = 0.8f;
        [Tooltip("Stack the characters top to bottom (vertical Chinese name boards).")]
        [SerializeField] bool vertical;
        [Tooltip("If > 0: Latin text shrinks so its longest line fits this width in metres (English names on narrow boards).")]
        [SerializeField, Min(0f)] float maxWidth;

        Font font;
        bool ownsFont;
        Material material;

        void OnEnable()
        {
            Loc.LanguageChanged += Refresh;
            Font.textureRebuilt += OnFontTexture;
            Refresh();
        }

        void OnDisable()
        {
            Loc.LanguageChanged -= Refresh;
            Font.textureRebuilt -= OnFontTexture;
            if (ownsFont && font != null)
            {
                if (Application.isPlaying) Destroy(font); else DestroyImmediate(font);
            }
            font = null;
            if (material != null)
            {
                if (Application.isPlaying) Destroy(material); else DestroyImmediate(material);
            }
            material = null;
        }

        // A dynamic font re-packs its atlas when new characters are requested.
        void OnFontTexture(Font f)
        {
            if (f == font && material != null) material.mainTexture = f.material.mainTexture;
        }

        static bool IsCjk(string text)
        {
            foreach (char c in text)
                if (c >= '\u2E80')
                    return true;
            return false;
        }

        void Refresh()
        {
            if (!Loc.IsReady) return;
            if (font == null)
                font = UiFont.Create(fontNames, fontSize, out ownsFont);
            var tm = GetComponent<TextMesh>();
            tm.font = font;
            tm.fontSize = fontSize;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = Color.white;
            // TextMesh characterSize 1 at fontSize N gives a line roughly N/10 units tall.
            tm.characterSize = letterHeight * 10f / fontSize;
            string text = string.IsNullOrEmpty(textArg) ? Loc.Get(textKey) : Loc.Get(textKey, textArg);
            if (vertical && IsCjk(text))
                tm.text = string.Join("\n", text.ToCharArray());
            else if (vertical)
            {
                // Latin text on a vertical board: one word per line, shrunk so the longest word fits the width
                // of one CJK character (letters stacked one per line read badly).
                var words = text.Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries);
                int longest = 1;
                foreach (var w in words) longest = Mathf.Max(longest, w.Length);
                float fit = Mathf.Min(1f, 1.05f / (longest * 0.62f));
                tm.characterSize *= fit;
                tm.text = string.Join("\n", words);
            }
            else
                tm.text = text;
            if (maxWidth > 0f && !IsCjk(tm.text))
            {
                int longest = 1;
                foreach (var line in tm.text.Split('\n')) longest = Mathf.Max(longest, line.Length);
                float width = longest * 0.62f * letterHeight * (tm.characterSize / (letterHeight * 10f / fontSize));
                if (width > maxWidth) tm.characterSize *= maxWidth / width;
            }
            if (shader != null)
            {
                if (material == null) material = new Material(shader) { name = "WorldSign (runtime)", hideFlags = HideFlags.DontSave };
                material.mainTexture = font.material.mainTexture;
                material.color = color;
                GetComponent<MeshRenderer>().sharedMaterial = material;
            }
            else
            {
                tm.color = color;
                GetComponent<MeshRenderer>().sharedMaterial = font.material;
            }
        }
    }
}
