using System;
using System.Collections.Generic;

namespace KeyboardSound
{
    /// <summary>
    /// Option-A sample picker: every physical key gets one stable primary take
    /// from its pool, and repeated presses of that key always use the same take.
    /// Different keys are steered to different takes while the pool has unused
    /// samples. The map is built in KeyCatalog order, so it is deterministic and
    /// does not depend on the order in which keys are first pressed.
    /// </summary>
    public sealed class SampleVariationSelector
    {
        public const string MechanicalPresetId = "builtin:blue";
        public const int MechanicalLetterPool = 0;
        public const int MechanicalWKeyIdentity = 119; // UnityEngine.KeyCode.W
        public const int MechanicalLetterSampleCount = 36;
        /// <summary>Index 3 is letter-04.wav (alpha-soft-3, 102.5 ms).</summary>
        public const int MechanicalWReplacementIndex = 3;

        private const int GroupCount = 8;
        private const int BitWordsPerPool = 2; // up to 128 samples per pool
        private readonly Dictionary<int, int> _primary = new Dictionary<int, int>();
        private int _previewCounter;

        public void ResetAll()
        {
            _primary.Clear();
            _previewCounter = 0;
        }

        /// <summary>
        /// Builds the fixed primary-sample table for a loaded preset. Arrays are
        /// parallel: keyIdentities[i] belongs to resolvedPools[i]; poolSizes is
        /// indexed by pool. Keys are processed in the caller's fixed catalog order.
        /// </summary>
        public void BuildPrimaryMap(int[] keyIdentities, int[] resolvedPools, int[] poolSizes)
        {
            _primary.Clear();
            if (keyIdentities == null || resolvedPools == null || poolSizes == null)
            {
                return;
            }

            int count = Math.Min(keyIdentities.Length, resolvedPools.Length);
            var used = new ulong[GroupCount * BitWordsPerPool];
            for (int i = 0; i < count; i++)
            {
                int pool = resolvedPools[i];
                if (pool < 0 || pool >= poolSizes.Length)
                {
                    continue;
                }

                int samples = poolSizes[pool];
                if (samples <= 0)
                {
                    continue;
                }

                int key = keyIdentities[i];
                int start = (int)(Mix((uint)key ^ ((uint)(pool + 1) * 0x9E3779B9u)) % (uint)samples);
                int chosen = start;

                if (pool < GroupCount && samples <= BitWordsPerPool * 64)
                {
                    int wordBase = pool * BitWordsPerPool;
                    for (int probe = 0; probe < samples; probe++)
                    {
                        int index = (start + probe) % samples;
                        int word = wordBase + (index >> 6);
                        ulong bit = 1UL << (index & 63);
                        if ((used[word] & bit) == 0UL)
                        {
                            chosen = index;
                            used[word] |= bit;
                            break;
                        }
                    }
                }

                _primary[CacheKey(pool, key)] = chosen;
            }
        }

        /// <summary>Returns the fixed primary sample index for this key.</summary>
        public int Primary(int pool, int keyIdentity, int sampleCount)
        {
            if (sampleCount <= 1)
            {
                return 0;
            }

            int cacheKey = CacheKey(pool, keyIdentity);
            int index;
            if (_primary.TryGetValue(cacheKey, out index) && index >= 0 && index < sampleCount)
            {
                return index;
            }

            index = (int)(Mix((uint)keyIdentity ^ ((uint)(pool + 1) * 0x9E3779B9u)) % (uint)sampleCount);
            _primary[cacheKey] = index;
            return index;
        }

        /// <summary>Round-robin preview picker, unless SingleSampleMode fixes index 0.</summary>
        public int NextPreview(int sampleCount)
        {
            if (sampleCount <= 1)
            {
                return 0;
            }

            int index = _previewCounter % sampleCount;
            _previewCounter = _previewCounter >= int.MaxValue - 1 ? 0 : _previewCounter + 1;
            return index;
        }

        /// <summary>
        /// Position-to-primary-sample mapping used for actual key presses.
        /// A key's physical position (0..1 across the keyboard) selects a
        /// smoothly changing sample; adjacent keys therefore receive the same
        /// or neighbouring primary takes and distant keys differ more.
        /// </summary>
        public static int SpatialIndex(float position01, int sampleCount)
        {
            if (sampleCount <= 1)
            {
                return 0;
            }

            float position = position01 < 0f ? 0f : (position01 > 1f ? 1f : position01);
            int index = (int)Math.Floor(position * sampleCount);
            if (index < 0)
            {
                return 0;
            }

            return index >= sampleCount ? sampleCount - 1 : index;
        }

        /// <summary>
        /// Per-key correction to the spatial primary index. The mechanical
        /// preset's W previously landed on index 6 = letter-07.wav
        /// (alpha-soft-5, 231.5 ms), an unusually long letter take that sounds
        /// like a large key. W is moved to index 3 = letter-04.wav
        /// (alpha-soft-3, 102.5 ms), the nearest normal-length soft-letter take
        /// that is distinct from W's immediate neighbours (Q/2/3/E/S use
        /// indices 5/4/5/7/8). Only W in the mechanical preset is changed;
        /// pitch and gain still come from the physical position.
        /// </summary>
        public static int ApplyPrimaryOverride(string presetId, int pool, int keyIdentity, int spatialIndex, int sampleCount)
        {
            if (pool == MechanicalLetterPool &&
                keyIdentity == MechanicalWKeyIdentity &&
                sampleCount == MechanicalLetterSampleCount &&
                string.Equals(presetId, MechanicalPresetId, StringComparison.Ordinal))
            {
                return MechanicalWReplacementIndex;
            }

            return spatialIndex;
        }

        /// <summary>Very small fixed pitch offset from physical key position (about ±7 cents).</summary>
        public static float SpatialPitch(float position01)
        {
            float position = position01 < 0f ? 0f : (position01 > 1f ? 1f : position01);
            return 1f + (position - 0.5f) * 0.008f;
        }

        /// <summary>Fixed attenuation from physical key position (0 to about -0.4 dB), never boosts past the peak budget.</summary>
        public static float SpatialGain(float position01)
        {
            float position = position01 < 0f ? 0f : (position01 > 1f ? 1f : position01);
            // Edge attenuation 0.045 linear = about -0.4 dB; centre is unity.
            return 1f - 0.045f * Math.Abs((position - 0.5f) * 2f);
        }

        private static int CacheKey(int pool, int keyIdentity)
        {
            return ((pool & 0xFF) << 16) | (keyIdentity & 0xFFFF);
        }

        private static uint Mix(uint value)
        {
            unchecked
            {
                value ^= value >> 16;
                value *= 0x7feb352du;
                value ^= value >> 15;
                value *= 0x846ca68bu;
                value ^= value >> 16;
                return value;
            }
        }
    }
}
