using System;

namespace KeyboardSound
{
    /// <summary>
    /// Two-key alternating-press humanisation. When the global KPS is in the
    /// 6..12 range (inclusive) and the last six single-key down events
    /// alternate strictly between two keys (ABABAB or BABABA), both keys are
    /// eligible for an independent uniform random +/-1 dB gain on each
    /// key-down and each key-up event. A chord or a gap longer than the KPS
    /// idle window breaks the run. This class only decides eligibility and
    /// maps dB offsets to linear gain; Plugin.cs supplies the random value.
    /// </summary>
    internal sealed class AlternatingKeyJitter
    {
        public const int RequiredPresses = 6;
        public const double MinKps = 6.0;
        public const double MaxKps = 12.0;
        public const float MaxJitterDb = 1.0f;
        public const double IdleResetSeconds = KpsForceModel.IdleResetSeconds;
        public const double ChordGroupSeconds = KpsForceModel.ChordGroupSeconds;
        public static readonly float MaxGainMultiplier =
            (float)Math.Pow(10.0, MaxJitterDb / 20.0);

        private readonly int[] _recentKeys = new int[RequiredPresses];
        private int _count;
        private double _lastPressTime = -1.0;

        public int RecentPressCount => _count;

        public void Reset()
        {
            _count = 0;
            _lastPressTime = -1.0;
        }

        /// <summary>
        /// Stops the current alternating run because a chord/near-simultaneous
        /// multi-key press happened. Retains a short cooldown so follow-up
        /// presses from the same chord cannot immediately start a new run.
        /// </summary>
        public void RegisterChord(double timeSeconds)
        {
            _count = 0;
            _lastPressTime = timeSeconds;
        }

        /// <summary>
        /// Registers one single-key down event. Non-monotonic time or a gap
        /// longer than the idle window starts a new run. A gap shorter than
        /// the KPS chord window is treated as a chord and also breaks the run.
        /// </summary>
        public void RegisterPress(double timeSeconds, int keyIdentity)
        {
            if (_lastPressTime < 0.0 || timeSeconds < _lastPressTime ||
                timeSeconds - _lastPressTime > IdleResetSeconds)
            {
                _count = 0;
            }
            else if (timeSeconds - _lastPressTime < ChordGroupSeconds)
            {
                RegisterChord(timeSeconds);
                return;
            }

            _lastPressTime = timeSeconds;
            if (_count < RequiredPresses)
            {
                _recentKeys[_count++] = keyIdentity;
            }
            else
            {
                Array.Copy(_recentKeys, 1, _recentKeys, 0, RequiredPresses - 1);
                _recentKeys[RequiredPresses - 1] = keyIdentity;
            }
        }

        /// <summary>
        /// True when the recent single-key presses alternate between two keys,
        /// KPS is in [6, 12], the last press is recent enough, and this key is
        /// one of the two alternating keys.
        /// </summary>
        public bool IsEligible(double timeSeconds, double kps, int keyIdentity)
        {
            if (double.IsNaN(kps) || kps < MinKps || kps > MaxKps)
            {
                return false;
            }

            if (_count < RequiredPresses || _lastPressTime < 0.0)
            {
                return false;
            }

            if (timeSeconds < _lastPressTime || timeSeconds - _lastPressTime > IdleResetSeconds)
            {
                return false;
            }

            int first = _recentKeys[0];
            int second = _recentKeys[1];
            if (first == second)
            {
                return false;
            }

            for (int i = 2; i < RequiredPresses; i++)
            {
                int expected = (i & 1) == 0 ? first : second;
                if (_recentKeys[i] != expected)
                {
                    return false;
                }
            }

            return keyIdentity == first || keyIdentity == second;
        }

        public static float GainForDbOffset(float dbOffset)
        {
            return (float)Math.Pow(10.0, dbOffset / 20.0);
        }
    }
}
