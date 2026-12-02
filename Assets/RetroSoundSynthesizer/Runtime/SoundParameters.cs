using System;
using System.Collections.Generic;
using UnityEngine;

namespace RetroSoundSynthesizer.Runtime
{
    public enum WaveType
    {
        Square = 0,
        Sawtooth = 1,
        Sine = 2,
        Noise = 3,
        Triangle = 4
    }

    public enum SampleRateOption
    {
        Rate44k = 44100,
        Rate22k = 22050,
        Rate11k = 11025,
        Rate8k = 8000
    }

    public enum SampleSizeOption
    {
        Bit16 = 16,
        Bit8 = 8
    }

    public enum LfoTarget
    {
        None = 0,
        Pitch = 1,
        Cutoff = 2,
        DutyCycle = 3,
        Volume = 4
    }

    public enum LfoWaveform
    {
        Sine = 0,
        Triangle = 1,
        Square = 2,
        Sawtooth = 3
    }

    public enum SynthMode
    {
        Retro = 0,
        Modern = 1
    }

    public enum ModernWaveType
    {
        SmoothSine = 0,
        PolyBLEPSaw = 1,
        PolyBLEPSquare = 2,
        Triangle = 3,
        FM_Bell = 4,
        FormantVoice = 5,
        WhiteNoise = 6,
        PinkNoise = 7,
        KarplusStrong = 8
    }

    public enum ModernFilterType
    {
        LowPass = 0,
        BandPass = 1,
        HighPass = 2
    }

    public enum SubOscWaveType
    {
        Sine = 0,
        Triangle = 1
    }

    [Serializable]
    public class SoundParameters
    {
        // General
        public string soundName = "retro_sound";
        public WaveType waveType = WaveType.Square;

        // Envelope
        [Range(0f, 1f)] public float attackTime = 0.0f;
        [Range(0f, 1f)] public float sustainTime = 0.3f;
        [Range(0f, 1f)] public float sustainPunch = 0.0f;
        [Range(0f, 1f)] public float decayTime = 0.4f;

        // Frequency
        [Range(0f, 1f)] public float startFrequency = 0.3f;
        [Range(0f, 1f)] public float minFrequencyCutoff = 0.0f;
        [Range(-1f, 1f)] public float slide = 0.0f;
        [Range(-1f, 1f)] public float deltaSlide = 0.0f;

        // Vibrato
        [Range(0f, 1f)] public float depth = 0.0f;
        [Range(0f, 1f)] public float speed = 0.0f;

        // Arpeggiation
        [Range(-1f, 1f)] public float frequencyMult = 0.0f; // sfxr changeAmount
        [Range(0f, 1f)] public float changeSpeed = 0.0f;     // sfxr changeSpeed

        // Duty Cycle (for Square wave)
        [Range(0f, 1f)] public float dutyCycle = 0.0f;       // sfxr squareDuty
        [Range(-1f, 1f)] public float dutySweep = 0.0f;       // sfxr dutySweep

        // Retrigger
        [Range(0f, 1f)] public float rate = 0.0f;            // sfxr repeatSpeed

        // Flanger
        [Range(-1f, 1f)] public float offset = 0.0f;          // sfxr phaserOffset
        [Range(-1f, 1f)] public float flangerSweep = 0.0f;   // sfxr phaserSweep

        // Low-Pass Filter
        [Range(0f, 1f)] public float lpCutoffFrequency = 1.0f; // sfxr lpFilterCutoff
        [Range(-1f, 1f)] public float lpCutoffSweep = 0.0f;    // sfxr lpFilterCutoffSweep
        [Range(0f, 1f)] public float resonance = 0.0f;         // sfxr lpFilterResonance

        // High-Pass Filter
        [Range(0f, 1f)] public float hpCutoffFrequency = 0.0f; // sfxr hpFilterCutoff
        [Range(-1f, 1f)] public float hpCutoffSweep = 0.0f;    // sfxr hpFilterCutoffSweep

        // LFO Modulation (AI-assisted & Advanced sound design)
        public LfoTarget lfoTarget = LfoTarget.None;
        public LfoWaveform lfoWaveform = LfoWaveform.Sine;
        [Range(0f, 1f)] public float lfoSpeed = 0.0f;
        [Range(0f, 1f)] public float lfoDepth = 0.0f;

