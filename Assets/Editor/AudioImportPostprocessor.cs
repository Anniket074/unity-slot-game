using UnityEditor;
using UnityEngine;

namespace SlotGame.EditorTools
{
    /// <summary>
    /// Import settings for the generated audio. Short effects are decompressed up front
    /// (they are played constantly and latency matters); the music loop is kept compressed
    /// in memory, which is the only load type WebGL supports well.
    /// </summary>
    public sealed class AudioImportPostprocessor : AssetPostprocessor
    {
        private void OnPreprocessAudio()
        {
            string path = assetPath.Replace('\\', '/');
            if (!path.StartsWith("Assets/Sounds/"))
            {
                return;
            }

            var importer = (AudioImporter)assetImporter;
            bool isMusic = path.Contains("/bgm");
            AudioImporterSampleSettings settings = importer.defaultSampleSettings;

            if (isMusic)
            {
                settings.loadType = AudioClipLoadType.CompressedInMemory;
                settings.compressionFormat = AudioCompressionFormat.Vorbis;
                settings.quality = 0.7f;
            }
            else
            {
                settings.loadType = AudioClipLoadType.DecompressOnLoad;
                settings.compressionFormat = AudioCompressionFormat.PCM;
            }

            importer.defaultSampleSettings = settings;
            importer.forceToMono = true;
            importer.loadInBackground = isMusic;
        }
    }
}
