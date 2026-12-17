using UnityEngine;

namespace CampusRx.Core
{
    /// <summary>Which CSV string tables to load. The campus builder fills this with every CSV in Assets/_Project/Localization/.</summary>
    [CreateAssetMenu(fileName = "LocalizationConfig", menuName = "Campus Rx/Localization Config")]
    public sealed class LocalizationConfig : ScriptableObject
    {
        [Tooltip("Language code used on first launch, matching a CSV header column.")]
        public string defaultLanguage = "zh-Hans";
        public TextAsset[] tables;
    }
}