        // Layer delay (used when this SoundParameters is mixed as a layer)
        [Range(0f, 5f)] public float delay = 0.0f;

        // Lo-Fi Bitcrusher DSP (0 = clean 16-bit, 2 to 16 = quantized bit depth)
        [Range(0, 16)] public int bitCrush = 0;

        // Output configuration
        public SampleRateOption sampleRate = SampleRateOption.Rate44k;
        public SampleSizeOption sampleSize = SampleSizeOption.Bit16;
        [Range(0f, 1f)] public float masterGain = 0.5f;

        // =========================================================================
        // MODERN SYNTHESIS ENGINE PARAMETERS
        // =========================================================================
        public SynthMode synthMode = SynthMode.Retro;
        public ModernWaveType modernWaveType = ModernWaveType.FM_Bell;

        // Pitch & Glide (musical Hz & semitones)
        [Range(20f, 3000f)] public float modernPitchHz = 440f;
        [Range(-36f, 36f)] public float modernPitchSlideSemitones = 0f;
        [Range(0.05f, 3f)] public float modernPitchSlideTime = 0.15f;

        // Exponential ADSR (seconds)
        [Range(0.001f, 2f)] public float modernAttack = 0.005f;
        [Range(0.01f, 3f)] public float modernDecay = 0.25f;
        [Range(0f, 1f)] public float modernSustain = 0.0f;
        [Range(0.01f, 3f)] public float modernRelease = 0.15f;

        // FM Synthesis (Carrier + Modulator)
        [Range(0.25f, 12f)] public float fmRatio = 2.0f;
        [Range(0f, 10f)] public float fmDepth = 2.5f;
        [Range(0.02f, 2f)] public float fmDecay = 0.2f;

        // Formant / Vocal Chirp (Animal Crossing / Cozy UI)
        [Range(0f, 1f)] public float formantVowel = 0.45f;
        [Range(0.5f, 2f)] public float formantShift = 1.0f;

        // Unison & Detune
        [Range(1, 5)] public int unisonVoices = 1;
        [Range(0f, 1f)] public float unisonDetune = 0.15f;

        // Resonant State-Variable Filter
        public ModernFilterType modernFilterType = ModernFilterType.LowPass;
        [Range(40f, 18000f)] public float modernFilterCutoff = 6500f;
        [Range(0.5f, 10f)] public float modernFilterResonance = 1.2f;
        [Range(-1f, 1f)] public float modernFilterEnvAmount = 0.0f;

        // Modern Effects (Warmth, Chorus, Reverb)
        [Range(0f, 1f)] public float warmth = 0.15f;
        [Range(0f, 1f)] public float chorusMix = 0.0f;
        [Range(0f, 1f)] public float reverbMix = 0.2f;
        [Range(0.1f, 1f)] public float reverbSize = 0.45f;

        // Stereo & Spatialization
        [Range(-1f, 1f)] public float pan = 0.0f;
        [Range(0f, 1f)] public float stereoWidth = 0.35f;

        // Karplus-Strong Physical String / Wood Damping
        [Range(0f, 1f)] public float ksDamping = 0.45f;

        // Mini-Sequencer (2 to 8 notes for jingles & Animalese-style bursts)
        public bool useSequencer = false;
        [Range(0.04f, 0.6f)] public float sequencerStepSec = 0.12f;
        public List<float> sequencerNotes = new List<float> { 0f, 4f, 7f, 12f };

        // Seamless Loopable Crossfade
        public bool loopable = false;
        [Range(0.05f, 1.0f)] public float loopCrossfadeSec = 0.25f;

        // 1. Transient Shaper (Micro-attack click / punch)
        [Range(0f, 1f)] public float transientAmount = 0.0f;
        [Range(200f, 8000f)] public float transientToneHz = 2400f;
        [Range(2f, 40f)] public float transientSnapMs = 12f;

        // 2. Sub-Oscillator (-1 / -2 Octaves)
        [Range(0f, 1f)] public float subOscMix = 0.0f;
        [Range(1, 2)] public int subOscOctave = 1;
        public SubOscWaveType subOscType = SubOscWaveType.Sine;

        // 3. Dual Oscillator Mix (Osc B)
        public bool useOscB = false;
        public ModernWaveType oscBWaveType = ModernWaveType.PinkNoise;
        [Range(0f, 1f)] public float oscBMix = 0.35f;
        [Range(-24f, 24f)] public float oscBDetuneSemitones = 0.0f;

