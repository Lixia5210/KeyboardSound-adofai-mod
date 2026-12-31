using System;

namespace KeyboardSound
{
    /// <summary>
    /// Pure gain/headroom calculations. Kept free of Unity dependencies so the
    /// loudness/output-peak contract can be tested outside the game.
    ///
    /// ADOFAI scales the whole mix through AudioListener.volume:
    ///   0.5 * (globalVolume / 10)^2
    /// which is at most 0.5 even at the in-game maximum (10/10). A mod sound that
    /// is mixed to full scale before that stage is therefore only half as loud.
    /// Each logical voice is played through two identical AudioSource layers and
    /// the internal budget is compensated from the *current* listener volume so
    /// that a single logical voice peaks near 0.95 after AudioListener. Up to two
    /// concurrent logical voices are left unattenuated. From three voices onward
    /// each voice is multiplied by 2/active (about -3.5 dB at three voices and
    /// -6 dB at four voices), which is a gentler curve than dividing the total
    /// peak budget by the number of active voices. We never change
    /// AudioListener.volume or any game volume.
    /// </summary>
    public static class AudioBudget
    {
        public const int LogicalVoiceCount = 16;
        public const int LayersPerVoice = 2;
        /// <summary>Total physical AudioSources (16 logical voices x 2 layers).</summary>
        public const int VoiceCount = LogicalVoiceCount * LayersPerVoice;
        public const float ClipPeak = 0.98f;
        public const float TargetPostListenerPeak = 0.95f;
        public const float MaxPreListenerPeak = LayersPerVoice * ClipPeak;

        /// <summary>
        /// Single-voice peak budget before AudioListener.volume is applied, at
        /// the requested master volume. At the game's maximum global volume
        /// (listener = 0.5) this is 1.90, so one logical voice's post-listener
        /// peak is 0.95. The budget is capped at 1.96 (two layers of a 0.98-peak
        /// clip), so lower in-game global volumes still make the mod quieter
        /// rather than bypassing game mute.
        /// </summary>
        public static float PreListenerBudget(bool soundEnabled, float masterVolume, float listenerVolume)
        {
            if (!soundEnabled || float.IsNaN(masterVolume) || masterVolume <= 0f ||
                float.IsNaN(listenerVolume) || listenerVolume <= 0.0001f)
            {
                return 0f;
            }

            float master = masterVolume > 1f ? 1f : masterVolume;
            float listener = listenerVolume > 1f ? 1f : listenerVolume;
            float compensated = TargetPostListenerPeak / listener;
            float budget = Math.Min(MaxPreListenerPeak, compensated);
            return budget * master;
        }

    /// <summary>
    /// Concurrency attenuation factor for a logical-voice count. One or two
    /// active logical voices are not attenuated (factor 1). Three or more voices
    /// use 2/active: three -> 2/3 (about -3.5 dB), four -> 1/2 (-6 dB), and so on.
    /// </summary>
    public static float ConcurrencyGain(int activeLogicalVoices)
    {
        if (activeLogicalVoices <= 2)
        {
            return 1f;
        }

        return 2f / activeLogicalVoices;
    }

    /// <summary>
    /// Per-AudioSource volume for all active layers. With LayersPerVoice
    /// physical sources per logical voice, a single logical voice is:
    ///   LayersPerVoice * gain * ClipPeak = pre-listener budget.
    /// Up to two logical voices get that same per-voice gain; from three voices
    /// onward the gain is additionally multiplied by ConcurrencyGain(active).
    /// This intentionally allows the summed peak of two or more voices to exceed
    /// the single-voice budget by design, so the engine no longer
    /// promises a total post-listener peak at or below 0.95.
    /// </summary>
        public static float NormalizedGain(bool soundEnabled, float masterVolume, int activeLogicalVoices, float listenerVolume)
        {
            float budget = PreListenerBudget(soundEnabled, masterVolume, listenerVolume);
            if (budget <= 0f)
            {
                return 0f;
            }

            int voices = activeLogicalVoices < 1 ? 1 : activeLogicalVoices;
            float singleVoiceGain = budget / (LayersPerVoice * ClipPeak);
            return singleVoiceGain * ConcurrencyGain(voices);
        }
    }
}
