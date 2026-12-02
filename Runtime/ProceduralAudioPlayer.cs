using System;
using UnityEngine;

namespace RetroSoundSynthesizer.Runtime
{
    /// <summary>
    /// Runtime player component that enables direct procedural sound playback in games
    /// without baking or loading WAV files from disk.
    /// </summary>
    public static class ProceduralAudioPlayer
    {
        private static GameObject runtimeHost;

        /// <summary>
        /// Converts a SoundParameters configuration directly into a Unity AudioClip in memory.
        /// </summary>
        public static AudioClip CreateAudioClip(SoundParameters parameters, string clipName = null)
        {
            if (parameters == null) return null;

            bool stereo = parameters.stereoWidth > 0.01f || Mathf.Abs(parameters.pan) > 0.01f;
            int channels = stereo ? 2 : 1;
            float[] samples = SynthEngine.SynthesizeBuffer(parameters, stereo);
            if (samples == null || samples.Length == 0) return null;

            int targetRate = (int)parameters.sampleRate;
            float[] finalSamples = ResampleBuffer(samples, 44100, targetRate, channels);
            string name = string.IsNullOrEmpty(clipName) ? parameters.soundName : clipName;

            AudioClip clip = AudioClip.Create(name, finalSamples.Length / channels, channels, targetRate, false);
            clip.SetData(finalSamples, 0);
            return clip;
        }

        /// <summary>
        /// Converts a layered CompositeSound configuration into a Unity AudioClip in memory.
        /// </summary>
        public static AudioClip CreateAudioClip(CompositeSound compositeSound, string clipName = null)
        {
            if (compositeSound == null) return null;

            float[] samples = SynthEngine.Synthesize(compositeSound, out int channels);
            if (samples == null || samples.Length == 0) return null;

            int targetRate = (int)compositeSound.baseSound.sampleRate;
            float[] finalSamples = ResampleBuffer(samples, 44100, targetRate, channels);
            string name = string.IsNullOrEmpty(clipName) ? compositeSound.baseSound.soundName : clipName;

            AudioClip clip = AudioClip.Create(name, finalSamples.Length / channels, channels, targetRate, false);
            clip.SetData(finalSamples, 0);
            return clip;
        }

        private static float[] ResampleBuffer(float[] source, int sourceRate, int targetRate, int channels)
        {
            if (targetRate == sourceRate || source == null || source.Length == 0) return source;

            int sourceFrames = source.Length / channels;
            float factor = (float)sourceRate / targetRate;
            int targetFrames = Mathf.Max(1, Mathf.FloorToInt(sourceFrames / factor));
            float[] result = new float[targetFrames * channels];

            for (int i = 0; i < targetFrames; i++)
            {
                float srcPos = i * factor;
                int idx1 = Mathf.FloorToInt(srcPos);
                int idx2 = Mathf.Min(idx1 + 1, sourceFrames - 1);
                float t = srcPos - idx1;

                for (int c = 0; c < channels; c++)
                {
                    float s1 = source[idx1 * channels + c];
                    float s2 = source[idx2 * channels + c];
                    result[i * channels + c] = Mathf.Lerp(s1, s2, t);
                }
            }
            return result;
        }

        /// <summary>
        /// Instantly synthesizes and plays a sound at runtime with optional micro-variation to avoid audio fatigue.
        /// </summary>
        public static AudioSource Play(SoundParameters parameters, float variation = 0f, Vector3? position = null)
        {
            if (parameters == null) return null;

            SoundParameters soundToPlay = variation > 0f ? parameters.CreateVariation(variation) : parameters;
            AudioClip clip = CreateAudioClip(soundToPlay);
            if (clip == null) return null;

            return PlayClip(clip, position, parameters.loopable);
        }

        /// <summary>
        /// Instantly synthesizes and plays a composite sound at runtime with optional micro-variation.
        /// </summary>
        public static AudioSource Play(CompositeSound compositeSound, float variation = 0f, Vector3? position = null)
        {
            if (compositeSound == null) return null;

            CompositeSound soundToPlay = variation > 0f ? compositeSound.CreateVariation(variation) : compositeSound;
            AudioClip clip = CreateAudioClip(soundToPlay);
            if (clip == null) return null;

            bool loop = soundToPlay.baseSound != null && soundToPlay.baseSound.loopable;
            return PlayClip(clip, position, loop);
        }

        private static AudioSource PlayClip(AudioClip clip, Vector3? position, bool loop = false)
        {
            if (runtimeHost == null)
            {
                runtimeHost = new GameObject("[ProceduralAudioPlayer_Host]");
                UnityEngine.Object.DontDestroyOnLoad(runtimeHost);
            }

            GameObject soundObj = new GameObject($"SFX_{clip.name}");
            soundObj.transform.parent = runtimeHost.transform;
            if (position.HasValue)
            {
                soundObj.transform.position = position.Value;
            }

            AudioSource source = soundObj.AddComponent<AudioSource>();
            source.clip = clip;
            source.playOnAwake = false;
            source.loop = loop;
            source.spatialBlend = position.HasValue ? 1.0f : 0.0f;
            source.Play();

            if (!loop)
            {
                UnityEngine.Object.Destroy(soundObj, clip.length + 0.1f);
            }
            return source;
        }
    }
}