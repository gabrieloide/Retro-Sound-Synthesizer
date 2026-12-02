using System;
using System.Collections.Generic;
using UnityEngine;

namespace RetroSoundSynthesizer.Runtime
{
    [Serializable]
    public class SoundBankEntry
    {
        public string id = "sfx_name";
        public List<SoundEffectAsset> variants = new List<SoundEffectAsset>();
        [Range(0f, 2f)] public float cooldown = 0.05f;
        [Range(0f, 1f)] public float volume = 1.0f;

        [NonSerialized] internal float lastPlayTime = -999f;
    }

    [CreateAssetMenu(fileName = "NewSoundBank", menuName = "Retro Sound Synthesizer/Sound Bank")]
    public class SoundBank : ScriptableObject
    {
        public List<SoundBankEntry> entries = new List<SoundBankEntry>();

        private Dictionary<string, SoundBankEntry> lookup;

        private void OnEnable()
        {
            BuildLookup();
        }

        public void BuildLookup()
        {
            lookup = new Dictionary<string, SoundBankEntry>(StringComparer.OrdinalIgnoreCase);
            if (entries == null) return;
            for (int i = 0; i < entries.Count; i++)
            {
                var e = entries[i];
                if (e != null && !string.IsNullOrEmpty(e.id) && !lookup.ContainsKey(e.id))
                {
                    lookup.Add(e.id, e);
                }
            }
        }

        /// <summary>
        /// Plays a random variant from the entry matching 'id', respecting cooldown and volume.
        /// </summary>
        public AudioSource Play(string id, Vector3? position = null)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (lookup == null) BuildLookup();

            if (!lookup.TryGetValue(id, out SoundBankEntry entry) || entry.variants == null || entry.variants.Count == 0)
            {
                return null;
            }

            float now = Application.isPlaying ? Time.unscaledTime : 0f;
            if (Application.isPlaying && entry.cooldown > 0f && (now - entry.lastPlayTime) < entry.cooldown)
            {
                return null;
            }
            entry.lastPlayTime = now;

            int idx = UnityEngine.Random.Range(0, entry.variants.Count);
            SoundEffectAsset asset = entry.variants[idx];
            if (asset == null) return null;

            AudioSource src = asset.Play(position);
            if (src != null)
            {
                src.volume *= entry.volume;
            }
            return src;
        }
    }
}
