using UnityEditor;
using UnityEngine;

namespace DungeonEater.Polish.EditorTools
{
    /// <summary>
    /// Tự đặt kiểu import cho nhạc trong Resources/Audio: nén Vorbis, nhạc dài thì Streaming
    /// để không chiếm RAM và bản build nhẹ (WAV gốc ~30MB → vài MB trong build).
    /// </summary>
    public class PolishAudioImport : AssetPostprocessor
    {
        private void OnPreprocessAudio()
        {
            string p = assetPath.Replace('\\', '/');
            if (!p.StartsWith("Assets/Resources/Audio/")) return;

            var importer = (AudioImporter)assetImporter;
            bool isLong = p.Contains("/bgm_") || p.Contains("/amb_");
            var settings = importer.defaultSampleSettings;
            settings.compressionFormat = AudioCompressionFormat.Vorbis;
            settings.quality = 0.7f;
            settings.loadType = isLong ? AudioClipLoadType.Streaming : AudioClipLoadType.CompressedInMemory;
            settings.preloadAudioData = !isLong;
            importer.defaultSampleSettings = settings;
            importer.forceToMono = false;
            importer.loadInBackground = isLong;
        }
    }
}
