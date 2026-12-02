using System;
using UnityEngine;

namespace RetroSoundSynthesizer.Runtime
{
    /// <summary>
    /// High-resolution modern procedural synthesizer supporting anti-aliased PolyBLEP oscillators,
    /// FM synthesis, dual-formant vocal/cozy synthesis, unison detuning, pink/white noise,
    /// oversampled State-Variable Filter, soft saturation, chorus, and Schroeder reverb.
    /// </summary>
    public static class ModernSynthEngine
    {
        private const int SAMPLE_RATE = 44100;
        private const float TWO_PI = 6.28318530718f;

        public static float[] Synthesize(SoundParameters p, bool stereo = false)
        {
            if (p == null) return new float[0];

            // Mini-Sequencer (2 to 8 notes)
            if (p.useSequencer && p.sequencerNotes != null && p.sequencerNotes.Count >= 2)
            {
                return SynthesizeSequencer(p, stereo);
            }

            System.Random rand = new System.Random(1337);

            float attackSec = Mathf.Max(0.001f, p.modernAttack);
            float decaySec = Mathf.Max(0.01f, p.modernDecay);
            float releaseSec = Mathf.Max(0.01f, p.modernRelease);
            float sustainLevel = Mathf.Clamp01(p.modernSustain);

            // Hold sustain briefly if sustain > 0 so it has audible body
            float sustainHoldSec = sustainLevel > 0.001f ? 0.12f : 0.0f;
            float dryDurationSec = attackSec + decaySec + sustainHoldSec + releaseSec;
            float delayTailSec = (p.delayMix > 0.01f) ? Mathf.Min(2.5f, p.delayTimeSec * (1.2f + p.delayFeedback * 3.5f)) : 0.0f;
            float reverbTailSec = (p.reverbMix > 0.01f) ? (0.35f + p.reverbSize * 1.85f) : 0.0f;

            int drySamples = Mathf.CeilToInt(dryDurationSec * SAMPLE_RATE);
            int totalSamples = Mathf.CeilToInt((dryDurationSec + Mathf.Max(delayTailSec, reverbTailSec)) * SAMPLE_RATE);
            if (totalSamples < 64) totalSamples = 64;

            float[] buffer = new float[totalSamples];

            // Unison setup (1 to 5 voices)
            int voices = Mathf.Clamp(p.unisonVoices, 1, 5);
            float[] voicePhases = new float[voices];
            float[] modPhases = new float[voices];
            float[] voiceDetuneRatios = new float[voices];

            for (int v = 0; v < voices; v++)
            {
                voicePhases[v] = (voices > 1) ? (float)rand.NextDouble() : 0f;
                modPhases[v] = 0f;
                if (voices == 1)
                {
                    voiceDetuneRatios[v] = 1.0f;
                }
                else
                {
                    float spread = ((float)v / (voices - 1)) * 2.0f - 1.0f; // -1 to +1
                    float cents = spread * p.unisonDetune * 45.0f;
                    voiceDetuneRatios[v] = Mathf.Pow(2.0f, cents / 1200.0f);
                }
            }
            float voiceGainScale = 1.0f / Mathf.Sqrt(voices);

            // Pink noise state (Paul Kellet's filter)
            float b0 = 0f, b1 = 0f, b2 = 0f, b3 = 0f, b4 = 0f, b5 = 0f, b6 = 0f;

            // Karplus-Strong physical string buffer
            float[] ksBuffer = null;
            int ksLen = 0;
            int ksPos = 0;
            if (p.modernWaveType == ModernWaveType.KarplusStrong)
            {
                ksLen = Mathf.Clamp(Mathf.RoundToInt(SAMPLE_RATE / Mathf.Max(20f, p.modernPitchHz)), 12, 4096);
                ksBuffer = new float[ksLen];
                float prev = 0f;
                for (int k = 0; k < ksLen; k++)
                {
                    float white = (float)(rand.NextDouble() * 2.0 - 1.0);
                    // Slightly softened pluck excitation
                    prev = prev * 0.35f + white * 0.65f;
                    ksBuffer[k] = prev;
                }
            }

            // Main State-Variable Filter (2x oversampled for stability at high frequencies)
            float svfLow = 0f, svfBand = 0f;

            // Dual Formant Filters (F1 & F2)
            float f1Low = 0f, f1Band = 0f;
            float f2Low = 0f, f2Band = 0f;

            // LFO state
            float lfoPhase = 0f;
            float lfoHz = 0.2f + p.lfoSpeed * p.lfoSpeed * 18.0f;

            // Sub-Oscillator & Osc B state
            float subPhase = 0f;
            float oscBPhase = 0f;
            float oscBModPhase = 0f;
            float oscBPinkB0 = 0f, oscBPinkB1 = 0f, oscBPinkB2 = 0f;

            // Micro-Transient Attack state (2-pole bandpass resonator)
            float transLow = 0f, transBand = 0f;
            float transDecayTau = Mathf.Max(0.002f, p.transientSnapMs * 0.001f);
            float transF = 2.0f * Mathf.Sin(Mathf.PI * Mathf.Min(p.transientToneHz / SAMPLE_RATE * 0.5f, 0.45f));

            // Damped Feedback Delay line (up to 1.0s)
            int delayBufSize = SAMPLE_RATE;
            float[] delayBuf = (p.delayMix > 0.01f) ? new float[delayBufSize] : null;
            int delayWritePos = 0;
            int delayTapSamples = Mathf.Clamp(Mathf.RoundToInt(p.delayTimeSec * SAMPLE_RATE), 64, delayBufSize - 1);
            float delayLpState = 0f;

            // 3-Band Biquad EQ (Low Shelf 120Hz, Mid Peak 1000Hz, High Shelf 6000Hz)
            bool eqActive = Mathf.Abs(p.eqLowDb) > 0.05f || Mathf.Abs(p.eqMidDb) > 0.05f || Mathf.Abs(p.eqHighDb) > 0.05f;
            Biquad eqLow = Biquad.CreateLowShelf(SAMPLE_RATE, 120f, 0.707f, p.eqLowDb);
            Biquad eqMid = Biquad.CreatePeak(SAMPLE_RATE, 1000f, 1.0f, p.eqMidDb);
            Biquad eqHigh = Biquad.CreateHighShelf(SAMPLE_RATE, 6000f, 0.707f, p.eqHighDb);

            // Soft Output Compressor state
            float compEnv = 0f;
            float compAttackCoef = Mathf.Exp(-1.0f / (0.005f * SAMPLE_RATE));
            float compReleaseCoef = Mathf.Exp(-1.0f / (0.080f * SAMPLE_RATE));

            // Chorus delay line (max 40ms)
            int chorusBufSize = 2048;
            float[] chorusBuf = new float[chorusBufSize];
            int chorusWritePos = 0;
            float chorusLfoPhase = 0f;

            // Schroeder Reverb (4 damped comb filters + 2 allpass filters)
            float sizeScale = 0.55f + p.reverbSize * 0.65f;
            int[] combLengths = {
                Mathf.RoundToInt(1557 * sizeScale),
                Mathf.RoundToInt(1617 * sizeScale),
                Mathf.RoundToInt(1491 * sizeScale),
                Mathf.RoundToInt(1422 * sizeScale)
            };
            float[][] combBuffers = new float[4][];
            int[] combIndices = new int[4];
            float[] combFilterStore = new float[4];
            for (int c = 0; c < 4; c++) combBuffers[c] = new float[combLengths[c]];

            int[] allpassLengths = { 225, 556 };
            float[][] allpassBuffers = new float[2][];
            int[] allpassIndices = new int[2];
            for (int a = 0; a < 2; a++) allpassBuffers[a] = new float[allpassLengths[a]];

            float reverbFeedback = 0.68f + p.reverbSize * 0.24f;
            float reverbDamp = 0.35f;

            // Master gain curve
            float masterGain = p.masterGain * 1.4f;
            float invSampleRate = 1.0f / SAMPLE_RATE;

            // Saturation drive
            float satDrive = 1.0f + p.warmth * 3.5f;
            float satNorm = 1.0f / (float)Math.Tanh(satDrive);

            for (int i = 0; i < totalSamples; i++)
            {
                float t = i * invSampleRate;

                // 1. Exponential ADSR Envelope
                float env = 0f;
                if (i < drySamples)
                {
                    if (t < attackSec)
                    {
                        float normA = t / attackSec;
                        env = 0.5f - 0.5f * Mathf.Cos(Mathf.PI * normA);
                    }
                    else if (t < attackSec + decaySec)
                    {
                        float normD = (t - attackSec) / decaySec;
                        float expD = Mathf.Exp(-4.5f * normD);
                        env = sustainLevel + (1.0f - sustainLevel) * expD;
                    }
                    else if (t < attackSec + decaySec + sustainHoldSec)
                    {
                        env = sustainLevel;
                    }
                    else
                    {
                        float tRel = t - (attackSec + decaySec + sustainHoldSec);
                        float normR = Mathf.Clamp01(tRel / releaseSec);
                        env = sustainLevel * Mathf.Exp(-5.5f * normR);
                    }
                }

                // 2. LFO
                float lfoVal = 0f;
                if (p.lfoTarget != LfoTarget.None && p.lfoDepth > 0.001f)
                {
                    lfoPhase += lfoHz * invSampleRate;
                    if (lfoPhase >= 1.0f) lfoPhase -= 1.0f;
                    switch (p.lfoWaveform)
                    {
                        case LfoWaveform.Sine:
                            lfoVal = Mathf.Sin(lfoPhase * TWO_PI);
                            break;
                        case LfoWaveform.Triangle:
                            lfoVal = Mathf.Abs(lfoPhase * 2.0f - 1.0f) * 2.0f - 1.0f;
                            break;
                        case LfoWaveform.Square:
                            lfoVal = lfoPhase < 0.5f ? 1.0f : -1.0f;
                            break;
                        case LfoWaveform.Sawtooth:
                            lfoVal = lfoPhase * 2.0f - 1.0f;
                            break;
                    }
                }

                // 3. Pitch Envelope (semitone glide)
                float pitchSlideProgress = Mathf.Clamp01(t / Mathf.Max(0.01f, p.modernPitchSlideTime));
                float curvedSlide = 1.0f - Mathf.Exp(-4.0f * pitchSlideProgress);
                float semitoneOffset = p.modernPitchSlideSemitones * curvedSlide;
                if (p.lfoTarget == LfoTarget.Pitch && p.lfoDepth > 0f)
                {
                    semitoneOffset += lfoVal * p.lfoDepth * 4.0f;
                }
                float baseFreq = Mathf.Clamp(p.modernPitchHz * Mathf.Pow(2.0f, semitoneOffset / 12.0f), 20f, 16000f);

                // 4. Oscillator Synthesis (only compute while envelope is active)
                float drySample = 0f;
                if (env > 0.00005f)
                {
                    if (p.modernWaveType == ModernWaveType.WhiteNoise)
                    {
                        drySample = (float)(rand.NextDouble() * 2.0 - 1.0);
                    }
                    else if (p.modernWaveType == ModernWaveType.PinkNoise)
                    {
                        float white = (float)(rand.NextDouble() * 2.0 - 1.0);
                        b0 = 0.99886f * b0 + white * 0.0555179f;
                        b1 = 0.99332f * b1 + white * 0.0750759f;
                        b2 = 0.96900f * b2 + white * 0.1538520f;
                        b3 = 0.86650f * b3 + white * 0.3104856f;
                        b4 = 0.55000f * b4 + white * 0.5329522f;
                        b5 = -0.7616f * b5 - white * 0.0168980f;
                        drySample = (b0 + b1 + b2 + b3 + b4 + b5 + b6 + white * 0.5362f) * 0.14f;
                        b6 = white * 0.115926f;
                    }
                    else if (p.modernWaveType == ModernWaveType.KarplusStrong && ksBuffer != null)
                    {
                        float ksOut = ksBuffer[ksPos];
                        int nextIdx = (ksPos + 1) % ksLen;
                        float avg = 0.5f * (ksOut + ksBuffer[nextIdx]);
                        float decayFactor = 0.996f - p.ksDamping * 0.04f;
                        ksBuffer[ksPos] = avg * decayFactor;
                        ksPos = nextIdx;
                        drySample = ksOut;
                    }
                    else
                    {
                        float fmEnv = Mathf.Exp(-t / Mathf.Max(0.01f, p.fmDecay));
                        float activeFmIndex = p.fmDepth * fmEnv;

                        for (int v = 0; v < voices; v++)
                        {
                            float freq = baseFreq * voiceDetuneRatios[v];
                            float dt = freq * invSampleRate;

                            voicePhases[v] += dt;
                            if (voicePhases[v] >= 1.0f) voicePhases[v] -= 1.0f;
                            float ph = voicePhases[v];

                            float vSample = 0f;
                            switch (p.modernWaveType)
                            {
                                case ModernWaveType.SmoothSine:
                                    vSample = Mathf.Sin(ph * TWO_PI);
                                    break;

                                case ModernWaveType.PolyBLEPSaw:
                                    vSample = (2.0f * ph - 1.0f) - PolyBLEP(ph, dt);
                                    break;

                                case ModernWaveType.PolyBLEPSquare:
                                    vSample = (ph < 0.5f ? 1.0f : -1.0f);
                                    vSample += PolyBLEP(ph, dt);
                                    vSample -= PolyBLEP((ph + 0.5f) % 1.0f, dt);
                                    break;

                                case ModernWaveType.Triangle:
                                    vSample = 1.0f - 4.0f * Mathf.Abs(Mathf.Round(ph - 0.25f) - (ph - 0.25f));
                                    break;

                                case ModernWaveType.FM_Bell:
                                    float modDt = freq * p.fmRatio * invSampleRate;
                                    modPhases[v] += modDt;
                                    if (modPhases[v] >= 1.0f) modPhases[v] -= 1.0f;
                                    float modSig = Mathf.Sin(modPhases[v] * TWO_PI) * activeFmIndex;
                                    vSample = Mathf.Sin(ph * TWO_PI + modSig);
                                    break;

                                case ModernWaveType.FormantVoice:
                                    // Warm sawtooth-pulse hybrid excitation for rich formant harmonics
                                    float saw = (2.0f * ph - 1.0f) - PolyBLEP(ph, dt);
                                    float sineFund = Mathf.Sin(ph * TWO_PI);
                                    vSample = saw * 0.65f + sineFund * 0.35f;
                                    break;
                            }

                            drySample += vSample;
                        }
                        drySample *= voiceGainScale;
                    }

                    // Dual Formant Filter (for FormantVoice)
                    if (p.modernWaveType == ModernWaveType.FormantVoice)
                    {
                        GetFormantFrequencies(p.formantVowel, out float f1Hz, out float f2Hz);
                        f1Hz = Mathf.Clamp(f1Hz * p.formantShift, 150f, 3500f);
                        f2Hz = Mathf.Clamp(f2Hz * p.formantShift, 400f, 5500f);

                        float f1F = 2.0f * Mathf.Sin(Mathf.PI * Mathf.Min(f1Hz * invSampleRate * 0.5f, 0.45f));
                        float f2F = 2.0f * Mathf.Sin(Mathf.PI * Mathf.Min(f2Hz * invSampleRate * 0.5f, 0.45f));
                        float qFormant = 0.14f; // Warm vocal Q damping

                        float outF1 = 0f, outF2 = 0f;
                        for (int os = 0; os < 2; os++)
                        {
                            f1Low += f1F * f1Band;
                            float f1High = drySample - f1Low - qFormant * f1Band;
                            f1Band += f1F * f1High;
                            outF1 = f1Band;

                            f2Low += f2F * f2Band;
                            float f2High = drySample - f2Low - qFormant * f2Band;
                            f2Band += f2F * f2High;
                            outF2 = f2Band;
                        }
                        drySample = (outF1 * 0.7f + outF2 * 0.45f) * 0.65f;
                    }

                    // 4b. Dual Oscillator B Mix
                    if (p.useOscB && p.oscBMix > 0.001f)
                    {
                        float oscBFreq = Mathf.Clamp(baseFreq * Mathf.Pow(2.0f, p.oscBDetuneSemitones / 12.0f), 20f, 16000f);
                        float oscBDt = oscBFreq * invSampleRate;
                        oscBPhase += oscBDt;
                        if (oscBPhase >= 1.0f) oscBPhase -= 1.0f;

                        float oscBSample = 0f;
                        switch (p.oscBWaveType)
                        {
                            case ModernWaveType.SmoothSine:
                                oscBSample = Mathf.Sin(oscBPhase * TWO_PI);
                                break;
                            case ModernWaveType.PolyBLEPSaw:
                                oscBSample = (2.0f * oscBPhase - 1.0f) - PolyBLEP(oscBPhase, oscBDt);
                                break;
                            case ModernWaveType.PolyBLEPSquare:
                                oscBSample = (oscBPhase < 0.5f ? 1.0f : -1.0f) + PolyBLEP(oscBPhase, oscBDt) - PolyBLEP((oscBPhase + 0.5f) % 1.0f, oscBDt);
                                break;
                            case ModernWaveType.Triangle:
                                oscBSample = 1.0f - 4.0f * Mathf.Abs(Mathf.Round(oscBPhase - 0.25f) - (oscBPhase - 0.25f));
                                break;
                            case ModernWaveType.FM_Bell:
                                float modBDt = oscBFreq * p.fmRatio * invSampleRate;
                                oscBModPhase += modBDt;
                                if (oscBModPhase >= 1.0f) oscBModPhase -= 1.0f;
                                float fmEnvB = Mathf.Exp(-t / Mathf.Max(0.01f, p.fmDecay));
                                oscBSample = Mathf.Sin(oscBPhase * TWO_PI + Mathf.Sin(oscBModPhase * TWO_PI) * p.fmDepth * fmEnvB);
                                break;
                            case ModernWaveType.WhiteNoise:
                                oscBSample = (float)(rand.NextDouble() * 2.0 - 1.0);
                                break;
                            case ModernWaveType.PinkNoise:
                            default:
                                float wB = (float)(rand.NextDouble() * 2.0 - 1.0);
                                oscBPinkB0 = 0.99765f * oscBPinkB0 + wB * 0.0990460f;
                                oscBPinkB1 = 0.96300f * oscBPinkB1 + wB * 0.2965164f;
                                oscBPinkB2 = 0.57000f * oscBPinkB2 + wB * 1.0526913f;
                                oscBSample = (oscBPinkB0 + oscBPinkB1 + oscBPinkB2 + wB * 0.1848f) * 0.22f;
                                break;
                        }
                        drySample = Mathf.Lerp(drySample, oscBSample, p.oscBMix);
                    }

                    // 4c. Sub-Oscillator (-1 or -2 Octaves)
                    if (p.subOscMix > 0.001f)
                    {
                        float subFreq = Mathf.Max(20f, baseFreq / (1 << Mathf.Clamp(p.subOscOctave, 1, 2)));
                        subPhase += subFreq * invSampleRate;
                        if (subPhase >= 1.0f) subPhase -= 1.0f;
                        float subSample = (p.subOscType == SubOscWaveType.Sine)
                            ? Mathf.Sin(subPhase * TWO_PI)
                            : 1.0f - 4.0f * Mathf.Abs(Mathf.Round(subPhase - 0.25f) - (subPhase - 0.25f));
                        drySample += subSample * p.subOscMix * 0.7f;
                    }

                    // 5. Main Resonant State-Variable Filter (2x oversampled)
                    float cutoffHz = p.modernFilterCutoff;
                    if (Mathf.Abs(p.modernFilterEnvAmount) > 0.001f)
                    {
                        float envMult = Mathf.Pow(2.0f, p.modernFilterEnvAmount * env * 4.5f);
                        cutoffHz *= envMult;
                    }
                    if (p.lfoTarget == LfoTarget.Cutoff && p.lfoDepth > 0f)
                    {
                        cutoffHz *= Mathf.Pow(2.0f, lfoVal * p.lfoDepth * 2.5f);
                    }
                    cutoffHz = Mathf.Clamp(cutoffHz, 30f, 18500f);

                    float svfF = 2.0f * Mathf.Sin(Mathf.PI * Mathf.Min(cutoffHz * invSampleRate * 0.5f, 0.45f));
                    float svfQ = 1.0f / Mathf.Clamp(p.modernFilterResonance, 0.5f, 10.0f);

                    float filtered = 0f;
                    for (int os = 0; os < 2; os++)
                    {
                        svfLow += svfF * svfBand;
                        float svfHigh = drySample - svfLow - svfQ * svfBand;
                        svfBand += svfF * svfHigh;

                        switch (p.modernFilterType)
                        {
                            case ModernFilterType.LowPass: filtered = svfLow; break;
                            case ModernFilterType.BandPass: filtered = svfBand; break;
                            case ModernFilterType.HighPass: filtered = svfHigh; break;
                        }
                    }
                    drySample = filtered;

                    // Apply envelope & LFO volume
                    float activeEnv = env;
                    if (p.lfoTarget == LfoTarget.Volume && p.lfoDepth > 0f)
                    {
                        activeEnv *= Mathf.Clamp01(1.0f - (lfoVal + 1.0f) * 0.5f * p.lfoDepth * 0.8f);
                    }
                    drySample *= activeEnv;

                    // 5b. Micro-Transient Attack Click / Snap
                    if (p.transientAmount > 0.001f && t < transDecayTau * 5.0f)
                    {
                        float transEnv = Mathf.Exp(-t / transDecayTau);
                        float transNoise = (float)(rand.NextDouble() * 2.0 - 1.0);
                        float transOut = 0f;
                        for (int os = 0; os < 2; os++)
                        {
                            transLow += transF * transBand;
                            float transHigh = transNoise - transLow - 0.35f * transBand;
                            transBand += transF * transHigh;
                            transOut = transBand;
                        }
                        drySample += transOut * transEnv * p.transientAmount * 1.35f;
                    }

                    // Warmth (tanh soft saturation)
                    if (p.warmth > 0.01f)
                    {
                        drySample = (float)Math.Tanh(drySample * satDrive) * satNorm;
                    }
                }

                // 6. Chorus Effect
                float processed = drySample;
                if (p.chorusMix > 0.01f)
                {
                    chorusBuf[chorusWritePos] = drySample;
                    chorusLfoPhase += 0.85f * invSampleRate;
                    if (chorusLfoPhase >= 1.0f) chorusLfoPhase -= 1.0f;

                    float modDelaySamples = 480.0f + Mathf.Sin(chorusLfoPhase * TWO_PI) * 180.0f;
                    float readPos = chorusWritePos - modDelaySamples;
                    if (readPos < 0) readPos += chorusBufSize;

                    int idx0 = (int)readPos % chorusBufSize;
                    int idx1 = (idx0 + 1) % chorusBufSize;
                    float frac = readPos - (int)readPos;
                    float delayed = Mathf.Lerp(chorusBuf[idx0], chorusBuf[idx1], frac);

                    processed = Mathf.Lerp(drySample, (drySample + delayed) * 0.7f, p.chorusMix);
                    chorusWritePos = (chorusWritePos + 1) % chorusBufSize;
                }

                // 6b. Damped Feedback Delay
                if (delayBuf != null && p.delayMix > 0.01f)
                {
                    int readIdx = delayWritePos - delayTapSamples;
                    if (readIdx < 0) readIdx += delayBufSize;
                    float delayed = delayBuf[readIdx];
                    delayLpState = delayed * (1.0f - p.delayDamping * 0.7f) + delayLpState * (p.delayDamping * 0.7f);
                    delayBuf[delayWritePos] = processed + delayLpState * Mathf.Clamp(p.delayFeedback, 0f, 0.85f);
                    delayWritePos = (delayWritePos + 1) % delayBufSize;
                    processed = processed + delayed * p.delayMix;
                }

                // 7. Schroeder Reverb (4 parallel damped combs + 2 series allpass)
                if (p.reverbMix > 0.01f)
                {
                    float revInput = processed * 0.35f;
                    float combSum = 0f;
                    for (int c = 0; c < 4; c++)
                    {
                        int cIdx = combIndices[c];
                        float output = combBuffers[c][cIdx];
                        combFilterStore[c] = output * (1.0f - reverbDamp) + combFilterStore[c] * reverbDamp;
                        combBuffers[c][cIdx] = revInput + combFilterStore[c] * reverbFeedback;
                        combIndices[c] = (cIdx + 1) % combLengths[c];
                        combSum += output;
                    }

                    float revOut = combSum * 0.25f;
                    for (int a = 0; a < 2; a++)
                    {
                        int aIdx = allpassIndices[a];
                        float bufOut = allpassBuffers[a][aIdx];
                        float newOut = -revOut + bufOut;
                        allpassBuffers[a][aIdx] = revOut + bufOut * 0.5f;
                        allpassIndices[a] = (aIdx + 1) % allpassLengths[a];
                        revOut = newOut;
                    }

                    processed = processed * (1.0f - p.reverbMix * 0.5f) + revOut * p.reverbMix;
                }

                // 8. 3-Band Parametric EQ
                if (eqActive)
                {
                    processed = eqLow.Process(processed);
                    processed = eqMid.Process(processed);
                    processed = eqHigh.Process(processed);
                }

                // 9. Soft Output Compressor
                if (p.compressorAmount > 0.01f)
                {
                    float absIn = Mathf.Abs(processed);
                    compEnv = (absIn > compEnv)
                        ? compAttackCoef * compEnv + (1.0f - compAttackCoef) * absIn
                        : compReleaseCoef * compEnv + (1.0f - compReleaseCoef) * absIn;

                    float thresh = Mathf.Lerp(0.75f, 0.22f, p.compressorAmount);
                    float ratio = 1.0f + p.compressorAmount * 5.0f;
                    float gain = 1.0f;
                    if (compEnv > thresh)
                    {
                        float over = compEnv / thresh;
                        float compressed = Mathf.Pow(over, 1.0f / ratio);
                        gain = compressed / over;
                    }
                    float makeup = 1.0f + p.compressorAmount * 0.65f;
                    processed *= gain * makeup;
                }

                float finalSample = processed * masterGain;
                // Gentle safety soft-limiter
                if (finalSample > 0.98f || finalSample < -0.98f)
                {
                    finalSample = (float)Math.Tanh(finalSample);
                }

                buffer[i] = finalSample;
            }

            // Smooth 64-sample fade-out at the very end to prevent clicks
            int fadeLen = Mathf.Min(64, totalSamples);
            for (int f = 0; f < fadeLen; f++)
            {
                int idx = totalSamples - 1 - f;
                buffer[idx] *= (float)f / fadeLen;
            }

            if (p.loopable)
            {
                buffer = ApplyLoopCrossfade(buffer, p.loopCrossfadeSec);
            }

            if (!stereo)
            {
                return buffer;
            }

            return ConvertMonoToWideStereo(buffer, p.pan, p.stereoWidth);
        }

