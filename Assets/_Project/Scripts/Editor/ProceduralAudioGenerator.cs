using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace GameMarketSim.Editor
{
    /// <summary>
    /// Synthesizes clean, pleasant, zero-dependency 16-bit PCM .wav audio files into Assets/_Project/Audio/:
    /// 1) ambient_office.wav — soft open-space room hum, distant gentle coworker murmur, and rare keyboard clicks,
    /// 2) ambient_apartment_night.wav — calm, warm electric-piano night pad contrasting sharply with the office,
    /// 3) UI &amp; Gameplay SFX: button click, email chime, smartphone message pop, payment arpeggio, server alarm, and broadcast stamp.
    /// </summary>
    public static class ProceduralAudioGenerator
    {
        private const int SampleRate = 44100;

        public static void GenerateMissingAudioAssets()
        {
            GenerateAllAudioAssets(overwriteExisting: false);
        }

        /// <summary>
        /// Step 9B: Replaces procedural UI SFX WAVs with soft, low-frequency tactile clicks and mellow chimes.
        /// </summary>
        public static void RegenerateSoftUiSfxAssets()
        {
            EditorAssetUtility.EnsureFolder(EditorPaths.AudioRoot);

            var sfxJobs = new (string path, Func<float[]> synth)[]
            {
                (EditorPaths.AudioSfxClick, SynthesizeUiClick),
                (EditorPaths.AudioSfxEmail, SynthesizeEmailChime),
                (EditorPaths.AudioSfxPhone, SynthesizePhoneMessage),
                (EditorPaths.AudioSfxPayment, SynthesizePaymentChime),
                (EditorPaths.AudioSfxServerAlarm, SynthesizeServerAlarm),
                (EditorPaths.AudioSfxTransitionStamp, SynthesizeTransitionStamp)
            };

            for (int i = 0; i < sfxJobs.Length; i++)
            {
                float[] samples = sfxJobs[i].synth();
                WriteWav16BitMono(sfxJobs[i].path, samples, SampleRate);
                ConfigureAudioImporter(sfxJobs[i].path, isAmbient: false);
            }
        }

        public static void GenerateAllAudioAssets(bool overwriteExisting = false)
        {
            EditorAssetUtility.EnsureFolder(EditorPaths.AudioRoot);

            var jobs = new (string path, Func<float[]> synth, bool isAmbient)[]
            {
                (EditorPaths.AudioAmbientOffice, SynthesizeOfficeAmbient, true),
                (EditorPaths.AudioAmbientApartment, SynthesizeApartmentNightAmbient, true),
                (EditorPaths.AudioSfxClick, SynthesizeUiClick, false),
                (EditorPaths.AudioSfxEmail, SynthesizeEmailChime, false),
                (EditorPaths.AudioSfxPhone, SynthesizePhoneMessage, false),
                (EditorPaths.AudioSfxPayment, SynthesizePaymentChime, false),
                (EditorPaths.AudioSfxServerAlarm, SynthesizeServerAlarm, false),
                (EditorPaths.AudioSfxTransitionStamp, SynthesizeTransitionStamp, false),
                (EditorPaths.AudioSfxJessicaVoiceDefault, SynthesizeJessicaVoiceDefault, false)
            };

            int generatedCount = 0;
            int skippedCount = 0;
            var generatedPaths = new System.Collections.Generic.List<(string path, bool isAmbient)>();

            try
            {
                for (int i = 0; i < jobs.Length; i++)
                {
                    string assetPath = jobs[i].path;
                    string absolutePath = EditorAssetUtility.ToAbsolutePath(assetPath);
                    bool alreadyExists = File.Exists(absolutePath) || AssetDatabase.LoadAssetAtPath<AudioClip>(assetPath) != null;

                    if (!overwriteExisting && alreadyExists)
                    {
                        skippedCount++;
                        continue;
                    }

                    EditorUtility.DisplayProgressBar(
                        "Game Market Simulator",
                        $"Generating {Path.GetFileName(assetPath)}",
                        (float)i / jobs.Length);

                    float[] samples = jobs[i].synth();
                    WriteWav16BitMono(assetPath, samples, SampleRate);
                    generatedPaths.Add((assetPath, jobs[i].isAmbient));
                    generatedCount++;
                }

                for (int i = 0; i < generatedPaths.Count; i++)
                {
                    ConfigureAudioImporter(generatedPaths[i].path, generatedPaths[i].isAmbient);
                }
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }

            if (generatedCount > 0)
            {
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
            }

            Debug.Log(
                $"[ProceduralAudioGenerator] Audio check complete in '{EditorPaths.AudioRoot}': " +
                $"generated {generatedCount} missing clip(s), preserved {skippedCount} existing clip(s).");
        }

        // ------------------------------------------------------------------ 1. Office Daytime Ambient (8.0s seamless loop)

        private static float[] SynthesizeOfficeAmbient()
        {
            const float duration = 8.0f;
            const float crossfadeSec = 0.65f;
            int totalSamples = Mathf.RoundToInt((duration + crossfadeSec) * SampleRate);
            var raw = new float[totalSamples];
            var rng = new System.Random(2026);

            // Pre-scheduled soft mechanical keyboard tap times (3 natural typing bursts across 8s)
            float[] keyTapTimes =
            {
                0.85f, 0.98f, 1.11f, 1.26f, 1.38f, 1.54f,
                3.40f, 3.55f, 3.67f, 3.84f, 4.02f,
                6.05f, 6.18f, 6.31f, 6.48f, 6.62f, 6.79f
            };

            float brown = 0f;
            float lpRoom = 0f;
            float lpMurmurLow = 0f;
            float lpMurmurHigh = 0f;

            for (int i = 0; i < totalSamples; i++)
            {
                float t = (float)i / SampleRate;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);

                // Warm low-passed ventilation & computer fan hum (clearly audible daytime office presence)
                brown = Mathf.Clamp(brown + white * 0.042f, -1f, 1f) * 0.996f;
                lpRoom += 0.038f * (brown - lpRoom);
                float fanHum = Mathf.Sin(2f * Mathf.PI * 98f * t) * 0.018f +
                               Mathf.Sin(2f * Mathf.PI * 196f * t) * 0.009f;

                // Soft, distant unintelligible coworker murmur (band-passed noise modulated by syllable rhythm)
                lpMurmurHigh += 0.088f * (white - lpMurmurHigh);
                lpMurmurLow += 0.028f * (lpMurmurHigh - lpMurmurLow);
                float bandVoice = lpMurmurHigh - lpMurmurLow;
                float convoWindow = Mathf.Max(0f, Mathf.Sin(2f * Mathf.PI * 0.25f * t + 0.4f)) *
                                    (0.45f + 0.55f * Mathf.Max(0f, Mathf.Sin(2f * Mathf.PI * 3.8f * t)));
                float murmur = bandVoice * convoWindow * 0.110f;

                raw[i] = lpRoom * 0.20f + fanHum + murmur;
            }

            // Overlay distinct damped mechanical key clicks
            for (int k = 0; k < keyTapTimes.Length; k++)
            {
                int startIdx = Mathf.RoundToInt(keyTapTimes[k] * SampleRate);
                float pitch = 1050f + (k % 5) * 140f;
                int tapLen = Mathf.RoundToInt(0.020f * SampleRate);

                for (int j = 0; j < tapLen && startIdx + j < totalSamples; j++)
                {
                    float lt = (float)j / SampleRate;
                    float env = Mathf.Exp(-lt * 230f);
                    float clickWave = (Mathf.Sin(2f * Mathf.PI * pitch * lt) * 0.65f +
                                       Mathf.Sin(2f * Mathf.PI * pitch * 1.85f * lt) * 0.35f) * env * 0.165f;
                    raw[startIdx + j] += clickWave;
                }
            }

            return BuildSeamlessLoop(raw, duration, crossfadeSec);
        }

        // ------------------------------------------------------------------ 2. Apartment Night Ambient (8.0s calm cozy loop)

        private static float[] SynthesizeApartmentNightAmbient()
        {
            const float duration = 8.0f;
            const float crossfadeSec = 0.80f;
            int totalSamples = Mathf.RoundToInt((duration + crossfadeSec) * SampleRate);
            var raw = new float[totalSamples];
            var rng = new System.Random(777);

            // Warm 2-chord lo-fi electric piano progression: Am9 (0..4s) -> Fmaj7 (4..8s)
            float[] chordA = { 110.00f, 220.00f, 261.63f, 329.63f, 392.00f };
            float[] chordB = { 87.31f, 174.61f, 220.00f, 261.63f, 329.63f };

            float nightAir = 0f;
            float lpAir = 0f;

            for (int i = 0; i < totalSamples; i++)
            {
                float t = (float)i / SampleRate;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                nightAir = Mathf.Clamp(nightAir + white * 0.02f, -1f, 1f) * 0.997f;
                lpAir += 0.018f * (nightAir - lpAir);

                float cycleT = t % duration;
                float padA = SampleWarmPadChord(chordA, t) * SmoothWindow(cycleT, 0.0f, 4.3f, 0.85f);
                float padB = SampleWarmPadChord(chordB, t) * SmoothWindow(cycleT, 3.7f, 8.0f, 0.85f);

                // Gentle high bell note every 4s for cozy nighttime stillness
                float bellNote = cycleT < 4f
                    ? Mathf.Sin(2f * Mathf.PI * 523.25f * cycleT) * Mathf.Exp(-cycleT * 1.4f) * SmoothAttack(cycleT, 0.04f) * 0.022f
                    : Mathf.Sin(2f * Mathf.PI * 659.25f * (cycleT - 4f)) * Mathf.Exp(-(cycleT - 4f) * 1.4f) * SmoothAttack(cycleT - 4f, 0.04f) * 0.020f;

                raw[i] = lpAir * 0.032f + (padA + padB) * 0.085f + bellNote;
            }

            return BuildSeamlessLoop(raw, duration, crossfadeSec);
        }

        private static float SampleWarmPadChord(float[] freqs, float t)
        {
            float sum = 0f;
            float tremolo = 0.92f + 0.08f * Mathf.Sin(2f * Mathf.PI * 1.25f * t);
            for (int n = 0; n < freqs.Length; n++)
            {
                float f = freqs[n];
                float weight = n == 0 ? 0.30f : 0.175f;
                sum += (Mathf.Sin(2f * Mathf.PI * f * t) + 0.12f * Mathf.Sin(2f * Mathf.PI * f * 2f * t)) * weight;
            }

            return sum * tremolo;
        }

        // ------------------------------------------------------------------ 3. UI & Gameplay SFX

        private static float[] SynthesizeUiClick()
        {
            int count = Mathf.RoundToInt(0.020f * SampleRate);
            var samples = new float[count];
            var rng = new System.Random(9021);
            float phase = 0f;
            float lpNoise = 0f;

            for (int i = 0; i < count; i++)
            {
                float t = (float)i / SampleRate;
                float attack = SmoothAttack(t, 0.0014f);
                float bodyEnv = attack * Mathf.Exp(-t * 210f);
                float transientEnv = attack * Mathf.Exp(-t * 500f);

                float freq = Mathf.Lerp(225f, 92f, Mathf.Clamp01(t / 0.015f));
                phase += 2f * Mathf.PI * freq / SampleRate;

                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lpNoise += 0.16f * (white - lpNoise);

                samples[i] = (Mathf.Sin(phase) * 0.18f * bodyEnv) + (lpNoise * 0.14f * transientEnv);
            }

            return samples;
        }

        private static float[] SynthesizeEmailChime()
        {
            int count = Mathf.RoundToInt(0.38f * SampleRate);
            var samples = new float[count];

            for (int i = 0; i < count; i++)
            {
                float t = (float)i / SampleRate;
                float n1 = BellTone(t, 392.00f, 11.0f) * 0.15f;
                float n2 = t >= 0.09f ? BellTone(t - 0.09f, 523.25f, 9.0f) * 0.17f : 0f;
                samples[i] = n1 + n2;
            }

            return samples;
        }

        private static float[] SynthesizePhoneMessage()
        {
            int count = Mathf.RoundToInt(0.34f * SampleRate);
            var samples = new float[count];

            for (int i = 0; i < count; i++)
            {
                float t = (float)i / SampleRate;
                float buzz = t < 0.065f
                    ? Mathf.Sin(2f * Mathf.PI * 105f * t) * SmoothWindow(t, 0f, 0.065f, 0.014f) * 0.08f
                    : 0f;
                float pop1 = BellTone(t, 440.00f, 13.0f) * 0.14f;
                float pop2 = t >= 0.075f ? BellTone(t - 0.075f, 587.33f, 10.5f) * 0.16f : 0f;
                samples[i] = buzz + pop1 + pop2;
            }

            return samples;
        }

        private static float[] SynthesizePaymentChime()
        {
            int count = Mathf.RoundToInt(0.42f * SampleRate);
            var samples = new float[count];

            for (int i = 0; i < count; i++)
            {
                float t = (float)i / SampleRate;
                float c4 = BellTone(t, 329.63f, 12.0f) * 0.12f;
                float e4 = t >= 0.055f ? BellTone(t - 0.055f, 392.00f, 11.0f) * 0.13f : 0f;
                float g4 = t >= 0.110f ? BellTone(t - 0.110f, 523.25f, 9.5f) * 0.15f : 0f;
                samples[i] = c4 + e4 + g4;
            }

            return samples;
        }

        private static float[] SynthesizeServerAlarm()
        {
            int count = Mathf.RoundToInt(0.72f * SampleRate);
            var samples = new float[count];

            for (int i = 0; i < count; i++)
            {
                float t = (float)i / SampleRate;
                float pulse1 = AlarmPulse(t, 0.00f, 0.30f, 340f, 260f);
                float pulse2 = AlarmPulse(t, 0.38f, 0.68f, 340f, 260f);
                samples[i] = (pulse1 + pulse2) * 0.22f;
            }

            return samples;
        }

        private static float[] SynthesizeTransitionStamp()
        {
            int count = Mathf.RoundToInt(0.12f * SampleRate);
            var samples = new float[count];
            float phase = 0f;

            for (int i = 0; i < count; i++)
            {
                float t = (float)i / SampleRate;
                float thudFreq = Mathf.Lerp(145f, 64f, Mathf.Clamp01(t / 0.08f));
                phase += 2f * Mathf.PI * thudFreq / SampleRate;
                float thud = Mathf.Sin(phase) * Mathf.Exp(-t * 36f) * 0.20f;
                samples[i] = thud * SmoothAttack(t, 0.002f);
            }

            return samples;
        }

        /// <summary>
        /// Synthesizes a 3.6s cozy voice-note atmosphere clip for Jessica's chat:
        /// warm cafe room tone + ceramic espresso cup clink + gentle rhythmic kitten Pianka purring.
        /// </summary>
        private static float[] SynthesizeJessicaVoiceDefault()
        {
            const float duration = 3.6f;
            int count = Mathf.RoundToInt(duration * SampleRate);
            var samples = new float[count];
            var rng = new System.Random(4242);

            float brown = 0f;
            float lpWarm = 0f;
            float purrLp = 0f;

            for (int i = 0; i < count; i++)
            {
                float t = (float)i / SampleRate;
                float masterEnv = SmoothWindow(t, 0f, duration, 0.22f);
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);

                // Soft warm cafe / apartment room tone
                brown = Mathf.Clamp(brown + white * 0.032f, -1f, 1f) * 0.996f;
                lpWarm += 0.025f * (brown - lpWarm);

                // Soft voice-note opening & closing chimes
                float openBeep = t < 0.16f ? BellTone(t, 880f, 18f) * 0.14f : 0f;
                float cupClink = (t >= 0.62f && t < 0.95f)
                    ? (BellTone(t - 0.62f, 1860f, 22f) * 0.10f + BellTone(t - 0.65f, 2420f, 28f) * 0.07f)
                    : 0f;

                // Rhythmic kitten Pianka purring (~26 Hz flutter + breathe cycle ~0.55 Hz)
                purrLp += 0.06f * (white - purrLp);
                float breathe = 0.35f + 0.65f * Mathf.Pow(0.5f + 0.5f * Mathf.Sin(2f * Mathf.PI * 0.58f * t - 0.4f), 1.4f);
                float flutter = 0.5f + 0.5f * Mathf.Sin(2f * Mathf.PI * 26.5f * t);
                float purrTone = (Mathf.Sin(2f * Mathf.PI * 26.5f * t) * 0.38f +
                                  Mathf.Sin(2f * Mathf.PI * 53.0f * t) * 0.28f +
                                  Mathf.Sin(2f * Mathf.PI * 79.5f * t) * 0.14f +
                                  purrLp * 0.55f) * flutter * breathe * 0.28f;

                // Tiny soft kitten chirp ("mrrp~") around 1.85s
                float chirp = 0f;
                if (t >= 1.82f && t <= 2.10f)
                {
                    float ct = t - 1.82f;
                    float cFreq = Mathf.Lerp(520f, 740f, Mathf.Clamp01(ct / 0.22f));
                    float cEnv = SmoothWindow(ct, 0f, 0.26f, 0.05f);
                    chirp = (Mathf.Sin(2f * Mathf.PI * cFreq * ct) * 0.7f +
                             Mathf.Sin(2f * Mathf.PI * cFreq * 2f * ct) * 0.3f) * cEnv * 0.11f;
                }

                samples[i] = (lpWarm * 0.14f + purrTone + cupClink + chirp) * masterEnv + openBeep;
            }

            return samples;
        }

        // ------------------------------------------------------------------ DSP & WAV Encoding Helpers

        private static float BellTone(float t, float freq, float decay)
        {
            if (t < 0f)
            {
                return 0f;
            }

            float env = SmoothAttack(t, 0.004f) * Mathf.Exp(-t * decay);
            return (Mathf.Sin(2f * Mathf.PI * freq * t) * 0.82f +
                    Mathf.Sin(2f * Mathf.PI * freq * 2f * t) * 0.18f) * env;
        }

        private static float AlarmPulse(float t, float start, float end, float freqHigh, float freqLow)
        {
            if (t < start || t > end)
            {
                return 0f;
            }

            float local = t - start;
            float mid = (end - start) * 0.5f;
            float f = local < mid ? freqHigh : freqLow;
            float env = SmoothWindow(t, start, end, 0.018f);
            return (Mathf.Sin(2f * Mathf.PI * f * local) * 0.72f +
                    Mathf.Sin(2f * Mathf.PI * f * 2f * local) * 0.20f +
                    Mathf.Sin(2f * Mathf.PI * f * 3f * local) * 0.08f) * env;
        }

        private static float SmoothAttack(float t, float attackDuration)
        {
            return Mathf.Clamp01(t / Mathf.Max(0.0005f, attackDuration));
        }

        private static float SmoothWindow(float t, float start, float end, float fade)
        {
            if (t <= start || t >= end)
            {
                return 0f;
            }

            float fadeIn = Mathf.Clamp01((t - start) / Mathf.Max(0.001f, fade));
            float fadeOut = Mathf.Clamp01((end - t) / Mathf.Max(0.001f, fade));
            return fadeIn * fadeOut;
        }

        private static float[] BuildSeamlessLoop(float[] raw, float loopDuration, float crossfadeSec)
        {
            int loopSamples = Mathf.RoundToInt(loopDuration * SampleRate);
            int fadeSamples = Mathf.RoundToInt(crossfadeSec * SampleRate);
            var output = new float[loopSamples];

            for (int i = 0; i < loopSamples; i++)
            {
                if (i < fadeSamples)
                {
                    float alpha = (float)i / fadeSamples;
                    float head = raw[i + fadeSamples];
                    float tail = raw[loopSamples + i];
                    output[i] = head * alpha + tail * (1f - alpha);
                }
                else
                {
                    output[i] = raw[i + fadeSamples];
                }
            }

            return output;
        }

        private static void WriteWav16BitMono(string assetPath, float[] samples, int sampleRate)
        {
            string absolutePath = EditorAssetUtility.ToAbsolutePath(assetPath);
            string directory = Path.GetDirectoryName(absolutePath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            int dataByteCount = samples.Length * 2;
            using (var stream = new FileStream(absolutePath, FileMode.Create, FileAccess.Write))
            using (var writer = new BinaryWriter(stream, Encoding.ASCII))
            {
                writer.Write(Encoding.ASCII.GetBytes("RIFF"));
                writer.Write(36 + dataByteCount);
                writer.Write(Encoding.ASCII.GetBytes("WAVE"));

                writer.Write(Encoding.ASCII.GetBytes("fmt "));
                writer.Write(16);
                writer.Write((short)1); // PCM
                writer.Write((short)1); // Mono
                writer.Write(sampleRate);
                writer.Write(sampleRate * 2);
                writer.Write((short)2);
                writer.Write((short)16);

                writer.Write(Encoding.ASCII.GetBytes("data"));
                writer.Write(dataByteCount);

                for (int i = 0; i < samples.Length; i++)
                {
                    float clamped = Mathf.Clamp(samples[i], -0.98f, 0.98f);
                    short pcm = (short)Mathf.RoundToInt(clamped * 32767f);
                    writer.Write(pcm);
                }
            }

            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
        }

        private static void ConfigureAudioImporter(string assetPath, bool isAmbient)
        {
            if (!(AssetImporter.GetAtPath(assetPath) is AudioImporter importer))
            {
                return;
            }

            importer.forceToMono = true;
            importer.loadInBackground = isAmbient;

            AudioImporterSampleSettings settings = importer.defaultSampleSettings;
            settings.loadType = AudioClipLoadType.DecompressOnLoad;
            settings.compressionFormat = isAmbient ? AudioCompressionFormat.Vorbis : AudioCompressionFormat.PCM;
            settings.quality = 0.80f;
            importer.defaultSampleSettings = settings;

            EditorUtility.SetDirty(importer);
            importer.SaveAndReimport();
        }
    }
}