        // 4. Stereo Delay (Damped Feedback)
        [Range(0f, 1f)] public float delayMix = 0.0f;
        [Range(0.03f, 0.8f)] public float delayTimeSec = 0.22f;
        [Range(0f, 0.85f)] public float delayFeedback = 0.42f;
        [Range(0f, 1f)] public float delayDamping = 0.45f;

        // 5. 3-Band EQ & Soft Output Compressor
        [Range(-12f, 12f)] public float eqLowDb = 0.0f;
        [Range(-12f, 12f)] public float eqMidDb = 0.0f;
        [Range(-12f, 12f)] public float eqHighDb = 0.0f;
        [Range(0f, 1f)] public float compressorAmount = 0.0f;

        public SoundParameters Clone()
        {
            return new SoundParameters
            {
                soundName = this.soundName,
                waveType = this.waveType,
                attackTime = this.attackTime,
                sustainTime = this.sustainTime,
                sustainPunch = this.sustainPunch,
                decayTime = this.decayTime,
                startFrequency = this.startFrequency,
                minFrequencyCutoff = this.minFrequencyCutoff,
                slide = this.slide,
                deltaSlide = this.deltaSlide,
                depth = this.depth,
                speed = this.speed,
                frequencyMult = this.frequencyMult,
                changeSpeed = this.changeSpeed,
                dutyCycle = this.dutyCycle,
                dutySweep = this.dutySweep,
                rate = this.rate,
                offset = this.offset,
                flangerSweep = this.flangerSweep,
                lpCutoffFrequency = this.lpCutoffFrequency,
                lpCutoffSweep = this.lpCutoffSweep,
                resonance = this.resonance,
                hpCutoffFrequency = this.hpCutoffFrequency,
                hpCutoffSweep = this.hpCutoffSweep,
                lfoTarget = this.lfoTarget,
                lfoWaveform = this.lfoWaveform,
                lfoSpeed = this.lfoSpeed,
                lfoDepth = this.lfoDepth,
                delay = this.delay,
                bitCrush = this.bitCrush,
                sampleRate = this.sampleRate,
                sampleSize = this.sampleSize,
                masterGain = this.masterGain,

                synthMode = this.synthMode,
                modernWaveType = this.modernWaveType,
                modernPitchHz = this.modernPitchHz,
                modernPitchSlideSemitones = this.modernPitchSlideSemitones,
                modernPitchSlideTime = this.modernPitchSlideTime,
                modernAttack = this.modernAttack,
                modernDecay = this.modernDecay,
                modernSustain = this.modernSustain,
                modernRelease = this.modernRelease,
                fmRatio = this.fmRatio,
                fmDepth = this.fmDepth,
                fmDecay = this.fmDecay,
                formantVowel = this.formantVowel,
                formantShift = this.formantShift,
                unisonVoices = this.unisonVoices,
                unisonDetune = this.unisonDetune,
                modernFilterType = this.modernFilterType,
                modernFilterCutoff = this.modernFilterCutoff,
                modernFilterResonance = this.modernFilterResonance,
                modernFilterEnvAmount = this.modernFilterEnvAmount,
                warmth = this.warmth,
                chorusMix = this.chorusMix,
                reverbMix = this.reverbMix,
                reverbSize = this.reverbSize,
                pan = this.pan,
                stereoWidth = this.stereoWidth,
                ksDamping = this.ksDamping,
                useSequencer = this.useSequencer,
                sequencerStepSec = this.sequencerStepSec,
                sequencerNotes = this.sequencerNotes != null ? new List<float>(this.sequencerNotes) : new List<float>(),
                loopable = this.loopable,
                loopCrossfadeSec = this.loopCrossfadeSec,
                transientAmount = this.transientAmount,
                transientToneHz = this.transientToneHz,
                transientSnapMs = this.transientSnapMs,
                subOscMix = this.subOscMix,
                subOscOctave = this.subOscOctave,
                subOscType = this.subOscType,
                useOscB = this.useOscB,
                oscBWaveType = this.oscBWaveType,
                oscBMix = this.oscBMix,
                oscBDetuneSemitones = this.oscBDetuneSemitones,
                delayMix = this.delayMix,
                delayTimeSec = this.delayTimeSec,
                delayFeedback = this.delayFeedback,
                delayDamping = this.delayDamping,
                eqLowDb = this.eqLowDb,
                eqMidDb = this.eqMidDb,
                eqHighDb = this.eqHighDb,
                compressorAmount = this.compressorAmount
            };
        }