        private static float[] ApplyLoopCrossfade(float[] mono, float crossfadeSec)
        {
            int cfSamples = Mathf.RoundToInt(crossfadeSec * SAMPLE_RATE);
            if (cfSamples < 32 || mono.Length <= cfSamples * 2) return mono;

            int loopLen = mono.Length - cfSamples;
            float[] looped = new float[loopLen];
            Array.Copy(mono, looped, loopLen);

            for (int i = 0; i < cfSamples; i++)
            {
                float t = (float)i / cfSamples;
                float fadeIn = 0.5f - 0.5f * Mathf.Cos(Mathf.PI * t);
                float fadeOut = 1.0f - fadeIn;
                looped[i] = looped[i] * fadeIn + mono[loopLen + i] * fadeOut;
            }
            return looped;
        }

        private static float[] ConvertMonoToWideStereo(float[] mono, float pan, float stereoWidth)
        {
            int len = mono.Length;
            float[] stereo = new float[len * 2];

            // Haas-style subtle micro-delay + allpass decorrelation for true stereo width
            int widthDelaySamples = Mathf.RoundToInt(stereoWidth * 360f); // up to ~8ms
            float panNorm = (Mathf.Clamp(pan, -1f, 1f) + 1f) * 0.5f;
            float leftGain = Mathf.Cos(panNorm * Mathf.PI * 0.5f);
            float rightGain = Mathf.Sin(panNorm * Mathf.PI * 0.5f);

            for (int i = 0; i < len; i++)
            {
                float dry = mono[i];
                float delayed = (i >= widthDelaySamples) ? mono[i - widthDelaySamples] : 0f;

                float mid = dry;
                float side = (dry - delayed) * 0.5f * stereoWidth;

                float l = (mid + side) * leftGain;
                float r = (mid - side) * rightGain;

                stereo[i * 2] = Mathf.Clamp(l, -1f, 1f);
                stereo[i * 2 + 1] = Mathf.Clamp(r, -1f, 1f);
            }
            return stereo;
        }

