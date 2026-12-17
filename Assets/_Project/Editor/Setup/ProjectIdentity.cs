using UnityEditor;
using UnityEngine;

namespace CampusRx.Editor.Setup
{
    /// <summary>Menu: Campus Rx > Setup > Apply Project Identity. Sets the product name (window title, save folder).</summary>
    public static class ProjectIdentity
    {
        const string ProductName = "Campus Rx";

        [MenuItem("Campus Rx/Setup/Apply Project Identity")]
        public static string Apply()
        {
            PlayerSettings.productName = ProductName;
            AssetDatabase.SaveAssets();
            string message = $"productName = {PlayerSettings.productName}, companyName = {PlayerSettings.companyName}";
            Debug.Log("[Campus Rx] " + message);
            return message;
        }
    }
}
