using UnityEditor;
using UnityEngine;

namespace CamStrike.EditorTools
{
    /// <summary>Import settings for the game's sounds: short ones ready in memory for instant playback, music kept compressed.</summary>
    public class SoundImport : AssetPostprocessor
    {
        void OnPreprocessAudio()
        {
            if (!assetPath.StartsWith("Assets/Resources/Sounds/")) return;
            bool music = assetPath.EndsWith("/music.wav");
            var importer = (AudioImporter)assetImporter;
            importer.loadInBackground = false;
            var s = importer.defaultSampleSettings;
            s.preloadAudioData = true;
            s.loadType = music ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
            s.compressionFormat = AudioCompressionFormat.Vorbis;
            s.quality = music ? 0.55f : 0.85f;
            importer.defaultSampleSettings = s;
        }
    }
}