        private static float[] SynthesizeSequencer(SoundParameters p, bool stereo)
        {
            int channels = stereo ? 2 : 1;
            int stepCount = Mathf.Min(8, p.sequencerNotes.Count);
            int stepSamples = Mathf.Max(64, Mathf.RoundToInt(p.sequencerStepSec * SAMPLE_RATE));

            float[][] noteBuffers = new float[stepCount][];
            int maxSamples = 0;

            for (int s = 0; s < stepCount; s++)
            {
                SoundParameters noteParams = p.Clone();
                noteParams.useSequencer = false;
                noteParams.loopable = false;
                noteParams.modernPitchHz = Mathf.Clamp(p.modernPitchHz * Mathf.Pow(2f, p.sequencerNotes[s] / 12f), 20f, 3000f);

                // Subtle vowel variation per syllable for FormantVoice (Animalese feel)
                if (noteParams.modernWaveType == ModernWaveType.FormantVoice)
                {
                    noteParams.formantVowel = Mathf.Repeat(p.formantVowel + s * 0.23f, 1.0f);
                }

                noteBuffers[s] = Synthesize(noteParams, stereo);
                int totalLen = s * stepSamples * channels + noteBuffers[s].Length;
                if (totalLen > maxSamples) maxSamples = totalLen;
            }

            float[] mixed = new float[maxSamples];
            for (int s = 0; s < stepCount; s++)
            {
                int offset = s * stepSamples * channels;
                float[] nb = noteBuffers[s];
                for (int i = 0; i < nb.Length; i++)
                {
                    if (offset + i < mixed.Length)
                    {
                        mixed[offset + i] += nb[i];
                    }
                }
            }

            float maxPeak = 0f;
            for (int i = 0; i < mixed.Length; i++)
            {
                float a = Mathf.Abs(mixed[i]);
                if (a > maxPeak) maxPeak = a;
            }
            if (maxPeak > 0.95f)
            {
                float scale = 0.95f / maxPeak;
                for (int i = 0; i < mixed.Length; i++) mixed[i] *= scale;
            }

            return mixed;
        }