        /// <summary>
        /// Creates a subtle procedural variation of the sound for runtime dynamic variation.
        /// </summary>
        public SoundParameters CreateVariation(float jitter = 0.1f)
        {
            SoundParameters v = this.Clone();
            System.Random rand = new System.Random();
            Func<float> R = () => (float)(rand.NextDouble() * 2.0 - 1.0) * jitter;

            if (v.synthMode == SynthMode.Modern)
            {
                v.modernPitchHz = Mathf.Clamp(v.modernPitchHz * (1.0f + R() * 0.1f), 20f, 3000f);
                v.modernDecay = Mathf.Clamp(v.modernDecay * (1.0f + R() * 0.15f), 0.01f, 3f);
                v.modernFilterCutoff = Mathf.Clamp(v.modernFilterCutoff * (1.0f + R() * 0.15f), 40f, 18000f);
                v.formantVowel = Mathf.Clamp01(v.formantVowel + R() * 0.25f);
                return v;
            }

            v.startFrequency = Mathf.Clamp(v.startFrequency * (1.0f + R() * 0.12f), 0.01f, 1.0f);
            v.attackTime = Mathf.Clamp01(v.attackTime * (1.0f + R() * 0.15f));
            v.decayTime = Mathf.Clamp(v.decayTime * (1.0f + R() * 0.15f), 0.05f, 1.0f);
            if (v.lpCutoffFrequency < 1.0f)
            {
                v.lpCutoffFrequency = Mathf.Clamp01(v.lpCutoffFrequency * (1.0f + R() * 0.12f));
            }
            return v;
        }

        public void Randomize()
        {
            if (synthMode == SynthMode.Modern)
            {
                RandomizeModern();
                return;
            }

            System.Random rand = new System.Random();
            Func<float> GetRandom = () => (float)rand.NextDouble();
            Func<bool> GetRandomBool = () => rand.Next(0, 2) == 1;

            waveType = (WaveType)rand.Next(0, 4);

            attackTime = Mathf.Pow(GetRandom() * 2f - 1f, 4);
            sustainTime = Mathf.Pow(GetRandom() * 2f - 1f, 2);
            sustainPunch = Mathf.Pow(GetRandom() * 0.8f, 2);
            decayTime = GetRandom();

            startFrequency = (GetRandomBool()) ? Mathf.Pow(GetRandom() * 2f - 1f, 2) : (Mathf.Pow(GetRandom() * 0.5f, 3) + 0.5f);
            minFrequencyCutoff = 0.0f;

            slide = Mathf.Pow(GetRandom() * 2f - 1f, 3);
            deltaSlide = Mathf.Pow(GetRandom() * 2f - 1f, 3);

            depth = Mathf.Pow(GetRandom() * 2f - 1f, 3);
            speed = GetRandom() * 2f - 1f;

            frequencyMult = GetRandom() * 2f - 1f;
            changeSpeed = GetRandom() * 2f - 1f;

            dutyCycle = GetRandom() * 2f - 1f;
            dutySweep = Mathf.Pow(GetRandom() * 2f - 1f, 3);

            rate = GetRandom() * 2f - 1f;

            offset = Mathf.Pow(GetRandom() * 2f - 1f, 3);
            flangerSweep = Mathf.Pow(GetRandom() * 2f - 1f, 3);

            lpCutoffFrequency = 1f - Mathf.Pow(GetRandom(), 3);
            lpCutoffSweep = Mathf.Pow(GetRandom() * 2f - 1f, 3);
            resonance = GetRandom() * 2f - 1f;

            hpCutoffFrequency = Mathf.Pow(GetRandom(), 5);
            hpCutoffSweep = Mathf.Pow(GetRandom() * 2f - 1f, 5);

            // Randomize LFO sometimes
            if (GetRandom() < 0.4f)
            {
                lfoTarget = (LfoTarget)rand.Next(1, 5);
                lfoWaveform = (LfoWaveform)rand.Next(0, 4);
                lfoSpeed = GetRandom() * 0.8f;
                lfoDepth = GetRandom() * 0.8f;
            }
            else
            {
                lfoTarget = LfoTarget.None;
                lfoSpeed = 0.0f;
                lfoDepth = 0.0f;
            }

            delay = 0.0f;

            if (attackTime + sustainTime + decayTime < 0.2f)
            {
                sustainTime = 0.2f + GetRandom() * 0.3f;
                decayTime = 0.2f + GetRandom() * 0.3f;
            }

            if ((startFrequency > 0.7f && slide > 0.2f) || (startFrequency < 0.2f && slide < -0.05f))
            {
                slide = -slide;
            }

            if (lpCutoffFrequency < 0.1f && lpCutoffSweep < -0.05f)
            {
                lpCutoffSweep = -lpCutoffSweep;
            }
        }

