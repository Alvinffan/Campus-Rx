using System;
using UnityEngine;

namespace CampusRx.Core
{
    /// <summary>
    /// Player options (audio, camera, display, hints), stored per machine in PlayerPrefs, not in the save.
    /// Systems read the values directly (CampusAudio, the camera, DayLighting ...); <see cref="Changed"/> fires on edits.
    /// The language is kept by <see cref="Loc"/> itself. Values are 1 / on until <see cref="Load"/> runs.
    /// </summary>
    public static class GameSettings
    {
        const string Prefix = "settings.";

        public static float MasterVolume = 1f, MusicVolume = 1f, EffectsVolume = 1f, AmbienceVolume = 1f, MouseSensitivity = 1f;
        public static bool InvertY, Fullscreen = true, VSync = true, Shadows = true, TutorialHints = true, NavigationLine = true, WaterReflections = true;
        public static int FrameCapIndex = -1, ViewDistanceIndex = -1;

        public static event Action Changed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Changed = null;
            MasterVolume = MusicVolume = EffectsVolume = AmbienceVolume = MouseSensitivity = 1f;
            InvertY = false;
            Fullscreen = VSync = Shadows = TutorialHints = NavigationLine = WaterReflections = true;
            FrameCapIndex = ViewDistanceIndex = -1;
        }

        public static void Load(SettingsConfig d)
        {
            MasterVolume = PlayerPrefs.GetFloat(Prefix + "master", d.masterVolume);
            MusicVolume = PlayerPrefs.GetFloat(Prefix + "music", d.musicVolume);
            EffectsVolume = PlayerPrefs.GetFloat(Prefix + "effects", d.effectsVolume);
            AmbienceVolume = PlayerPrefs.GetFloat(Prefix + "ambience", d.ambienceVolume);
            MouseSensitivity = PlayerPrefs.GetFloat(Prefix + "mouse", d.mouseSensitivity);
            InvertY = PlayerPrefs.GetInt(Prefix + "invertY", d.invertY ? 1 : 0) != 0;
            Fullscreen = PlayerPrefs.GetInt(Prefix + "fullscreen", d.fullscreen ? 1 : 0) != 0;
            VSync = PlayerPrefs.GetInt(Prefix + "vsync", d.vSync ? 1 : 0) != 0;
            FrameCapIndex = PlayerPrefs.GetInt(Prefix + "frameCap", d.frameCapIndex);
            Shadows = PlayerPrefs.GetInt(Prefix + "shadows", d.shadows ? 1 : 0) != 0;
            ViewDistanceIndex = PlayerPrefs.GetInt(Prefix + "viewDistance", d.viewDistanceIndex);
            TutorialHints = PlayerPrefs.GetInt(Prefix + "tutorialHints", d.tutorialHints ? 1 : 0) != 0;
            NavigationLine = PlayerPrefs.GetInt(Prefix + "navLine", d.navigationLine ? 1 : 0) != 0;
            WaterReflections = PlayerPrefs.GetInt(Prefix + "waterReflections", d.waterReflections ? 1 : 0) != 0;
        }

        public static void Save()
        {
            PlayerPrefs.SetFloat(Prefix + "master", MasterVolume);
            PlayerPrefs.SetFloat(Prefix + "music", MusicVolume);
            PlayerPrefs.SetFloat(Prefix + "effects", EffectsVolume);
            PlayerPrefs.SetFloat(Prefix + "ambience", AmbienceVolume);
            PlayerPrefs.SetFloat(Prefix + "mouse", MouseSensitivity);
            PlayerPrefs.SetInt(Prefix + "invertY", InvertY ? 1 : 0);
            PlayerPrefs.SetInt(Prefix + "fullscreen", Fullscreen ? 1 : 0);
            PlayerPrefs.SetInt(Prefix + "vsync", VSync ? 1 : 0);
            PlayerPrefs.SetInt(Prefix + "frameCap", FrameCapIndex);
            PlayerPrefs.SetInt(Prefix + "shadows", Shadows ? 1 : 0);
            PlayerPrefs.SetInt(Prefix + "viewDistance", ViewDistanceIndex);
            PlayerPrefs.SetInt(Prefix + "tutorialHints", TutorialHints ? 1 : 0);
            PlayerPrefs.SetInt(Prefix + "navLine", NavigationLine ? 1 : 0);
            PlayerPrefs.SetInt(Prefix + "waterReflections", WaterReflections ? 1 : 0);
            PlayerPrefs.Save();
        }

        public static void ResetToDefaults(SettingsConfig d)
        {
            foreach (var k in new[] { "master", "music", "effects", "ambience", "mouse", "invertY", "fullscreen", "vsync", "frameCap", "shadows", "viewDistance", "tutorialHints", "navLine", "waterReflections" })
                PlayerPrefs.DeleteKey(Prefix + k);
            Load(d);
        }

        public static void NotifyChanged() => Changed?.Invoke();
    }
}