        private static float PolyBLEP(float t, float dt)
        {
            if (t < dt)
            {
                t /= dt;
                return t + t - t * t - 1.0f;
            }
            if (t > 1.0f - dt)
            {
                t = (t - 1.0f) / dt;
                return t * t + t + t + 1.0f;
            }
            return 0.0f;
        }

        private static void GetFormantFrequencies(float vowel, out float f1, out float f2)
        {
            // Morphs smoothly across vowels: oo (0.0) -> oh (0.25) -> ah (0.5) -> eh (0.75) -> ee (1.0)
            float v = Mathf.Clamp01(vowel) * 4.0f;
            int idx = Mathf.Min(3, (int)v);
            float frac = v - idx;

            float[] f1Table = { 300f, 480f, 730f, 530f, 270f };
            float[] f2Table = { 870f, 820f, 1090f, 1840f, 2290f };

            f1 = Mathf.Lerp(f1Table[idx], f1Table[idx + 1], frac);
            f2 = Mathf.Lerp(f2Table[idx], f2Table[idx + 1], frac);
        }

        public static void GenerateModernPreset(SoundParameters p, string presetName)
        {
            p.synthMode = SynthMode.Modern;
            p.sampleRate = SampleRateOption.Rate44k;
            p.sampleSize = SampleSizeOption.Bit16;
            p.bitCrush = 0;
            p.delay = 0f;
            p.lfoTarget = LfoTarget.None;
            p.lfoSpeed = 0f;
            p.lfoDepth = 0f;
            p.useSequencer = false;
            p.loopable = false;
            p.pan = 0f;
            p.stereoWidth = 0.35f;

            switch (presetName.ToLower())
            {
                // =================================================================
                // COZY / UI / ANIMAL CROSSING STYLE
                // =================================================================
                case "cozy_marimba":
                    p.soundName = "cozy_marimba";
                    p.modernWaveType = ModernWaveType.FM_Bell;
                    p.modernPitchHz = 523.25f; // C5
                    p.modernPitchSlideSemitones = 0f;
                    p.modernPitchSlideTime = 0.1f;
                    p.modernAttack = 0.003f;
                    p.modernDecay = 0.32f;
                    p.modernSustain = 0.0f;
                    p.modernRelease = 0.12f;
                    p.fmRatio = 4.0f;
                    p.fmDepth = 1.6f;
                    p.fmDecay = 0.06f;
                    p.unisonVoices = 1;
                    p.modernFilterType = ModernFilterType.LowPass;
                    p.modernFilterCutoff = 4200f;
                    p.modernFilterResonance = 0.8f;
                    p.modernFilterEnvAmount = 0.2f;
                    p.warmth = 0.2f;
                    p.chorusMix = 0.0f;
                    p.reverbMix = 0.25f;
                    p.reverbSize = 0.35f;
                    break;

                case "ac_chirp":
                    p.soundName = "ac_chirp";
                    p.modernWaveType = ModernWaveType.FormantVoice;
                    p.modernPitchHz = 360f;
                    p.modernPitchSlideSemitones = 5.5f;
                    p.modernPitchSlideTime = 0.08f;
                    p.modernAttack = 0.008f;
                    p.modernDecay = 0.09f;
                    p.modernSustain = 0.0f;
                    p.modernRelease = 0.05f;
                    p.formantVowel = 0.55f;
                    p.formantShift = 1.18f;
                    p.unisonVoices = 1;
                    p.modernFilterType = ModernFilterType.LowPass;
                    p.modernFilterCutoff = 5500f;
                    p.modernFilterResonance = 1.0f;
                    p.modernFilterEnvAmount = 0.15f;
                    p.warmth = 0.15f;
                    p.chorusMix = 0.0f;
                    p.reverbMix = 0.18f;
                    p.reverbSize = 0.3f;
                    break;

                case "ui_pop":
                    p.soundName = "ui_pop";
                    p.modernWaveType = ModernWaveType.SmoothSine;
                    p.modernPitchHz = 320f;
                    p.modernPitchSlideSemitones = 12f;
                    p.modernPitchSlideTime = 0.045f;
                    p.modernAttack = 0.002f;
                    p.modernDecay = 0.065f;
                    p.modernSustain = 0.0f;
                    p.modernRelease = 0.03f;
                    p.unisonVoices = 1;
                    p.modernFilterType = ModernFilterType.LowPass;
                    p.modernFilterCutoff = 7000f;
                    p.modernFilterResonance = 0.7f;
                    p.modernFilterEnvAmount = 0.0f;
                    p.warmth = 0.1f;
                    p.chorusMix = 0.0f;
                    p.reverbMix = 0.15f;
                    p.reverbSize = 0.25f;
                    break;

                case "glass_bell":
                    p.soundName = "glass_bell";
                    p.modernWaveType = ModernWaveType.FM_Bell;
                    p.modernPitchHz = 880f;
                    p.modernPitchSlideSemitones = 0f;
                    p.modernPitchSlideTime = 0.1f;
                    p.modernAttack = 0.002f;
                    p.modernDecay = 0.75f;
                    p.modernSustain = 0.0f;
                    p.modernRelease = 0.25f;
                    p.fmRatio = 3.0f;
                    p.fmDepth = 2.8f;
                    p.fmDecay = 0.22f;
                    p.unisonVoices = 2;
                    p.unisonDetune = 0.08f;
                    p.modernFilterType = ModernFilterType.LowPass;
                    p.modernFilterCutoff = 9500f;
                    p.modernFilterResonance = 0.9f;
                    p.modernFilterEnvAmount = 0.25f;
                    p.warmth = 0.05f;
                    p.chorusMix = 0.2f;
                    p.reverbMix = 0.38f;
                    p.reverbSize = 0.55f;
                    break;

                case "wood_pluck":
                    p.soundName = "wood_pluck";
                    p.modernWaveType = ModernWaveType.PolyBLEPSaw;
                    p.modernPitchHz = 293.66f; // D4
                    p.modernPitchSlideSemitones = -0.3f;
                    p.modernPitchSlideTime = 0.05f;
                    p.modernAttack = 0.002f;
                    p.modernDecay = 0.22f;
                    p.modernSustain = 0.0f;
                    p.modernRelease = 0.08f;
                    p.unisonVoices = 1;
                    p.modernFilterType = ModernFilterType.LowPass;
                    p.modernFilterCutoff = 900f;
                    p.modernFilterResonance = 2.2f;
                    p.modernFilterEnvAmount = 0.65f;
                    p.warmth = 0.25f;
                    p.chorusMix = 0.0f;
                    p.reverbMix = 0.22f;
                    p.reverbSize = 0.35f;
                    break;

                case "acoustic_pluck":
                    p.soundName = "acoustic_pluck";
                    p.modernWaveType = ModernWaveType.KarplusStrong;
                    p.modernPitchHz = 392.0f; // G4
                    p.modernPitchSlideSemitones = 0f;
                    p.modernAttack = 0.001f;
                    p.modernDecay = 0.75f;
                    p.modernSustain = 0.0f;
                    p.modernRelease = 0.2f;
                    p.ksDamping = 0.3f;
                    p.modernFilterType = ModernFilterType.LowPass;
                    p.modernFilterCutoff = 6500f;
                    p.modernFilterResonance = 0.8f;
                    p.modernFilterEnvAmount = 0.1f;
                    p.warmth = 0.2f;
                    p.chorusMix = 0.12f;
                    p.reverbMix = 0.3f;
                    p.reverbSize = 0.45f;
                    break;

                case "animalese_talk":
                    p.soundName = "animalese_talk";
                    p.modernWaveType = ModernWaveType.FormantVoice;
                    p.modernPitchHz = 340f;
                    p.modernPitchSlideSemitones = 3.5f;
                    p.modernPitchSlideTime = 0.06f;
                    p.modernAttack = 0.006f;
                    p.modernDecay = 0.075f;
                    p.modernSustain = 0.0f;
                    p.modernRelease = 0.04f;
                    p.formantVowel = 0.3f;
                    p.formantShift = 1.15f;
                    p.modernFilterType = ModernFilterType.LowPass;
                    p.modernFilterCutoff = 5200f;
                    p.modernFilterResonance = 1.0f;
                    p.warmth = 0.15f;
                    p.reverbMix = 0.15f;
                    p.reverbSize = 0.25f;
                    p.useSequencer = true;
                    p.sequencerStepSec = 0.095f;
                    p.sequencerNotes = new System.Collections.Generic.List<float> { 0f, 3f, 7f, 5f };
                    break;

                // =================================================================
                // HORROR / DARK / CINEMATIC
                // =================================================================
                case "horror_drone":
                    p.soundName = "horror_drone";
                    p.modernWaveType = ModernWaveType.PolyBLEPSaw;
                    p.modernPitchHz = 55f; // A1
                    p.modernPitchSlideSemitones = -1.5f;
                    p.modernPitchSlideTime = 1.8f;
                    p.modernAttack = 0.65f;
                    p.modernDecay = 1.2f;
                    p.modernSustain = 0.65f;
                    p.modernRelease = 1.4f;
                    p.unisonVoices = 5;
                    p.unisonDetune = 0.65f;
                    p.modernFilterType = ModernFilterType.LowPass;
                    p.modernFilterCutoff = 380f;
                    p.modernFilterResonance = 3.2f;
                    p.modernFilterEnvAmount = 0.35f;
                    p.lfoTarget = LfoTarget.Cutoff;
                    p.lfoWaveform = LfoWaveform.Sine;
                    p.lfoSpeed = 0.15f;
                    p.lfoDepth = 0.45f;
                    p.warmth = 0.55f;
                    p.chorusMix = 0.45f;
                    p.reverbMix = 0.7f;
                    p.reverbSize = 0.9f;
                    break;

                case "eerie_musicbox":
                    p.soundName = "eerie_musicbox";
                    p.modernWaveType = ModernWaveType.FM_Bell;
                    p.modernPitchHz = 740f;
                    p.modernPitchSlideSemitones = -0.6f; // Slight unsettling detune drop
                    p.modernPitchSlideTime = 0.8f;
                    p.modernAttack = 0.004f;
                    p.modernDecay = 1.1f;
                    p.modernSustain = 0.0f;
                    p.modernRelease = 0.4f;
                    p.fmRatio = 2.73f; // Inharmonic metallic ratio
                    p.fmDepth = 3.4f;
                    p.fmDecay = 0.35f;
                    p.unisonVoices = 2;
                    p.unisonDetune = 0.32f;
                    p.modernFilterType = ModernFilterType.LowPass;
                    p.modernFilterCutoff = 4800f;
                    p.modernFilterResonance = 1.5f;
                    p.modernFilterEnvAmount = 0.15f;
                    p.warmth = 0.25f;
                    p.chorusMix = 0.35f;
                    p.reverbMix = 0.65f;
                    p.reverbSize = 0.85f;
                    break;

                case "creepy_whoosh":
                    p.soundName = "creepy_whoosh";
                    p.modernWaveType = ModernWaveType.PinkNoise;
                    p.modernPitchHz = 120f;
                    p.modernAttack = 0.45f;
                    p.modernDecay = 0.9f;
                    p.modernSustain = 0.0f;
                    p.modernRelease = 0.4f;
                    p.modernFilterType = ModernFilterType.BandPass;
                    p.modernFilterCutoff = 320f;
                    p.modernFilterResonance = 4.5f;
                    p.modernFilterEnvAmount = 0.75f;
                    p.warmth = 0.35f;
                    p.chorusMix = 0.3f;
                    p.reverbMix = 0.65f;
                    p.reverbSize = 0.85f;
                    break;

                case "heavy_impact":
                    p.soundName = "heavy_impact";
                    p.modernWaveType = ModernWaveType.SmoothSine;
                    p.modernPitchHz = 160f;
                    p.modernPitchSlideSemitones = -24f;
                    p.modernPitchSlideTime = 0.22f;
                    p.modernAttack = 0.002f;
                    p.modernDecay = 0.65f;
                    p.modernSustain = 0.0f;
                    p.modernRelease = 0.3f;
                    p.unisonVoices = 2;
                    p.unisonDetune = 0.15f;
                    p.modernFilterType = ModernFilterType.LowPass;
                    p.modernFilterCutoff = 650f;
                    p.modernFilterResonance = 1.4f;
                    p.modernFilterEnvAmount = 0.5f;
                    p.warmth = 0.75f;
                    p.chorusMix = 0.0f;
                    p.reverbMix = 0.55f;
                    p.reverbSize = 0.8f;
                    break;

                case "tension_riser":
                    p.soundName = "tension_riser";
                    p.modernWaveType = ModernWaveType.PolyBLEPSaw;
                    p.modernPitchHz = 95f;
                    p.modernPitchSlideSemitones = 19f;
                    p.modernPitchSlideTime = 1.5f;
                    p.modernAttack = 1.1f;
                    p.modernDecay = 0.4f;
                    p.modernSustain = 0.2f;
                    p.modernRelease = 0.3f;
                    p.unisonVoices = 4;
                    p.unisonDetune = 0.55f;
                    p.modernFilterType = ModernFilterType.LowPass;
                    p.modernFilterCutoff = 280f;
                    p.modernFilterResonance = 3.8f;
                    p.modernFilterEnvAmount = 0.85f;
                    p.warmth = 0.45f;
                    p.chorusMix = 0.35f;
                    p.reverbMix = 0.6f;
                    p.reverbSize = 0.85f;
                    break;
            }
        }

