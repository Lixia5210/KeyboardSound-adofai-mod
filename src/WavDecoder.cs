using System;

namespace KeyboardSound
{
    /// <summary>Decoded, mono, peak-normalised PCM data.</summary>
    public sealed class WavAudio
    {
        public float[] Samples { get; private set; }
        public int SampleRate { get; private set; }
        public int SourceChannels { get; private set; }
        public int SourceBitsPerSample { get; private set; }
        public float SourcePeak { get; private set; }
        public float NormalizedPeak { get; private set; }
        public float DurationSeconds => SampleRate > 0 ? (float)Samples.Length / SampleRate : 0f;

        internal WavAudio(float[] samples, int sampleRate, int sourceChannels, int sourceBitsPerSample, float sourcePeak)
        {
            Samples = samples;
            SampleRate = sampleRate;
            SourceChannels = sourceChannels;
            SourceBitsPerSample = sourceBitsPerSample;
            SourcePeak = sourcePeak;
            NormalizedPeak = 0f;
            for (int i = 0; i < samples.Length; i++)
            {
                float a = Math.Abs(samples[i]);
                if (a > NormalizedPeak)
                {
                    NormalizedPeak = a;
                }
            }
        }
    }

    /// <summary>
    /// Dependency-free WAV reader for short custom sounds. Supports RIFF PCM
    /// 8/16/24/32-bit and IEEE float 32-bit, including WAVE_FORMAT_EXTENSIBLE,
    /// 1-8 channels and 8-192 kHz. Output is always mono.
    /// </summary>
    public static class WavDecoder
    {
        public const int MinimumSampleRate = 8000;
        public const int MaximumSampleRate = 192000;
        public const int MaximumChannels = 8;
        public const int MaximumDurationSeconds = 5;
        public const float MinimumPeak = 0.00001f;
        public const float TargetPeak = AudioBudget.ClipPeak;
        private const int WaveFormatPcm = 1;
        private const int WaveFormatFloat = 3;
        private const int WaveFormatExtensible = 0xFFFE;

        /// <summary>Decodes a WAV and normalises this clip's peak to TargetPeak.</summary>
        public static bool TryDecode(byte[] bytes, out WavAudio audio, out string error)
        {
            return TryDecodeCore(bytes, true, out audio, out error);
        }

        /// <summary>
        /// Decodes a WAV while preserving its recorded level. Used for sample
        /// banks, which are levelled once as a whole so natural differences
        /// between keys are retained.
        /// </summary>
        public static bool TryDecodeRaw(byte[] bytes, out WavAudio audio, out string error)
        {
            return TryDecodeCore(bytes, false, out audio, out error);
        }

