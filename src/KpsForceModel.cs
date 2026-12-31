using System;

namespace KeyboardSound
{
    /// <summary>
    /// Pure global-key-speed ("KPS") to press-loudness model (Plan A: volume only).
    /// No Unity dependencies, so it can be unit-tested without the game.
    ///
    /// One global tier is shared by every key. The model groups nearly simultaneous
    /// presses (chords) into one "hit group"; only the interval between hit groups
    /// updates the estimated global KPS. The first press of a new history, and the
    /// first press after a long idle gap, use the BPM-derived value supplied by the
    /// caller because no trustworthy interval exists yet.
    /// </summary>
    internal sealed class KpsForceModel
    {
        public const double ChordGroupSeconds = 0.03;
        public const double IdleResetSeconds = 2.0;
        public const double SmoothingAlpha = 0.5;
        public const double MinKps = 0.1;
        public const double MaxKps = 15.0;

        // Four loudness tiers for 1.0.0. 2.0 KPS is intentionally still in the
        // soft tier; 3.5, 5.0 and 6.5 KPS advance to medium, hard and slam
        // respectively. The gains were tuned by ear before the 1.0.0 release.
        public static readonly double[] TierEnterKps = { 3.5, 5.0, 6.5 };
        public static readonly float[] TierGains =
        {
            DbToLinear(-12.0),
            DbToLinear(-6.0),
            DbToLinear(-3.0),
            1.0f,
        };

        private bool _hasGroup;
        private bool _hasMeasuredKps;
        private double _lastGroupTime;
        private double _currentKps;

        public bool HasHistory => _hasGroup;
        public bool HasMeasuredKps => _hasMeasuredKps;
        public double CurrentKps => _currentKps;
        public int CurrentTier => TierForKps(_currentKps);
        public float CurrentGain => TierGains[CurrentTier];

        public void Reset()
        {
            _hasGroup = false;
            _hasMeasuredKps = false;
            _lastGroupTime = 0.0;
            _currentKps = 0.0;
        }

        /// <summary>
        /// Record one global key-down event and return the press gain that this
        /// event should use. Time is in seconds on any monotonic clock shared by
        /// all events (native event time when available, otherwise frame time).
        /// </summary>
        public float RegisterPress(double timeSeconds, double fallbackBpmKps)
        {
            double fallback = NormalizeFallback(fallbackBpmKps);

            if (!_hasGroup || timeSeconds < _lastGroupTime ||
                timeSeconds - _lastGroupTime > IdleResetSeconds)
            {
                BeginHistory(timeSeconds, fallback);
                return CurrentGain;
            }

            double delta = timeSeconds - _lastGroupTime;
            if (delta < ChordGroupSeconds)
            {
                // Another key of the same chord/hit group: do not treat it as a
                // faster new tap, and do not move the group's reference time.
                return CurrentGain;
            }

            // KPS is hit groups per second: 1 / interval, not 60 / interval.
            // (BPM, by contrast, is beats per minute; the BPM fallback supplied
            // by the caller has already been divided by 60.)
            double instantKps = Clamp(1.0 / delta, MinKps, MaxKps);
            _lastGroupTime = timeSeconds;
            if (!_hasMeasuredKps)
            {
                // The previous value may have come from BPM. As soon as two
                // distinct hit groups exist, use only measured tap timing.
                _currentKps = instantKps;
                _hasMeasuredKps = true;
            }
            else
            {
                _currentKps += (instantKps - _currentKps) * SmoothingAlpha;
            }

            return CurrentGain;
        }

        /// <summary>
        /// Gain to use when a press is being triggered but there is no direct
        /// native timestamp for it (e.g. the async stream has not produced an
        /// event yet). Never changes the model.
        /// </summary>
        public float CurrentGainOrFallback(double fallbackBpmKps)
        {
            if (!_hasGroup)
            {
                return GainForKps(NormalizeFallback(fallbackBpmKps));
            }

            return CurrentGain;
        }

        /// <summary>
        /// Current smoothed KPS, or the normalized BPM fallback before any
        /// history exists. Never changes the model. Used by the two-key
        /// alternation random-gain rule.
        /// </summary>
        public double CurrentKpsOrFallback(double fallbackBpmKps)
        {
            return _hasGroup ? _currentKps : NormalizeFallback(fallbackBpmKps);
        }

        public static float GainForKps(double kps)
        {
            return TierGains[TierForKps(kps)];
        }

        public static int TierForKps(double kps)
        {
            if (double.IsNaN(kps) || kps < TierEnterKps[0])
            {
                return 0;
            }

            if (kps < TierEnterKps[1])
            {
                return 1;
            }

            if (kps < TierEnterKps[2])
            {
                return 2;
            }

            return 3;
        }

        private void BeginHistory(double timeSeconds, double fallbackKps)
        {
            _hasGroup = true;
            _hasMeasuredKps = false;
            _lastGroupTime = timeSeconds;
            _currentKps = fallbackKps;
        }

        private static double NormalizeFallback(double fallbackKps)
        {
            if (double.IsNaN(fallbackKps) || double.IsInfinity(fallbackKps) || fallbackKps <= 0.0)
            {
                return MinKps;
            }

            return Clamp(fallbackKps, MinKps, MaxKps);
        }

        private static double Clamp(double value, double minimum, double maximum)
        {
            if (value < minimum)
            {
                return minimum;
            }

            if (value > maximum)
            {
                return maximum;
            }

            return value;
        }

        private static float DbToLinear(double decibels)
        {
            return (float)Math.Pow(10.0, decibels / 20.0);
        }
    }
}