        public static void MutateModern(SoundParameters p, float amount = 0.06f)
        {
            System.Random rand = new System.Random();
            Func<bool> B = () => rand.Next(0, 2) == 1;
            Func<float> M = () => (float)(rand.NextDouble() * amount * 2.0 - amount);

            if (B()) p.modernPitchHz = Mathf.Clamp(p.modernPitchHz * (1.0f + M() * 2.0f), 20f, 3000f);
            if (B()) p.modernPitchSlideSemitones = Mathf.Clamp(p.modernPitchSlideSemitones + M() * 12f, -36f, 36f);
            if (B()) p.modernAttack = Mathf.Clamp(p.modernAttack + M() * 0.5f, 0.001f, 2f);
            if (B()) p.modernDecay = Mathf.Clamp(p.modernDecay + M() * 0.8f, 0.01f, 3f);
            if (B()) p.fmRatio = Mathf.Clamp(p.fmRatio + M() * 2.0f, 0.25f, 12f);
            if (B()) p.fmDepth = Mathf.Clamp(p.fmDepth + M() * 3.0f, 0f, 10f);
            if (B()) p.formantVowel = Mathf.Clamp01(p.formantVowel + M() * 1.5f);
            if (B()) p.unisonDetune = Mathf.Clamp01(p.unisonDetune + M() * 1.5f);
            if (B()) p.modernFilterCutoff = Mathf.Clamp(p.modernFilterCutoff * (1.0f + M() * 3.0f), 40f, 18000f);
            if (B()) p.modernFilterResonance = Mathf.Clamp(p.modernFilterResonance + M() * 2.0f, 0.5f, 10f);
            if (B()) p.warmth = Mathf.Clamp01(p.warmth + M());
            if (B()) p.reverbMix = Mathf.Clamp01(p.reverbMix + M());
        }

