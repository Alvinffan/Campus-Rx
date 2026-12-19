using UnityEngine;

namespace CampusRx.Audio
{
    /// <summary>Campus sound: volumes and timing of bells, ambience, footsteps and UI sounds. Data/Audio/AudioConfig.asset.</summary>
    [CreateAssetMenu(fileName = "AudioConfig", menuName = "Campus Rx/Audio/Audio Config")]
    public sealed class AudioConfig : ScriptableObject
    {
        [Header("Optional recorded clips (leave empty to use the built-in synthesised sounds)")]
        public AudioClip bellClip;
        public AudioClip[] birdClips;
        public AudioClip nightLoopClip;
        public AudioClip[] footstepClips;
        public AudioClip notifyClip;
        public AudioClip toastClip;
        public AudioClip canteenLoopClip;
        [Tooltip("Black swans calling when fed (two honks).")]
        public AudioClip swanClip;
        public AudioClip catClip;

        [Header("Volumes")]
        [Range(0f, 1f)] public float masterVolume = 0.8f;
        [Range(0f, 1f)] public float bellVolume = 0.5f;
        [Range(0f, 1f)] public float birdVolume = 0.35f;
        [Range(0f, 1f)] public float nightVolume = 0.18f;
        [Range(0f, 1f)] public float footstepVolume = 0.12f;
        [Range(0f, 1f)] public float notifyVolume = 0.45f;
        [Range(0f, 1f)] public float toastVolume = 0.25f;
        [Range(0f, 1f)] public float animalVolume = 0.6f;
        [Tooltip("3D distance range of animal calls (full volume within x, silent beyond y), metres.")]
        public Vector2 animalDistance = new Vector2(4f, 35f);

        [Header("Bells: ring at every class start and end on days with classes")]
        public bool bellsEnabled = true;

        [Header("Ambience")]
        [Tooltip("Birds sing between these hours.")]
        public Vector2Int birdHours = new Vector2Int(6, 18);
        [Tooltip("Seconds between bird calls (random in range).")]
        public Vector2 birdInterval = new Vector2(2.5f, 7f);
        [Tooltip("Birds call from this far around the player (metres).")]
        public Vector2 birdDistance = new Vector2(8f, 25f);
        [Tooltip("Crickets from this hour until birdHours.x.")]
        [Range(0, 23)] public int nightFromHour = 19;
        [Tooltip("Seconds to fade the night loop in or out.")]
        [Min(0.1f)] public float nightFade = 4f;

        [Header("Canteen ambience (3D murmur at each canteen; louder at meal times)")]
        public string[] canteenPlaceIds = { "canteen_1", "canteen_2" };
        [Range(0f, 1f)] public float canteenVolume = 0.45f;
        [Tooltip("Meal times in hours (e.g. 11.0–13.0); outside them the murmur drops to canteenOffHoursFactor.")]
        public Vector2[] canteenMealHours = { new Vector2(6.5f, 8.5f), new Vector2(11f, 13f), new Vector2(17f, 19f) };
        [Range(0f, 1f)] public float canteenOffHoursFactor = 0.2f;
        [Tooltip("Murmur is full within min and silent beyond max metres of the canteen.")]
        public Vector2 canteenDistance = new Vector2(6f, 40f);

        [Header("Footsteps")]
        [Tooltip("Metres between steps when walking (sprinting scales with speed).")]
        [Min(0.2f)] public float strideLength = 0.7f;
        [Tooltip("Random pitch range for each step.")]
        public Vector2 footstepPitch = new Vector2(0.85f, 1.15f);
        [Min(0f)] public float minStepSpeed = 0.6f;

        [Header("Synth")]
        [Range(8000, 48000)] public int sampleRate = 22050;
    }
}
