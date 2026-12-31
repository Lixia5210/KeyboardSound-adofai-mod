using System;

namespace KeyboardSound
{
    /// <summary>
    /// Single-key repeated-press humanisation. Regardless of KPS, when the last
    /// three sound-producing single-key down events are the same key and no
    /// gap is longer than 0.5 seconds, that key is eligible for an independent
    /// uniform random +/-1 dB gain on each key-down and key-up event. A chord
    /// or a gap longer than 0.5 seconds breaks/resets the streak. Eligibility
    /// is independent of the global KPS range, but Plugin.cs only runs this
    /// tracker while the KPS simulation switch is enabled and its context is
    /// active.
    /// </summary>
    internal sealed class RepeatedKeyJitter
    {
        public const int RequiredPresses = 3;
        public const double IdleResetSeconds = 0.5;
        public const double ChordGroupSeconds = KpsForceModel.ChordGroupSeconds;

        private int _lastKey;
        private int _streakCount;
        private double _lastPressTime = -1.0;

        public int StreakCount => _streakCount;

        public void Reset()
        {
            _lastKey = 0;
            _streakCount = 0;
            _lastPressTime = -1.0;
        }

        /// <summary>Breaks the streak for a multi-key/chord batch and retains cooldown.</summary>
        public void RegisterChord(double timeSeconds)
        {
            _lastKey = 0;
            _streakCount = 0;
            _lastPressTime = timeSeconds;
        }

        /// <summary>
        /// Registers one single-key down event. Different keys start a new
        /// one-press streak; gaps > 0.5 s or near-simultaneous presses reset.
        /// </summary>
        public void RegisterPress(double timeSeconds, int keyIdentity)
        {
            if (_lastPressTime < 0.0 || timeSeconds < _lastPressTime ||
                timeSeconds - _lastPressTime > IdleResetSeconds)
            {
                _lastKey = 0;
                _streakCount = 0;
            }
            else if (timeSeconds - _lastPressTime < ChordGroupSeconds)
            {
                RegisterChord(timeSeconds);
                return;
            }

            _lastPressTime = timeSeconds;
            if (_streakCount > 0 && keyIdentity == _lastKey)
            {
                if (_streakCount < RequiredPresses)
                {
                    _streakCount++;
                }
            }
            else
            {
                _lastKey = keyIdentity;
                _streakCount = 1;
            }
        }

        /// <summary>
        /// True when at least three consecutive sound-producing single-key
        /// presses used this key and the last press is at most 0.5 s old.
        /// </summary>
        public bool IsEligible(double timeSeconds, int keyIdentity)
        {
            if (_streakCount < RequiredPresses || _lastPressTime < 0.0)
            {
                return false;
            }

            if (timeSeconds < _lastPressTime || timeSeconds - _lastPressTime > IdleResetSeconds)
            {
                return false;
            }

            return keyIdentity == _lastKey;
        }
    }
}