        private struct Biquad
        {
            private float b0, b1, b2, a1, a2;
            private float x1, x2, y1, y2;

            public float Process(float x)
            {
                float y = b0 * x + b1 * x1 + b2 * x2 - a1 * y1 - a2 * y2;
                x2 = x1; x1 = x;
                y2 = y1; y1 = y;
                return y;
            }

            public static Biquad CreateLowShelf(float sampleRate, float freq, float q, float gainDb)
            {
                Biquad bq = new Biquad();
                if (Mathf.Abs(gainDb) < 0.05f) { bq.b0 = 1f; return bq; }
                float A = Mathf.Pow(10f, gainDb / 40f);
                float w0 = TWO_PI * freq / sampleRate;
                float cosW0 = Mathf.Cos(w0);
                float alpha = Mathf.Sin(w0) / (2f * q);
                float twoSqrtAAlpha = 2f * Mathf.Sqrt(A) * alpha;

                float a0 = (A + 1f) + (A - 1f) * cosW0 + twoSqrtAAlpha;
                bq.b0 = (A * ((A + 1f) - (A - 1f) * cosW0 + twoSqrtAAlpha)) / a0;
                bq.b1 = (2f * A * ((A - 1f) - (A + 1f) * cosW0)) / a0;
                bq.b2 = (A * ((A + 1f) - (A - 1f) * cosW0 - twoSqrtAAlpha)) / a0;
                bq.a1 = (-2f * ((A - 1f) + (A + 1f) * cosW0)) / a0;
                bq.a2 = ((A + 1f) + (A - 1f) * cosW0 - twoSqrtAAlpha) / a0;
                return bq;
            }

