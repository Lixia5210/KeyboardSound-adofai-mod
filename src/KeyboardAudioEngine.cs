using System;
using UnityEngine;

namespace KeyboardSound
{
    /// <summary>
    /// A pre-warmed pool of logical voices (16) each backed by two identical
    /// AudioSource layers (32 physical sources). The layering lets the mod
    /// compensate for ADOFAI's global AudioListener attenuation without ever
    /// changing AudioListener.volume. All mixing is done by Unity's native audio
    /// engine; no custom threads or per-frame file I/O are used.
    /// </summary>
    internal sealed class KeyboardAudioEngine : IDisposable
    {
        public const float PreviewIntervalSeconds = 0.045f;
        private const int MaximumPreviewCount = 32;
        private const int GroupCount = AudioBudget.LogicalVoiceCount;
        private const int LayersPerVoice = AudioBudget.LayersPerVoice;
        private const int SourceCount = AudioBudget.VoiceCount;

        private GameObject _root;
        private AudioSource[] _sources;
        private double[] _groupStartedAt;
        private readonly float[] _groupGainFactor = new float[GroupCount];
        private readonly AudioClip[] _resolvedClips = new AudioClip[GroupCount];
        private readonly float[] _resolvedPitches = new float[GroupCount];
        private readonly float[] _resolvedGains = new float[GroupCount];
        private readonly int[] _previewChoice = new int[1];
        private readonly SampleVariationSelector _previewSelector = new SampleVariationSelector();
        private LoadedSoundBank _bank;
        private int _previewPool;
        private bool _singleSampleMode;
        private bool _soundEnabled;
        private float _masterVolume;
        private float _releaseVolume;
        private int _previewRemaining;
        private float _nextPreviewAt;
        private bool _disposed;

        /// <summary>Number of active logical voices (maximum 16).</summary>
        public int ActiveVoiceCount
        {
            get
            {
                if (_disposed || _sources == null)
                {
                    return 0;
                }

                int count = 0;
                for (int group = 0; group < GroupCount; group++)
                {
                    if (GroupIsActive(group))
                    {
                        count++;
                    }
                }

                return count;
            }
        }

        public KeyboardAudioEngine()
        {
            _masterVolume = KeyboardSoundSettings.DefaultMasterVolume;
            _releaseVolume = KeyboardSoundSettings.DefaultReleaseVolume;
            _soundEnabled = true;
            _sources = new AudioSource[SourceCount];
            _groupStartedAt = new double[GroupCount];

            _root = new GameObject("KeyboardSound.Audio");
            _root.hideFlags = HideFlags.HideAndDontSave;
            UnityEngine.Object.DontDestroyOnLoad(_root);

            for (int group = 0; group < GroupCount; group++)
            {
                _groupStartedAt[group] = -1.0;
                _groupGainFactor[group] = 1f;
                for (int layer = 0; layer < LayersPerVoice; layer++)
                {
                    var child = new GameObject("Voice " + group.ToString("00") + "." + layer);
                    child.transform.SetParent(_root.transform, false);
                    child.hideFlags = HideFlags.HideAndDontSave;

                    AudioSource source = child.AddComponent<AudioSource>();
                    source.playOnAwake = false;
                    source.loop = false;
                    source.spatialBlend = 0f;
                    source.dopplerLevel = 0f;
                    source.reverbZoneMix = 0f;
                    source.bypassEffects = true;
                    source.bypassListenerEffects = true;
                    source.bypassReverbZones = true;
                    source.ignoreListenerPause = true;
                    source.priority = 16;
                    source.volume = 0f;
                    source.clip = null;
                    _sources[group * LayersPerVoice + layer] = source;
                }
            }
        }

        /// <summary>Stops current tails and switches to a newly loaded sample bank.</summary>
        public void SetBank(LoadedSoundBank bank)
        {
            if (_disposed)
            {
                return;
            }

            StopAll();
            _bank = bank;
            _previewPool = bank != null ? bank.PreviewPool : 0;
            _previewSelector.ResetAll();
            _previewRemaining = 0;
        }

        public void SetSingleSampleMode(bool enabled)
        {
            _singleSampleMode = enabled;
        }

        public void SetSoundEnabled(bool enabled)
        {
            if (_disposed)
            {
                return;
            }

            _soundEnabled = enabled;
            if (!enabled)
            {
                StopAll();
            }
            else
            {
                RelevelActiveVoices();
            }
        }

        public void SetMasterVolume(float volume)
        {
            if (_disposed)
            {
                return;
            }

            float clamped = float.IsNaN(volume) ? 0f : Mathf.Clamp01(volume);
            if (Mathf.Abs(clamped - _masterVolume) < 0.00001f)
            {
                return;
            }

            _masterVolume = clamped;
            RelevelActiveVoices();
        }