        public void RandomizeModern()
        {
            System.Random rand = new System.Random();
            Func<float> R = () => (float)rand.NextDouble();

            modernWaveType = (ModernWaveType)rand.Next(0, 8);
            modernPitchHz = Mathf.Lerp(65f, 1200f, R() * R());
            modernPitchSlideSemitones = (R() < 0.5f) ? (R() * 24f - 12f) : 0f;
            modernPitchSlideTime = 0.06f + R() * 0.4f;

            modernAttack = 0.002f + Mathf.Pow(R(), 3f) * 0.6f;
            modernDecay = 0.08f + R() * 1.1f;
            modernSustain = (R() < 0.4f) ? R() * 0.6f : 0f;
            modernRelease = 0.08f + R() * 0.9f;

            fmRatio = (R() < 0.5f) ? (float)rand.Next(1, 5) : (0.5f + R() * 4.5f);
            fmDepth = R() * 5.0f;
            fmDecay = 0.05f + R() * 0.8f;

            formantVowel = R();
            formantShift = 0.75f + R() * 0.6f;

            unisonVoices = rand.Next(1, 5);
            unisonDetune = R() * 0.6f;

            modernFilterType = (ModernFilterType)rand.Next(0, 3);
            modernFilterCutoff = 250f + Mathf.Pow(R(), 2f) * 12000f;
            modernFilterResonance = 0.7f + R() * 4.0f;
            modernFilterEnvAmount = (R() * 2f - 1f) * 0.6f;

            warmth = R() * 0.5f;
            chorusMix = (R() < 0.5f) ? R() * 0.5f : 0f;
            reverbMix = 0.1f + R() * 0.55f;
            reverbSize = 0.25f + R() * 0.65f;

            if (R() < 0.35f)
            {
                lfoTarget = (LfoTarget)rand.Next(1, 5);
                if (lfoTarget == LfoTarget.DutyCycle) lfoTarget = LfoTarget.Cutoff;
                lfoWaveform = (LfoWaveform)rand.Next(0, 2);
                lfoSpeed = 0.1f + R() * 0.5f;
                lfoDepth = 0.15f + R() * 0.5f;
            }
            else
            {
                lfoTarget = LfoTarget.None;
                lfoSpeed = 0f;
                lfoDepth = 0f;
            }
        }
    }

    [Serializable]
    public class CompositeSound
    {
        public SoundParameters baseSound = new SoundParameters();
        public List<SoundParameters> layers = new List<SoundParameters>();

        public CompositeSound Clone()
        {
            var clone = new CompositeSound
            {
                baseSound = this.baseSound.Clone(),
                layers = new List<SoundParameters>()
            };

            if (this.layers != null)
            {
                foreach (var layer in this.layers)
                {
                    clone.layers.Add(layer.Clone());
                }
            }

            return clone;
        }

        /// <summary>
        /// Creates a subtle procedural variation across all layers for runtime audio variance.
        /// </summary>
        public CompositeSound CreateVariation(float jitter = 0.1f)
        {
            var variation = new CompositeSound
            {
                baseSound = this.baseSound.CreateVariation(jitter),
                layers = new List<SoundParameters>()
            };

            if (this.layers != null)
            {
                foreach (var layer in this.layers)
                {
                    variation.layers.Add(layer.CreateVariation(jitter));
                }
            }

            return variation;
        }
    }

    [Serializable]
    public class SoundPack
    {
        public List<CompositeSound> sounds = new List<CompositeSound>();
    }
}
