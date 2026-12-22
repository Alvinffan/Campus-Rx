using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using CampusRx.Core;
using CampusRx.Exams;
using CampusRx.MiniGames;
using CampusRx.Quests;
using UnityEngine;

namespace CampusRx.Album
{
    /// <summary>
    /// 四年相册 (DESIGN.md: 四年相册): big moments (first class, 军训结业, 樱花季, 文艺汇演, 期末, 毕业…, see
    /// <see cref="AlbumConfig.rules"/>) take a photo of the scene from the game camera (no HUD) into
    /// persistentDataPath/album; the phone's 相册 app browses them and the graduation roll counts them.
    /// The list is saved as SaveData.flags "album.n=index|id|day|semester"; a new game clears the folder.
    /// </summary>
    public sealed class AlbumService : MonoBehaviour
    {
        const string Prefix = "album.";

        [SerializeField] GameSession session;
        [SerializeField] AlbumConfig config;
        [SerializeField] SaveService save;
        [SerializeField] FinalExamService semester;
        [SerializeField] MiniGameRunner runner;

        readonly List<AlbumPhoto> photos = new List<AlbumPhoto>();
        readonly Queue<AlbumRule> pending = new Queue<AlbumRule>();
        Coroutine shooting;

        public IReadOnlyList<AlbumPhoto> Photos => photos;
        public AlbumConfig Config => config;
        public event Action Changed;

        string Folder => Path.Combine(Application.persistentDataPath, config != null ? config.folder : "album");
        public string PathOf(AlbumPhoto p) => Path.Combine(Folder, "photo_" + p.index + ".jpg");
        int Semester => semester != null ? semester.Semester : 1;

        void OnEnable()
        {
            QuestEvents.Raised += OnEvent;
            if (save == null) return;
            save.Saving += OnSaving;
            save.Loaded += OnLoaded;
            save.Deleted += OnDeleted;
        }

        void OnDisable()
        {
            QuestEvents.Raised -= OnEvent;
            shooting = null;
            pending.Clear();
            if (save == null) return;
            save.Saving -= OnSaving;
            save.Loaded -= OnLoaded;
            save.Deleted -= OnDeleted;
        }

        public bool Has(string id, int sem = -1)
        {
            foreach (var p in photos) if (p.id == id && (sem < 0 || p.semester == sem)) return true;
            return false;
        }

        void OnEvent(string eventId)
        {
            if (config == null || session == null) return;
            foreach (var r in config.rules)
            {
                if (r == null || r.eventId != eventId) continue;
                if (Has(r.id, r.repeat == AlbumRepeat.PerSemester ? Semester : -1)) continue;
                bool queued = false;
                foreach (var q in pending) if (q.id == r.id) queued = true;
                if (!queued) pending.Enqueue(r);
            }
            if (pending.Count > 0 && shooting == null && isActiveAndEnabled) shooting = StartCoroutine(Shoot());
        }

        IEnumerator Shoot()
        {
            while (pending.Count > 0)
            {
                var rule = pending.Peek();
                yield return new WaitForSecondsRealtime(config.delaySeconds);
                float waited = 0f;
                while (waited < config.maxWaitSeconds && (session.IsBusy || (runner != null && runner.IsRunning)))
                {
                    waited += Time.unscaledDeltaTime;
                    yield return null;
                }
                pending.Dequeue();
                if (session.IsBusy || (runner != null && runner.IsRunning)) continue;
                yield return new WaitForEndOfFrame();
                TakePhoto(rule.id);
            }
            shooting = null;
        }

        /// <summary>Renders the main camera (no overlay UI) into a new album photo. Returns it, or null.</summary>
        public AlbumPhoto TakePhoto(string id)
        {
            if (config == null || session == null || photos.Count >= config.maxPhotos) return null;
            var cam = Camera.main;
            if (cam == null) return null;
            var rt = RenderTexture.GetTemporary(config.width, config.height, 24, RenderTextureFormat.ARGB32);
            var prevTarget = cam.targetTexture;
            var prevActive = RenderTexture.active;
            Texture2D tex = null;
            try
            {
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                tex = new Texture2D(config.width, config.height, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, config.width, config.height), 0, 0);
                tex.Apply();
                var photo = new AlbumPhoto
                {
                    index = photos.Count, id = id, day = session.Clock != null ? session.Clock.Now.Day : 0, semester = Semester,
                };
                Directory.CreateDirectory(Folder);
                File.WriteAllBytes(PathOf(photo), tex.EncodeToJPG(config.jpgQuality));
                photos.Add(photo);
                session.Toast("album.taken", Loc.Get("album.cap." + id));
                Changed?.Invoke();
                return photo;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Campus Rx] Album photo failed: " + e.Message);
                return null;
            }
            finally
            {
                cam.targetTexture = prevTarget;
                RenderTexture.active = prevActive;
                RenderTexture.ReleaseTemporary(rt);
                if (tex != null) Destroy(tex);
            }
        }

        /// <summary>Loads a photo's texture (caller destroys it). Null if the file is gone.</summary>
        public Texture2D Load(AlbumPhoto p)
        {
            if (p == null) return null;
            string path = PathOf(p);
            if (!File.Exists(path)) return null;
            var tex = new Texture2D(2, 2, TextureFormat.RGB24, false);
            if (tex.LoadImage(File.ReadAllBytes(path))) return tex;
            Destroy(tex);
            return null;
        }

        /// <summary>"第2学期 · 第6周 周三 · 樱花季" style caption.</summary>
        public string Caption(AlbumPhoto p)
        {
            var t = new GameTime(p.day, 0);
            return Loc.Get("album.caption", p.semester, t.Week, Loc.Get("weekday." + (int)t.Weekday), Loc.Get("album.cap." + p.id));
        }

        void OnSaving(SaveData data)
        {
            data.flags.RemoveAll(f => f.StartsWith(Prefix, StringComparison.Ordinal));
            for (int i = 0; i < photos.Count; i++) data.flags.Add(Prefix + i + "=" + photos[i].Encode());
        }

        void OnLoaded(SaveData data)
        {
            photos.Clear();
            pending.Clear();
            if (data.flags != null)
                foreach (var f in data.flags)
                {
                    if (!f.StartsWith(Prefix, StringComparison.Ordinal)) continue;
                    int eq = f.IndexOf('=');
                    var p = eq > 0 ? AlbumPhoto.Decode(f.Substring(eq + 1)) : null;
                    if (p != null) photos.Add(p);
                }
            photos.Sort((a, b) => a.index.CompareTo(b.index));
            for (int i = 0; i < photos.Count; i++) photos[i].index = i; // files are named by index; keep them dense
            Changed?.Invoke();
        }

        void OnDeleted()
        {
            photos.Clear();
            pending.Clear();
            try { if (config != null && Directory.Exists(Folder)) Directory.Delete(Folder, true); }
            catch (Exception e) { Debug.LogWarning("[Campus Rx] Album folder not cleared: " + e.Message); }
            Changed?.Invoke();
        }

#if UNITY_EDITOR
        public void Configure(GameSession owner, AlbumConfig settings, SaveService saveService, FinalExamService semesterService, MiniGameRunner gameRunner)
        { session = owner; config = settings; save = saveService; semester = semesterService; runner = gameRunner; }
        public bool DebugBusy => shooting != null;
#endif
    }
}
