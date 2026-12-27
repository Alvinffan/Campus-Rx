using System.IO;
using CampusRx.Story;
using UnityEditor;
using UnityEngine;

namespace CampusRx.Editor.Story
{
    /// <summary>
    /// Renders <see cref="PrologueScore"/> (procedural piano + strings) to Art/Prologue/prologue_music.wav, sized to the
    /// prologue's panel timings, and points <see cref="PrologueConfig.music"/> at it. Baked in the editor so the game pays no
    /// synthesis cost; re-rendered by StorySetup.FillConfig when the timings change.
    /// </summary>
    internal static class PrologueMusic
    {
        public const string Path = PrologueArt.Dir + "/prologue_music.wav";

        public static void Render(PrologueConfig config)
        {
            float bar = config.MusicBarSeconds;
            var samples = PrologueScore.Render(bar);
            WriteWav(Path, samples, PrologueScore.SampleRate, 2);
            AssetDatabase.ImportAsset(Path, ImportAssetOptions.ForceUpdate);
            if (AssetImporter.GetAtPath(Path) is AudioImporter imp)
            {
                var s = imp.defaultSampleSettings;
                s.loadType = AudioClipLoadType.CompressedInMemory;
                s.compressionFormat = AudioCompressionFormat.Vorbis;
                s.quality = 0.6f;
                imp.defaultSampleSettings = s;
                imp.loadInBackground = true;
                imp.SaveAndReimport();
            }
            config.music = AssetDatabase.LoadAssetAtPath<AudioClip>(Path);
            config.musicBarSeconds = bar;
            EditorUtility.SetDirty(config);
            Debug.Log($"[Campus Rx] Prologue music rendered: {samples.Length / 2f / PrologueScore.SampleRate:0.0}s, bar {bar:0.00}s → {Path}");
        }

        static void WriteWav(string path, float[] data, int sr, int channels)
        {
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
            using var w = new BinaryWriter(File.Create(path));
            int bytes = data.Length * 2;
            w.Write(System.Text.Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + bytes);
            w.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt ")); w.Write(16); w.Write((short)1); w.Write((short)channels);
            w.Write(sr); w.Write(sr * channels * 2); w.Write((short)(channels * 2)); w.Write((short)16);
            w.Write(System.Text.Encoding.ASCII.GetBytes("data")); w.Write(bytes);
            foreach (float v in data) w.Write((short)Mathf.Clamp(v * 32767f, -32768f, 32767f));
        }
    }
}
