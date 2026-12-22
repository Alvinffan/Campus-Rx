using System;
using UnityEngine;

namespace CampusRx.Album
{
    public enum AlbumRepeat
    {
        /// <summary>Once in the whole game.</summary>
        Once = 0,
        /// <summary>Once each semester (e.g. 期末, 樱花季).</summary>
        PerSemester = 1,
    }

    [Serializable]
    public sealed class AlbumRule
    {
        [Tooltip("World event (QuestEvents) that takes the photo, e.g. drill.graduate.")]
        public string eventId;
        [Tooltip("Caption: album.cap.<id>. Also the stable id saved with the photo.")]
        public string id;
        public AlbumRepeat repeat;
        public AlbumRule(string eventId, string id, AlbumRepeat repeat = AlbumRepeat.Once) { this.eventId = eventId; this.id = id; this.repeat = repeat; }
    }

    /// <summary>四年相册 (Data/Album/AlbumConfig.asset): which moments are photographed and how. Text in album.csv.</summary>
    [CreateAssetMenu(menuName = "Campus Rx/Album/Album Config", fileName = "AlbumConfig")]
    public sealed class AlbumConfig : ScriptableObject
    {
        [Header("Photo")]
        [Min(64)] public int width = 480;
        [Min(36)] public int height = 270;
        [Range(30, 100)] public int jpgQuality = 82;
        [Tooltip("Folder under Application.persistentDataPath.")]
        public string folder = "album";
        [Min(1)] public int maxPhotos = 120;

        [Header("Timing")]
        [Tooltip("Real seconds after the moment before the shutter (lets a fade or a mini-game end first).")]
        [Min(0f)] public float delaySeconds = 0.8f;
        [Tooltip("Give up if the player is still busy (blackout, mini-game) after this many real seconds.")]
        [Min(1f)] public float maxWaitSeconds = 30f;

        public AlbumRule[] rules =
        {
            new AlbumRule("class.attend", "first_class"),
            new AlbumRule("cat.pet", "cat"),
            new AlbumRule("swan.feed", "swan"),
            new AlbumRule("drill.graduate", "drill"),
            new AlbumRule("canteen.dark", "dark_food"),
            new AlbumRule("dorm.curfew", "curfew"),
            new AlbumRule("weekend.market", "market"),
            new AlbumRule("weekend.movie", "movie"),
            new AlbumRule("club.perform", "club"),
            new AlbumRule("drone.photo", "drone"),
            new AlbumRule("exam.midterm", "midterm", AlbumRepeat.PerSemester),
            new AlbumRule("cherry.photo", "cherry", AlbumRepeat.PerSemester),
            new AlbumRule("gala.perform", "gala", AlbumRepeat.PerSemester),
            new AlbumRule("gala.watch", "gala_watch", AlbumRepeat.PerSemester),
            new AlbumRule("exam.final", "final", AlbumRepeat.PerSemester),
            new AlbumRule("quest.completed.main_5", "story"),
            new AlbumRule("thesis.passed", "thesis"),
            new AlbumRule("graduated", "graduation"),
        };
    }
}
