using UnityEngine;

namespace CampusRx.Core
{
    [CreateAssetMenu(fileName = "SaveConfig", menuName = "Campus Rx/Save Config")]
    public sealed class SaveConfig : ScriptableObject
    {
        [Tooltip("Save file name inside Application.persistentDataPath.")]
        public string slotFileName = "campusrx_slot0.json";
        [Tooltip("Load the save (if any) when the scene starts.")]
        public bool loadOnStart = true;
        [Tooltip("Show a HUD toast after loading a save on start.")]
        public bool toastOnLoad = true;
        [Tooltip("When saving, forget attended-class records older than this many days before today.")]
        [Min(0)] public int keepAttendanceDays = 1;
        [Tooltip("Write the JSON indented (easier to read while developing, slightly bigger).")]
        public bool prettyPrint = true;
    }
}
