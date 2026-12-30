using System.Collections.Generic;
using System.Text;
using CampusRx.Core;

namespace CampusRx.Exams
{
    /// <summary>
    /// 毕业论文题目生成器 (offline, no network): a template (thesis.tpl.N) with slots filled from word pools in thesis.csv —
    /// {S} subject (thesis.subject.N), {S2} a second subject, {O} object (thesis.object.N), {A} angle (thesis.angle.N),
    /// {M} method (thesis.method.N), {C} component (thesis.part.N), {R} role (thesis.role.N), {N} a sample size — plus a
    /// tongue-in-cheek conclusion (thesis.conclusion.N). Pools are counted from the string table, so adding a line to the
    /// CSV is enough. A topic is a handful of indices, so it renders in whichever language is active.
    /// </summary>
    public sealed class ThesisTopic
    {
        public int template, subject, subject2, obj, angle, method, part, role, sample, conclusion;

        static readonly Dictionary<string, int> Counts = new Dictionary<string, int>();

        /// <summary>How many entries a pool has (thesis.&lt;pool&gt;.0, .1, … until one is missing).</summary>
        public static int Count(string pool)
        {
            if (Counts.TryGetValue(pool, out int n) && n > 0) return n;
            n = 0;
            while (Loc.Has($"thesis.{pool}.{n}")) n++;
            if (n > 0) Counts[pool] = n;
            return n;
        }

        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Counts.Clear();

        /// <summary>Draw a new topic; <paramref name="avoidSubject"/> (≥ 0) is never the subject (a reroll changes it).</summary>
        public static ThesisTopic Draw(System.Random r, int avoidSubject = -1)
        {
            int subjects = System.Math.Max(1, Count("subject"));
            var t = new ThesisTopic
            {
                template = r.Next(System.Math.Max(1, Count("tpl"))),
                subject = r.Next(subjects),
                obj = r.Next(System.Math.Max(1, Count("object"))),
                angle = r.Next(System.Math.Max(1, Count("angle"))),
                method = r.Next(System.Math.Max(1, Count("method"))),
                part = r.Next(System.Math.Max(1, Count("part"))),
                role = r.Next(System.Math.Max(1, Count("role"))),
                sample = SampleSizes[r.Next(SampleSizes.Length)],
                conclusion = r.Next(System.Math.Max(1, Count("conclusion"))),
            };
            if (t.subject == avoidSubject && subjects > 1) t.subject = (t.subject + 1) % subjects;
            t.subject2 = (t.subject + 1 + r.Next(System.Math.Max(1, subjects - 1))) % subjects;
            return t;
        }

        static readonly int[] SampleSizes = { 3, 4, 7, 12, 30, 44, 108, 309 };

        public string SubjectKey => "thesis.subject." + subject;

        public string Title => Fill(Loc.Get("thesis.tpl." + template));

        public string Conclusion => Fill(Loc.Get("thesis.conclusion." + conclusion));

        /// <summary>关键词 line: the pool words this topic uses.</summary>
        public string Keywords
        {
            get
            {
                string tpl = Loc.Raw("thesis.tpl." + template) ?? "";
                var words = new List<string> { Loc.Get(SubjectKey) };
                if (tpl.Contains("{S2}")) words.Add(Loc.Get("thesis.subject." + subject2));
                if (tpl.Contains("{O}")) words.Add(Loc.Get("thesis.object." + obj));
                if (tpl.Contains("{M}")) words.Add(Loc.Get("thesis.method." + method));
                if (tpl.Contains("{C}")) words.Add(Loc.Get("thesis.part." + part));
                if (tpl.Contains("{R}")) words.Add(Loc.Get("thesis.role." + role));
                words.Add(Loc.Get("thesis.keyword.last"));
                return string.Join(Loc.Get("thesis.keyword.sep"), words);
            }
        }

        string Fill(string text)
        {
            var sb = new StringBuilder(text);
            sb.Replace("{S2}", Loc.Get("thesis.subject." + subject2));
            sb.Replace("{S}", Loc.Get(SubjectKey));
            sb.Replace("{O}", Loc.Get("thesis.object." + obj));
            sb.Replace("{A}", Loc.Get("thesis.angle." + angle));
            sb.Replace("{M}", Loc.Get("thesis.method." + method));
            sb.Replace("{C}", Loc.Get("thesis.part." + part));
            sb.Replace("{R}", Loc.Get("thesis.role." + role));
            sb.Replace("{N}", sample.ToString());
            // English titles can start with a lowercase pool word.
            if (sb.Length > 0 && char.IsLower(sb[0])) sb[0] = char.ToUpperInvariant(sb[0]);
            return sb.ToString();
        }

        public string Serialize() => $"v2:{template}:{subject}:{subject2}:{obj}:{angle}:{method}:{part}:{role}:{sample}:{conclusion}";

        /// <summary>Parse a saved topic: the v2 form, or the old "subject:object:angle" (template 0).</summary>
        public static ThesisTopic Parse(string s)
        {
            if (string.IsNullOrEmpty(s)) return null;
            var p = s.Split(':');
            var v = new int[p.Length];
            for (int i = 0; i < p.Length; i++) int.TryParse(p[i], out v[i]);
            if (p.Length == 11 && p[0] == "v2")
                return new ThesisTopic { template = v[1], subject = v[2], subject2 = v[3], obj = v[4], angle = v[5], method = v[6], part = v[7], role = v[8], sample = v[9], conclusion = v[10] };
            if (p.Length == 3 && v[0] >= 0)
                return new ThesisTopic { template = 0, subject = v[0], subject2 = (v[0] + 1) % System.Math.Max(1, Count("subject")), obj = v[1], angle = v[2], sample = 30 };
            return null;
        }
    }
}
