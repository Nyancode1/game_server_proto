using UnityEditor;
using UnityEngine;

namespace DodgeballPrototype.Editor
{
    // Background music streams from disk (2 minutes would be ~45 MB decompressed); short effects are
    // decompressed on load so they play with no delay.
    public sealed class AudioImportSettings : AssetPostprocessor
    {
        void OnPreprocessAudio()
        {
            if(!assetPath.Contains("DodgeballPrototype/Resources/Audio/"))return;
            var importer=(AudioImporter)assetImporter;
            bool music=assetPath.EndsWith("/bgm.mp3");
            var settings=importer.defaultSampleSettings;
            settings.loadType=music?AudioClipLoadType.Streaming:AudioClipLoadType.DecompressOnLoad;
            settings.compressionFormat=AudioCompressionFormat.Vorbis;
            settings.quality=music?.6f:.8f;
            importer.defaultSampleSettings=settings;
            importer.forceToMono=!music;
        }
    }
}
