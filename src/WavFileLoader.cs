using System;
using System.IO;
using UnityEngine;

namespace KeyboardSound
{
    internal static class WavFileLoader
    {
        public const int MaximumFileBytes = 16 * 1024 * 1024;

        /// <summary>Reads and validates a WAV without applying any gain.</summary>
        public static bool TryReadRaw(string path, out WavAudio audio, out string error)
        {
            audio = null;
            error = null;
            try
            {
                var info = new FileInfo(path);
                if (!info.Exists)
                {
                    error = "File not found: " + path;
                    return false;
                }

                if (info.Length < 44 || info.Length > MaximumFileBytes)
                {
                    error = "WAV file size must be between 44 bytes and 16 MiB.";
                    return false;
                }

                byte[] bytes = File.ReadAllBytes(path);
                return WavDecoder.TryDecodeRaw(bytes, out audio, out error);
            }
            catch (Exception exception)
            {
                error = exception.GetType().Name + ": " + exception.Message;
                return false;
            }
        }

        /// <summary>
        /// Creates a non-streaming in-memory AudioClip after applying the same
        /// bank gain to a sample. Samples are clamped to the documented clip
        /// ceiling, keeping the engine's voice-sum headroom contract intact.
        /// </summary>
        public static bool TryCreateClip(string clipName, WavAudio audio, float gain, out AudioClip clip, out string error)
        {
            clip = null;
            error = null;
            try
            {
                int length = audio.Samples.Length;
                var scaled = new float[length];
                float ceiling = AudioBudget.ClipPeak;
                float multiplier = float.IsNaN(gain) || float.IsInfinity(gain) || gain <= 0f ? 1f : gain;
                for (int i = 0; i < length; i++)
                {
                    float value = audio.Samples[i] * multiplier;
                    if (value > ceiling)
                    {
                        value = ceiling;
                    }
                    else if (value < -ceiling)
                    {
                        value = -ceiling;
                    }

                    scaled[i] = value;
                }

                clip = AudioClip.Create(clipName, length, 1, audio.SampleRate, false);
                if (clip == null)
                {
                    error = "Unity could not allocate the audio clip.";
                    return false;
                }

                if (!clip.SetData(scaled, 0))
                {
                    UnityEngine.Object.Destroy(clip);
                    clip = null;
                    error = "Unity rejected the decoded PCM data.";
                    return false;
                }

                return true;
            }
            catch (Exception exception)
            {
                error = exception.GetType().Name + ": " + exception.Message;
                return false;
            }
        }
    }
}
