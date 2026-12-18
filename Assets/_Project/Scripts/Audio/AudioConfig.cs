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

        [Header("Volumes")]
        [Range(0f, 1f)] public float masterVolume = 0.8f;
        [Range(0f, 1f)] public float bellVolume = 0.5f;
        [Range(0f, 1f)] public float birdVolume = 0.35f;
        [Range(0f, 1f)] public float nightVolume = 0.18f;
        [Range(0f, 1f)] public float footstepVolume = 0.28f;
        [Range(0f, 1f)] public float notifyVolume = 0.45f;
        [Range(0f, 1f)] public float toastVolume = 0.25f;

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
