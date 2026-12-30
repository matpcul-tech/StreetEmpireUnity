// Soundtrack OGGs: Vorbis, streaming on mobile so a two minute loop is not held decoded in RAM,
// load in background. WebGL keeps compressed in memory because streaming there is uneven.
using UnityEditor;
using UnityEngine;

namespace StreetEmpire.EditorTools
{
    public class MusicImportRules : AssetPostprocessor
    {
        public override uint GetVersion() => 1;

        void OnPreprocessAudio()
        {
            if (!assetPath.StartsWith("Assets/Resources/Music/") || !assetPath.EndsWith(".ogg")) return;
            var a = (AudioImporter)assetImporter;
            a.forceToMono = false;
            a.loadInBackground = true;
            a.ambisonic = false;

            var stream = a.defaultSampleSettings;
            stream.loadType = AudioClipLoadType.Streaming;
            stream.compressionFormat = AudioCompressionFormat.Vorbis;
            stream.quality = 0.55f;
            stream.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
            stream.preloadAudioData = false;
            a.defaultSampleSettings = stream;

            a.SetOverrideSampleSettings("Android", stream);
            a.SetOverrideSampleSettings("iOS", stream);

            var web = stream;
            web.loadType = AudioClipLoadType.CompressedInMemory;
            web.preloadAudioData = false;
            a.SetOverrideSampleSettings("WebGL", web);
        }
    }
}