        private static bool TryDecodeCore(byte[] bytes, bool normalize, out WavAudio audio, out string error)
        {
            audio = null;
            error = null;

            if (bytes == null || bytes.Length < 12)
            {
                error = "File is too small to be a WAV file.";
                return false;
            }

            if (!TagEquals(bytes, 0, "RIFF") || !TagEquals(bytes, 8, "WAVE"))
            {
                error = "Not a RIFF/WAVE file.";
                return false;
            }

            int fmtOffset = -1;
            int fmtSize = 0;
            int dataOffset = -1;
            int dataSize = 0;
            int position = 12;

            while (position + 8 <= bytes.Length)
            {
                uint declaredSize = ReadU32(bytes, position + 4);
                if (declaredSize > int.MaxValue)
                {
                    error = "WAV chunk is too large.";
                    return false;
                }

                int chunkData = position + 8;
                if (declaredSize > (uint)(bytes.Length - chunkData))
                {
                    error = "WAV chunk is truncated.";
                    return false;
                }

                if (TagEquals(bytes, position, "fmt "))
                {
                    fmtOffset = chunkData;
                    fmtSize = (int)declaredSize;
                }
                else if (TagEquals(bytes, position, "data"))
                {
                    if (dataOffset >= 0)
                    {
                        error = "WAV contains multiple data chunks.";
                        return false;
                    }

                    dataOffset = chunkData;
                    dataSize = (int)declaredSize;
                }

                long next = (long)chunkData + declaredSize + (declaredSize & 1u);
                if (next > bytes.Length)
                {
                    next = bytes.Length;
                }

                position = (int)next;
            }

            if (fmtOffset < 0 || fmtSize < 16)
            {
                error = "Missing or invalid fmt chunk.";
                return false;
            }

            if (dataOffset < 0 || dataSize <= 0)
            {
                error = "Missing or empty data chunk.";
                return false;
            }

            int formatTag = ReadU16(bytes, fmtOffset);
            int channels = ReadU16(bytes, fmtOffset + 2);
            uint sampleRateRaw = ReadU32(bytes, fmtOffset + 4);
            int blockAlign = ReadU16(bytes, fmtOffset + 12);
            int bitsPerSample = ReadU16(bytes, fmtOffset + 14);

            if (formatTag == WaveFormatExtensible)
            {
                if (fmtSize < 40)
                {
                    error = "Invalid WAVE_FORMAT_EXTENSIBLE fmt chunk.";
                    return false;
                }

                int extensionSize = ReadU16(bytes, fmtOffset + 16);
                if (extensionSize < 22)
                {
                    error = "Invalid WAVE_FORMAT_EXTENSIBLE extension.";
                    return false;
                }

                // The first two bytes of SubFormat GUID are the effective format tag.
                formatTag = ReadU16(bytes, fmtOffset + 24);
            }

            if (formatTag != WaveFormatPcm && formatTag != WaveFormatFloat)
            {
                error = "Unsupported WAV encoding (PCM or IEEE float required).";
                return false;
            }

            if (channels < 1 || channels > MaximumChannels)
            {
                error = "Unsupported channel count (1-8 supported).";
                return false;
            }

            if (sampleRateRaw < MinimumSampleRate || sampleRateRaw > MaximumSampleRate)
            {
                error = "Unsupported sample rate (8000-192000 Hz supported).";
                return false;
            }

            bool validBits = formatTag == WaveFormatPcm
                ? bitsPerSample == 8 || bitsPerSample == 16 || bitsPerSample == 24 || bitsPerSample == 32
                : bitsPerSample == 32;
            if (!validBits)
            {
                error = "Unsupported bit depth for this WAV encoding.";
                return false;
            }

            int bytesPerSample = bitsPerSample / 8;
            int expectedBlockAlign = checked(channels * bytesPerSample);
            if (blockAlign != expectedBlockAlign)
            {
                error = "Unsupported WAV block alignment.";
                return false;
            }

            int frames = dataSize / blockAlign;
            int sampleRate = (int)sampleRateRaw;
            if (frames <= 0)
            {
                error = "WAV contains no audio frames.";
                return false;
            }

            long maxFrames = (long)sampleRate * MaximumDurationSeconds;
            if (frames > maxFrames)
            {
                error = "WAV is longer than 5 seconds; please use a short key sound.";
                return false;
            }

            var mono = new float[frames];
            float sourcePeak = 0f;
            int cursor = dataOffset;
            for (int frame = 0; frame < frames; frame++)
            {
                float sum = 0f;
                for (int channel = 0; channel < channels; channel++)
                {
                    float value;
                    if (!TryReadSample(bytes, cursor, formatTag, bitsPerSample, out value))
                    {
                        error = "WAV contains a non-finite float sample.";
                        return false;
                    }

                    cursor += bytesPerSample;
                    sum += value;
                    float abs = Math.Abs(value);
                    if (abs > sourcePeak)
                    {
                        sourcePeak = abs;
                    }
                }

                mono[frame] = sum / channels;
            }

            // Remove DC offset, then peak-normalise. Clamp as a final guard
            // against float rounding exceeding the headroom contract.
            double sumAll = 0.0;
            for (int i = 0; i < mono.Length; i++)
            {
                sumAll += mono[i];
            }

            float mean = (float)(sumAll / mono.Length);
            float peakAfterDcRemoval = 0f;
            for (int i = 0; i < mono.Length; i++)
            {
                mono[i] -= mean;
                float abs = Math.Abs(mono[i]);
                if (abs > peakAfterDcRemoval)
                {
                    peakAfterDcRemoval = abs;
                }
            }

            if (peakAfterDcRemoval < MinimumPeak)
            {
                error = "WAV is silent or nearly silent.";
                return false;
            }

            if (normalize)
            {
                float scale = TargetPeak / peakAfterDcRemoval;
                for (int i = 0; i < mono.Length; i++)
                {
                    float value = mono[i] * scale;
                    if (value > TargetPeak)
                    {
                        value = TargetPeak;
                    }
                    else if (value < -TargetPeak)
                    {
                        value = -TargetPeak;
                    }

                    mono[i] = value;
                }
            }

            audio = new WavAudio(mono, sampleRate, channels, bitsPerSample, sourcePeak);
            return true;
        }

        private static bool TryReadSample(byte[] bytes, int offset, int formatTag, int bits, out float value)
        {
            value = 0f;
            if (formatTag == WaveFormatFloat)
            {
                float f = ReadSingleLittleEndian(bytes, offset);
                if (float.IsNaN(f) || float.IsInfinity(f))
                {
                    return false;
                }

                value = f;
                return true;
            }

            switch (bits)
            {
                case 8:
                    value = (bytes[offset] - 128) / 128f;
                    return true;
                case 16:
                    value = (short)(bytes[offset] | (bytes[offset + 1] << 8)) / 32768f;
                    return true;
                case 24:
                    int v24 = bytes[offset] | (bytes[offset + 1] << 8) | (bytes[offset + 2] << 16);
                    if ((v24 & 0x800000) != 0)
                    {
                        v24 |= unchecked((int)0xFF000000);
                    }

                    value = v24 / 8388608f;
                    return true;
                case 32:
                    int v32 = (int)ReadU32(bytes, offset);
                    value = v32 / 2147483648f;
                    return true;
                default:
                    return false;
            }
        }

        private static float ReadSingleLittleEndian(byte[] bytes, int offset)
        {
            if (BitConverter.IsLittleEndian)
            {
                return BitConverter.ToSingle(bytes, offset);
            }

            var temp = new byte[4];
            temp[0] = bytes[offset + 3];
            temp[1] = bytes[offset + 2];
            temp[2] = bytes[offset + 1];
            temp[3] = bytes[offset];
            return BitConverter.ToSingle(temp, 0);
        }

        private static bool TagEquals(byte[] bytes, int offset, string tag)
        {
            if (offset < 0 || offset + 4 > bytes.Length || tag.Length != 4)
            {
                return false;
            }

            for (int i = 0; i < 4; i++)
            {
                if (bytes[offset + i] != (byte)tag[i])
                {
                    return false;
                }
            }

            return true;
        }

        private static int ReadU16(byte[] bytes, int offset)
        {
            return bytes[offset] | (bytes[offset + 1] << 8);
        }

        private static uint ReadU32(byte[] bytes, int offset)
        {
            return (uint)(bytes[offset] | (bytes[offset + 1] << 8) | (bytes[offset + 2] << 16) | (bytes[offset + 3] << 24));
        }
    }
}
