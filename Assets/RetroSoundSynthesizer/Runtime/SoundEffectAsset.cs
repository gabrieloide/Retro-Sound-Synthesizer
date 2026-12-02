using System;
using UnityEngine;

namespace RetroSoundSynthesizer.Runtime
{
    [CreateAssetMenu(fileName = "NewSoundEffect", menuName = "Retro Sound Synthesizer/Sound Effect Asset")]
    public class SoundEffectAsset : ScriptableObject
    {
        public CompositeSound soundData = new CompositeSound();

        [Header("Runtime Playback Settings")]
        [Range(0f, 0.5f)] public float defaultVariation = 0.08f;
        [Range(0f, 2f)] public float cooldown = 0.05f;
        [Range(0f, 1f)] public float volume = 1.0f;

        [NonSerialized] private float lastPlayTime = -999f;

        /// <summary>
        /// Plays the sound effect at runtime with anti-spam cooldown and optional spatial position.
        /// </summary>
        public AudioSource Play(Vector3? position = null)
        {
            if (soundData == null) return null;

            float now = Application.isPlaying ? Time.unscaledTime : 0f;
            if (Application.isPlaying && cooldown > 0f && (now - lastPlayTime) < cooldown)
            {
                return null;
            }
            lastPlayTime = now;

            AudioSource src = ProceduralAudioPlayer.Play(soundData, defaultVariation, position);
            if (src != null)
            {
                src.volume *= volume;
                if (soundData.baseSound != null && soundData.baseSound.loopable)
                {
                    src.loop = true;
                }
            }
            return src;
        }

        /// <summary>
        /// Creates a Unity AudioClip in memory from this asset's synthesis parameters.
        /// </summary>
        public AudioClip CreateClip(bool withVariation = false)
        {
            if (soundData == null) return null;
            CompositeSound data = (withVariation && defaultVariation > 0f)
                ? soundData.CreateVariation(defaultVariation)
                : soundData;
            return ProceduralAudioPlayer.CreateAudioClip(data, name);
        }
    }
}
