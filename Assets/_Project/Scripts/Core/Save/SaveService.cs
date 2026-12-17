using System;
using System.IO;
using UnityEngine;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
using UnityEngine.InputSystem;
#endif

namespace CampusRx.Core
{
    /// <summary>
    /// Saves / loads the game to one JSON slot in Application.persistentDataPath (DESIGN.md: 宿舍床存档).
    /// Stores time, stats, attended classes and where the player wakes up. Other systems can add their data
    /// by listening to <see cref="Saving"/> / <see cref="Loaded"/>.
    /// Dev: F9 deletes the save (editor / development builds only).
    /// </summary>
    public sealed class SaveService : MonoBehaviour
    {
        [SerializeField] GameSession session;
        [SerializeField] SaveConfig config;

        readonly AttendanceLog attendance = new AttendanceLog();
        bool hasWakePoint;
        string wakePlaceId;
        Vector3 wakePosition;
        float wakeYaw;

        /// <summary>Classes already attended (day + course id).</summary>
        public AttendanceLog Attendance => attendance;
        public string SavePath => config != null ? Path.Combine(Application.persistentDataPath, config.slotFileName) : null;
        public bool HasSave => config != null && File.Exists(SavePath);

        /// <summary>Raised while building save data, before it is written: add your own fields here.</summary>
        public event Action<SaveData> Saving;
        /// <summary>Raised after a save was loaded and applied (time, stats, position).</summary>
        public event Action<SaveData> Loaded;
        public event Action Deleted;

        void Awake()
        {
            if (session == null || config == null)
            {
                Debug.LogError($"[Campus Rx] {nameof(SaveService)} on '{name}' needs Session and Config assigned.", this);
                enabled = false;
            }
        }

        void Start()
        {
            if (!enabled || !config.loadOnStart || !HasSave)
                return;
            if (Load() && config.toastOnLoad)
            {
                var now = session.Clock.Now;
                session.Toast("toast.loaded", now.Week, Loc.Get("weekday." + (int)now.Weekday), now.Hour, now.Minute);
            }
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard.f9Key.wasPressedThisFrame && DeleteSave())
                session.Toast("toast.save_deleted");
        }
#endif

        /// <summary>Where the player should appear after loading (set by the bed before saving).</summary>
        public void SetWakePoint(string placeId, Vector3 position, float yaw)
        {
            hasWakePoint = true;
            wakePlaceId = placeId;
            wakePosition = position;
            wakeYaw = yaw;
        }

        /// <summary>Write the current game to disk (temp file, then replace). Returns false on failure.</summary>
        public bool Save()
        {
            if (session == null || config == null || session.Clock == null)
                return false;

            var now = session.Clock.Now;
            attendance.PruneBefore(now.Day - config.keepAttendanceDays);
            var data = new SaveData
            {
                version = SaveData.CurrentVersion,
                time = now,
                stats = session.Stats.Clone(),
                hasWakePoint = hasWakePoint,
                wakePlaceId = wakePlaceId,
                wakePosition = wakePosition,
                wakeYaw = wakeYaw,
            };
            attendance.CopyTo(data.attended);
            Saving?.Invoke(data);

            string path = SavePath;
            string temp = path + ".tmp";
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(temp, JsonUtility.ToJson(data, config.prettyPrint));
                ReplaceFile(temp, path);
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Campus Rx] Save failed ({path}): {e.Message}");
                TryDelete(temp);
                return false;
            }
        }

        /// <summary>Read the save file without applying it.</summary>
        public bool TryLoad(out SaveData data)
        {
            data = null;
            if (!HasSave)
                return false;
            try
            {
                data = JsonUtility.FromJson<SaveData>(File.ReadAllText(SavePath));
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Campus Rx] Could not read save ({SavePath}): {e.Message}");
                data = null;
                return false;
            }
            if (data == null || data.version <= 0 || data.stats == null)
            {
                Debug.LogWarning($"[Campus Rx] Save file is empty or invalid: {SavePath}");
                data = null;
                return false;
            }
            if (data.version > SaveData.CurrentVersion)
                Debug.LogWarning($"[Campus Rx] Save version {data.version} is newer than supported {SaveData.CurrentVersion}; loading anyway.");
            return true;
        }

        /// <summary>Read the save and apply it to the session. Returns false if there is no valid save.</summary>
        public bool Load()
        {
            if (!TryLoad(out var data))
                return false;

            // Time first: the clock's Jumped event drains energy, then stats overwrite it.
            session.Clock.SetTime(data.time);
            session.SetStats(data.stats);
            attendance.LoadFrom(data.attended);

            hasWakePoint = data.hasWakePoint;
            wakePlaceId = data.wakePlaceId;
            wakePosition = data.wakePosition;
            wakeYaw = data.wakeYaw;
            if (hasWakePoint)
                session.TeleportPlayer(wakePosition, wakeYaw);

            Loaded?.Invoke(data);
            return true;
        }

        /// <summary>Delete the save file (and forget in-memory attendance / wake point).</summary>
        public bool DeleteSave()
        {
            if (config == null)
                return false;
            string path = SavePath;
            bool existed = File.Exists(path);
            TryDelete(path);
            TryDelete(path + ".tmp");
            attendance.Clear();
            hasWakePoint = false;
            if (existed)
            {
                Debug.Log($"[Campus Rx] Save deleted: {path}");
                Deleted?.Invoke();
            }
            return existed;
        }

        static void ReplaceFile(string source, string destination)
        {
            if (!File.Exists(destination))
            {
                File.Move(source, destination);
                return;
            }
            try
            {
                File.Replace(source, destination, null);
            }
            catch (Exception e) when (e is PlatformNotSupportedException || e is IOException)
            {
                // Some file systems don't support atomic replace; fall back to delete + move.
                File.Delete(destination);
                File.Move(source, destination);
            }
        }

        static void TryDelete(string path)
        {
            try
            {
                if (File.Exists(path))
                    File.Delete(path);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Campus Rx] Could not delete {path}: {e.Message}");
            }
        }
    }
}