            public static Biquad CreateHighShelf(float sampleRate, float freq, float q, float gainDb)
            {
                Biquad bq = new Biquad();
                if (Mathf.Abs(gainDb) < 0.05f) { bq.b0 = 1f; return bq; }
                float A = Mathf.Pow(10f, gainDb / 40f);
                float w0 = TWO_PI * freq / sampleRate;
                float cosW0 = Mathf.Cos(w0);
                float alpha = Mathf.Sin(w0) / (2f * q);
                float twoSqrtAAlpha = 2f * Mathf.Sqrt(A) * alpha;

                float a0 = (A + 1f) - (A - 1f) * cosW0 + twoSqrtAAlpha;
                bq.b0 = (A * ((A + 1f) + (A - 1f) * cosW0 + twoSqrtAAlpha)) / a0;
                bq.b1 = (-2f * A * ((A - 1f) + (A + 1f) * cosW0)) / a0;
                bq.b2 = (A * ((A + 1f) + (A - 1f) * cosW0 - twoSqrtAAlpha)) / a0;
                bq.a1 = (2f * ((A - 1f) - (A + 1f) * cosW0)) / a0;
                bq.a2 = ((A + 1f) - (A - 1f) * cosW0 - twoSqrtAAlpha) / a0;
                return bq;
            }

            public static Biquad CreatePeak(float sampleRate, float freq, float q, float gainDb)
            {
                Biquad bq = new Biquad();
                if (Mathf.Abs(gainDb) < 0.05f) { bq.b0 = 1f; return bq; }
                float A = Mathf.Pow(10f, gainDb / 40f);
                float w0 = TWO_PI * freq / sampleRate;
                float cosW0 = Mathf.Cos(w0);
                float alpha = Mathf.Sin(w0) / (2f * q);

                float a0 = 1f + alpha / A;
                bq.b0 = (1f + alpha * A) / a0;
                bq.b1 = (-2f * cosW0) / a0;
                bq.b2 = (1f - alpha * A) / a0;
                bq.a1 = (-2f * cosW0) / a0;
                bq.a2 = (1f - alpha / A) / a0;
                return bq;
            }
        }
    }
}
