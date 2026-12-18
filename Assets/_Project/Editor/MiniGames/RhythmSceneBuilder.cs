using CampusRx.MiniGames.Rhythm;
using UnityEditor;
using UnityEngine;

namespace CampusRx.Editor.MiniGames
{
    /// <summary>
    /// Menu: Campus Rx > Mini Games > Build Rhythm Scene. Generates Scenes/MiniGames/Rhythm.unity with the
    /// <see cref="RhythmController"/>, Data/MiniGames/Rhythm/RhythmConfig.asset (songs seeded only when empty) and the
    /// definition. The club stages on campus run it (band songs on the music club stage, dub scripts in the dubbing
    /// booth). Text: Localization/rhythm.csv.
    /// </summary>
    public static class RhythmSceneBuilder
    {
        public const string GameId = "rhythm";
        public const string ScenePath = GreyboxKit.Root + "/Scenes/MiniGames/Rhythm.unity";
        public const string DataDir = GreyboxKit.Root + "/Data/MiniGames/Rhythm";
        public const string DefinitionPath = DataDir + "/Rhythm.asset";
        public const string ConfigPath = DataDir + "/RhythmConfig.asset";

        [MenuItem("Campus Rx/Mini Games/Build Rhythm Scene")]
        public static void Build()
        {
            var config = GreyboxKit.LoadOrCreate<RhythmConfig>(ConfigPath);
            if (config.songs == null || config.songs.Length == 0)
            {
                config.songs = Seed();
                EditorUtility.SetDirty(config);
                AssetDatabase.SaveAssets();
            }
            MiniGameSceneKit.Build<RhythmController>(ScenePath, "Rhythm", DefinitionPath, GameId, "minigame.rhythm.name",
                c => GreyboxKit.SetRef(c, "config", GreyboxKit.LoadOrCreate<RhythmConfig>(ConfigPath))); // reload: NewScene unloads assets
            Debug.Log("[Campus Rx] Rhythm scene built.");
        }

        [MenuItem("Campus Rx/Mini Games/Reset Rhythm Songs To Defaults")]
        public static void ResetSongs()
        {
            var config = GreyboxKit.LoadOrCreate<RhythmConfig>(ConfigPath);
            config.songs = Seed();
            EditorUtility.SetDirty(config);
            AssetDatabase.SaveAssets();
        }

        static RhythmSong[] Seed() => new[]
        {
            new RhythmSong { id = "band_folk", titleKey = "rhythm.song.band_folk", mode = RhythmMode.Band, bpm = 88f, bars = 20, density = 0.35f, seed = 11, tonic = 62, progression = new[] { 0, 4, 5, 3 } },
            new RhythmSong { id = "band_rock", titleKey = "rhythm.song.band_rock", mode = RhythmMode.Band, bpm = 128f, bars = 28, density = 0.6f, seed = 23, tonic = 64, progression = new[] { 5, 3, 0, 4 } },
            new RhythmSong { id = "band_ballad", titleKey = "rhythm.song.band_ballad", mode = RhythmMode.Band, bpm = 76f, bars = 16, density = 0.45f, seed = 37, tonic = 60, progression = new[] { 0, 5, 3, 4 } },
            new RhythmSong
            {
                id = "dub_drama", titleKey = "rhythm.song.dub_drama", mode = RhythmMode.Dub, bpm = 104f, seed = 5, tonic = 67, drums = false,
                progression = new[] { 0, 3, 4, 0 },
                lineKeys = new[] { "rhythm.dub.drama.0", "rhythm.dub.drama.1", "rhythm.dub.drama.2", "rhythm.dub.drama.3" },
                speakerKeys = new[] { "rhythm.speaker.senior", "rhythm.speaker.junior", "rhythm.speaker.senior", "rhythm.speaker.junior" },
            },
            new RhythmSong
            {
                id = "dub_docu", titleKey = "rhythm.song.dub_docu", mode = RhythmMode.Dub, bpm = 92f, seed = 9, tonic = 57, drums = false,
                progression = new[] { 0, 5, 3, 4 },
                lineKeys = new[] { "rhythm.dub.docu.0", "rhythm.dub.docu.1", "rhythm.dub.docu.2" },
                speakerKeys = new[] { "rhythm.speaker.narrator", "rhythm.speaker.narrator", "rhythm.speaker.narrator" },
            },
        };
    }
}
