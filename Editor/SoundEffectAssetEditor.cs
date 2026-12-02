using UnityEditor;
using UnityEngine;
using RetroSoundSynthesizer.Runtime;

namespace RetroSoundSynthesizer.Editor
{
    [CustomEditor(typeof(SoundEffectAsset))]
    public class SoundEffectAssetEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            SoundEffectAsset asset = (SoundEffectAsset)target;

            GUILayout.Space(6);
            GUILayout.BeginHorizontal();

            Color oldBg = GUI.backgroundColor;
            GUI.backgroundColor = new Color(0.2f, 0.8f, 0.4f);
            if (GUILayout.Button("Play Preview", GUILayout.Height(32)))
            {
                PlayAssetPreview(asset);
            }
            GUI.backgroundColor = new Color(0.3f, 0.7f, 1.0f);
            if (GUILayout.Button("Open in Synthesizer", GUILayout.Height(32)))
            {
                ProceduralAudioEditor.OpenWithSound(asset.soundData);
            }
            GUI.backgroundColor = oldBg;

            GUILayout.EndHorizontal();
            GUILayout.Space(8);

            DrawDefaultInspector();
        }

        private static void PlayAssetPreview(SoundEffectAsset asset)
        {
            if (asset == null || asset.soundData == null) return;

            float[] buffer = SynthEngine.Synthesize(asset.soundData, out int channels);
            string tempWav = WavExporter.ExportToWav(
                buffer,
                asset.soundData.baseSound.sampleRate,
                SampleSizeOption.Bit16,
                "~temp_preview",
                "Assets",
                channels);

            if (string.IsNullOrEmpty(tempWav)) return;

            AssetDatabase.ImportAsset(tempWav);
            AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(tempWav);
            if (clip == null) return;

            var audioUtil = typeof(AudioImporter).Assembly.GetType("UnityEditor.AudioUtil");
            if (audioUtil != null)
            {
                var playMethod = audioUtil.GetMethod("PlayPreviewClip",
                    System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public,
                    null, new[] { typeof(AudioClip), typeof(int), typeof(bool) }, null);
                if (playMethod != null)
                {
                    playMethod.Invoke(null, new object[] { clip, 0, false });
                    return;
                }

                playMethod = audioUtil.GetMethod("PlayPreviewClip",
                    System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public,
                    null, new[] { typeof(AudioClip) }, null);
                playMethod?.Invoke(null, new object[] { clip });
            }
        }
    }
}
