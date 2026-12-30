using System.IO;
using System.Text;
using CampusRx.Core;
using CampusRx.Exams;
using UnityEngine;

namespace CampusRx.Editor.Automation
{
    /// <summary>EditorBridge: call CampusRx.Editor.Automation.ThesisPreview.Run → Temp/EditorBridge/thesis_preview.txt (30 random topics, zh + en).</summary>
    public static class ThesisPreview
    {
        public static void Run()
        {
            if (!Loc.IsReady) Loc.Init(UnityEditor.AssetDatabase.LoadAssetAtPath<LocalizationConfig>(GreyboxKit.Root + "/Data/Core/LocalizationConfig.asset"));
            string lang = Loc.CurrentLanguage;
            var r = new System.Random(1234);
            var sb = new StringBuilder();
            for (int i = 0; i < 30; i++)
            {
                var t = ThesisTopic.Draw(r);
                Loc.SetLanguage("zh-Hans");
                sb.AppendLine(t.Title).AppendLine("  关键词：" + t.Keywords).AppendLine("  结论：" + t.Conclusion);
                Loc.SetLanguage("en");
                sb.AppendLine("  " + t.Title).AppendLine();
            }
            if (!string.IsNullOrEmpty(lang)) Loc.SetLanguage(lang);
            Directory.CreateDirectory("Temp/EditorBridge");
            File.WriteAllText("Temp/EditorBridge/thesis_preview.txt", sb.ToString());
            Debug.Log("[Campus Rx] thesis preview written");
        }
    }
}