        /// <summary>
        /// Playback gain for key-up voices only. This is a relative factor in
        /// [0,1] applied on top of the release samples' own (already quieter)
        /// mastering; it does not change the press volume or the bank budget.
        /// Slider changes affect the next key-up sound immediately.
        /// </summary>
        public void SetReleaseVolume(float volume)
        {
            if (_disposed)
            {
                return;
            }

            float clamped = float.IsNaN(volume) ? 0f : Mathf.Clamp01(volume);
            _releaseVolume = clamped;
        }

        /// <summary>
        /// Triggers one logical voice per encoded (pool &lt;&lt; 8 | variation)
        /// choice. Each logical voice is played by both layers at the same gain.
        /// The budget is derived from the current AudioListener.volume so the
        /// post-listener peak stays at or below 0.95 even at 100% master volume.
        /// </summary>
        public void Emit(int[] choices, int count, bool release = false, float[] pitches = null, float[] gainFactors = null)
        {
            if (_disposed || !_soundEnabled || _bank == null || choices == null || count <= 0)
            {
                return;
            }

            if (release && _releaseVolume <= 0.0001f)
            {
                return;
            }

            float listenerVolume = AudioListener.volume;
            if (AudioBudget.PreListenerBudget(true, _masterVolume, listenerVolume) <= 0f)
            {
                return;
            }

            int requested = Math.Min(count, GroupCount);
            int resolved = 0;
            for (int i = 0; i < requested; i++)
            {
                AudioClip clip = ResolveChoiceClip(choices[i], release);
                if (clip != null)
                {
                    _resolvedClips[resolved] = clip;
                    _resolvedPitches[resolved] = pitches != null && i < pitches.Length
                        ? pitches[i]
                        : 1f;
                    _resolvedGains[resolved] = gainFactors != null && i < gainFactors.Length
                        ? gainFactors[i]
                        : 1f;
                    if (release)
                    {
                        _resolvedGains[resolved] *= _releaseVolume;
                    }

                    resolved++;
                }
            }

            if (resolved == 0)
            {
                return;
            }

            int activeBefore = ActiveVoiceCount;
            int anticipatedTotal = Math.Min(GroupCount, activeBefore + resolved);
            if (anticipatedTotal < 1)
            {
                anticipatedTotal = 1;
            }

            float provisionalGain = AudioBudget.NormalizedGain(true, _masterVolume, anticipatedTotal, listenerVolume);
            if (provisionalGain <= 0f)
            {
                return;
            }

            SetActiveVolumes(provisionalGain);
            double now = AudioSettings.dspTime;
            for (int i = 0; i < resolved; i++)
            {
                int group = FindFreeGroup();
                if (group < 0)
                {
                    group = FindOldestGroup();
                }

                StopGroup(group);
                float pitch = Mathf.Clamp(_resolvedPitches[i], 0.5f, 2f);
                // Spatial/KPS/release factors are <= 1. Only the two-key
                // alternating random jitter can raise a factor by up to
                // +1 dB (x1.122); allow that range here rather than clipping
                // it at the old 1.0 factor ceiling. Unity still caps each
                // AudioSource.volume at 1.0, so very loud sources may not
                // realise the full positive boost.
                float gainFactor = Mathf.Clamp(
                    _resolvedGains[i], 0f, AlternatingKeyJitter.MaxGainMultiplier);
                _groupGainFactor[group] = gainFactor;
                for (int layer = 0; layer < LayersPerVoice; layer++)
                {
                    AudioSource source = _sources[group * LayersPerVoice + layer];
                    source.clip = _resolvedClips[i];
                    source.pitch = pitch;
                    source.volume = provisionalGain * gainFactor;
                }

                for (int layer = 0; layer < LayersPerVoice; layer++)
                {
                    _sources[group * LayersPerVoice + layer].Play();
                }

                _groupStartedAt[group] = now + i * 0.000001;
            }

            // A source can end at an audio-buffer boundary during this method,
            // and the game may change its global volume on the same frame.
            int activeAfter = ActiveVoiceCount;
            if (activeAfter < 1)
            {
                activeAfter = 1;
            }

            float finalGain = AudioBudget.NormalizedGain(true, _masterVolume, activeAfter, AudioListener.volume);
            if (finalGain <= 0f)
            {
                StopAll();
                return;
            }

            SetActiveVolumes(finalGain);
        }

        /// <summary>Immediate manual preview; independent of game state or scheduler.</summary>
        public void PreviewNow()
        {
            if (_disposed || !_soundEnabled || _bank == null)
            {
                return;
            }

            _previewRemaining = 0;
            EmitPreviewOne();
        }

        /// <summary>Restarts a preview burst of 1-32 sounds spaced 45 ms apart.</summary>
        public void SchedulePreview(int count)
        {
            if (_disposed)
            {
                return;
            }

            _previewRemaining = Math.Max(0, Math.Min(MaximumPreviewCount, count));
            _nextPreviewAt = 0f;
        }

        /// <summary>Drives preview bursts without coroutines or blocking waits.</summary>
        public void TickScheduledPreview(float unscaledTime)
        {
            if (_disposed || _previewRemaining <= 0)
            {
                return;
            }

            if (_bank == null || !_soundEnabled)
            {
                _previewRemaining = 0;
                return;
            }

            if (unscaledTime < _nextPreviewAt)
            {
                return;
            }

            EmitPreviewOne();
            _previewRemaining--;
            _nextPreviewAt = unscaledTime + PreviewIntervalSeconds;
        }

        private void EmitPreviewOne()
        {
            if (_bank == null || !_soundEnabled)
            {
                return;
            }

            int pool = _bank.HasClips(_previewPool)
                ? _previewPool
                : _bank.ResolvePool(KeySoundCategory.Letter);
            if (!_bank.HasClips(pool))
            {
                return;
            }

            int variation = _singleSampleMode ? 0 : _previewSelector.NextPreview(_bank.Clips[pool].Length);
            _previewChoice[0] = (pool << 8) | variation;
            Emit(_previewChoice, 1);
        }

        private AudioClip ResolveChoiceClip(int choice, bool release)
        {
            int pool = (choice >> 8) & 0xFF;
            int variation = choice & 0xFF;
            if (release)
            {
                if (!_bank.HasReleaseClips(pool))
                {
                    pool = _bank.ResolveReleasePool(KeySoundCategory.Letter);
                }

                if (!_bank.HasReleaseClips(pool))
                {
                    return null;
                }

                AudioClip[] releaseClips = _bank.ReleaseClips[pool];
                if (variation >= releaseClips.Length)
                {
                    variation = WrapIndex(variation, releaseClips.Length);
                }

                return releaseClips[variation];
            }

            if (!_bank.HasClips(pool))
            {
                pool = _bank.ResolvePool(KeySoundCategory.Letter);
            }

            if (!_bank.HasClips(pool))
            {
                return null;
            }

            AudioClip[] clips = _bank.Clips[pool];
            if (variation >= clips.Length)
            {
                variation = WrapIndex(variation, clips.Length);
            }

            return clips[variation];
        }

        private static int WrapIndex(int variation, int length)
        {
            if (length <= 0)
            {
                return 0;
            }

            return ((variation % length) + length) % length;
        }

        private bool GroupIsActive(int group)
        {
            int start = group * LayersPerVoice;
            for (int layer = 0; layer < LayersPerVoice; layer++)
            {
                AudioSource source = _sources[start + layer];
                if (source != null && source.isPlaying)
                {
                    return true;
                }
            }

            return false;
        }

        private void SetActiveVolumes(float gain)
        {
            for (int i = 0; i < _sources.Length; i++)
            {
                if (_sources[i] != null && _sources[i].isPlaying)
                {
                    _sources[i].volume = gain * _groupGainFactor[i / LayersPerVoice];
                }
            }
        }

        private void RelevelActiveVoices()
        {
            int active = ActiveVoiceCount;
            if (active <= 0)
            {
                return;
            }

            float gain = AudioBudget.NormalizedGain(_soundEnabled, _masterVolume, active, AudioListener.volume);
            if (gain <= 0f)
            {
                StopAll();
                return;
            }

            SetActiveVolumes(gain);
        }

        private int FindFreeGroup()
        {
            for (int group = 0; group < GroupCount; group++)
            {
                if (!GroupIsActive(group))
                {
                    return group;
                }
            }

            return -1;
        }

        private int FindOldestGroup()
        {
            int oldest = 0;
            double oldestStart = double.MaxValue;
            for (int group = 0; group < GroupCount; group++)
            {
                if (GroupIsActive(group) && _groupStartedAt[group] < oldestStart)
                {
                    oldestStart = _groupStartedAt[group];
                    oldest = group;
                }
            }

            return oldest;
        }

        private void StopGroup(int group)
        {
            int start = group * LayersPerVoice;
            for (int layer = 0; layer < LayersPerVoice; layer++)
            {
                AudioSource source = _sources[start + layer];
                if (source == null)
                {
                    continue;
                }

                if (source.isPlaying)
                {
                    source.Stop();
                }

                source.clip = null;
                source.volume = 0f;
            }

            _groupStartedAt[group] = -1.0;
        }

        public void StopAll()
        {
            if (_sources == null)
            {
                return;
            }

            for (int i = 0; i < _sources.Length; i++)
            {
                AudioSource source = _sources[i];
                if (source == null)
                {
                    continue;
                }

                if (source.isPlaying)
                {
                    source.Stop();
                }

                source.clip = null;
                source.volume = 0f;
            }

            if (_groupStartedAt != null)
            {
                for (int group = 0; group < _groupStartedAt.Length; group++)
                {
                    _groupStartedAt[group] = -1.0;
                }
            }

            _previewRemaining = 0;
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            StopAll();
            _bank = null;

            if (_root != null)
            {
                UnityEngine.Object.Destroy(_root);
                _root = null;
            }

            if (_sources != null)
            {
                for (int i = 0; i < _sources.Length; i++)
                {
                    _sources[i] = null;
                }
            }

            _sources = null;
            _groupStartedAt = null;
        }
    }
}
