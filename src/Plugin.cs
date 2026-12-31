using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;
using SkyHook;
using ModEntry = UnityModManagerNet.UnityModManager.ModEntry;
using ModSettings = UnityModManagerNet.UnityModManager.ModSettings;

namespace KeyboardSound
{
    public static class Plugin
    {
        public const string Version = "1.0.0";
        internal const int UpdateStatusNotChecked = 0;
        internal const int UpdateStatusUpToDate = 1;
        internal const int UpdateStatusInstalled = 2;
        internal const int UpdateStatusFailed = 3;
        internal const int UpdateStatusNoRelease = 4;
        private static ModEntry _modEntry;
        private static string _payloadDirectory;
        private static int _updateStatus = UpdateStatusNotChecked;
        private static KeyboardSoundSettings _settings;
        private static PresetLibrary _library;
        private static KeyboardAudioEngine _engine;
        private static HashSet<KeyCode> _disabledKeys = new HashSet<KeyCode>();
        private static readonly HashSet<KeyCode> PressedKeys = new HashSet<KeyCode>();
        private static readonly HashSet<KeyCode> ReleasedKeys = new HashSet<KeyCode>();
        private static readonly HashSet<KeyCode> HeldKeys = new HashSet<KeyCode>();
        private static readonly HashSet<KeyCode> SupplementDownKeys = new HashSet<KeyCode>();
        private static readonly HashSet<KeyCode> SupplementUpKeys = new HashSet<KeyCode>();
        private static readonly HashSet<KeyCode> ForegroundDownHandled = new HashSet<KeyCode>();
        private static readonly HashSet<KeyCode> ForegroundUpHandled = new HashSet<KeyCode>();
        private static int _foregroundInputFrame = -1;
        private static readonly HashSet<KeyCode> EnabledPressedKeys = new HashSet<KeyCode>();
        private static readonly int[] ChoiceBuffer = new int[AudioBudget.LogicalVoiceCount];
        private static readonly float[] PitchBuffer = new float[AudioBudget.LogicalVoiceCount];
        private static readonly float[] GainBuffer = new float[AudioBudget.LogicalVoiceCount];
        private static readonly Dictionary<KeyCode, float> KeyPositions = BuildKeyPositions();
        private static readonly KpsForceModel KpsModel = new KpsForceModel();
        private static readonly AlternatingKeyJitter AlternationJitter = new AlternatingKeyJitter();
        private static readonly RepeatedKeyJitter RepeatedJitter = new RepeatedKeyJitter();
        private static readonly System.Random AlternationRandom = new System.Random();
        private static readonly List<NativeKeyPress> NativePressScratch = new List<NativeKeyPress>(64);
        private static bool _kpsContextActive;
        private static bool _kpsUsingNative;
        private static bool _modActive;
        private static bool _initialBankPending;
        private static bool _audioResetPending;
        private static int _audioResetFrame;
        private static float _audioResetRealtime;
        private static bool _waitForStartupAudioReset;
        private static bool _startupAudioResetSeen;
        private static float _enabledRealtime;
        private static int _enabledFrame;
        private static bool _inputFailed;
        private static bool _inputErrorLogged;
        private static long _triggerCalls;
        private static long _playbackCalls;
        private static double _triggerTotalMicroseconds;
        private static double _triggerMaxMicroseconds;
        private static string _lastMessage;

        internal static KeyboardSoundSettings Settings => _settings;
        internal static PresetLibrary Library => _library;
        internal static KeyboardAudioEngine Engine => _engine;
        internal static bool IsRuntimeReady => _modActive && _library != null && _engine != null;
        internal static bool IsInitialBankPending => _modActive && (_initialBankPending || _audioResetPending);
        internal static string LastMessage => _lastMessage ?? Localization.T("status.ready");
        internal static string UpdateStatusText
        {
            get
            {
                switch (_updateStatus)
                {
                    case UpdateStatusUpToDate:
                        return Localization.T("update.status.up_to_date");
                    case UpdateStatusInstalled:
                        return Localization.T("update.status.installed");
                    case UpdateStatusFailed:
                        return Localization.T("update.status.failed");
                    case UpdateStatusNoRelease:
                        return Localization.T("update.status.no_release");
                    default:
                        return string.Empty;
                }
            }
        }
        internal static long TriggerCalls => _triggerCalls;
        internal static double AverageTriggerMicroseconds => _playbackCalls > 0 ? _triggerTotalMicroseconds / _playbackCalls : 0.0;
        internal static double MaxTriggerMicroseconds => _triggerMaxMicroseconds;
        internal static int ActiveVoiceCount => _engine != null ? _engine.ActiveVoiceCount : 0;
        internal static bool InputErrorLogged => _inputErrorLogged;

        /// <summary>Direct compatibility entry point; UMM uses the stable Bootstrap.Boot.</summary>
        public static bool Load(ModEntry modEntry)
        {
            return InitializeFromBootstrap(
                modEntry,
                modEntry != null ? modEntry.Path : null,
                UpdateStatusNotChecked);
        }

        /// <summary>
        /// Called by the stable KeyboardSound bootstrap after it has selected and
        /// installed a payload. Built-in resources come from payloadDirectory;
        /// Settings.xml and CustomSounds remain in modEntry.Path.
        /// </summary>
        public static bool InitializeFromBootstrap(ModEntry modEntry, string payloadDirectory, int updateStatus)
        {
            if (modEntry == null)
            {
                return false;
            }

            _modEntry = modEntry;
            try
            {
                _payloadDirectory = string.IsNullOrEmpty(payloadDirectory)
                    ? modEntry.Path
                    : Path.GetFullPath(payloadDirectory);
                _updateStatus = updateStatus;
                _settings = ModSettings.Load<KeyboardSoundSettings>(modEntry) ?? new KeyboardSoundSettings();
                _settings.Sanitize();
                Localization.SetLanguage(_settings.Language);
                BuildDisabledKeySet();

                modEntry.OnToggle = OnToggle;
                modEntry.OnGUI = ConfigUI.Draw;
                modEntry.OnHideGUI = OnHideGui;
                modEntry.OnSaveGUI = OnSaveGui;
                modEntry.OnUpdate = OnUpdate;
                modEntry.OnLateUpdate = OnLateUpdate;

                modEntry.Logger.Log(
                    "KeyboardSound " + Version + " core initialized (payload=" + _payloadDirectory +
                    ", updateStatus=" + _updateStatus + ").");
                return true;
            }
            catch (Exception exception)
            {
                _modEntry = null;
                modEntry.Logger.LogException("KeyboardSound failed to initialize.", exception);
                return false;
            }
        }

        private static bool OnToggle(ModEntry modEntry, bool enabled)
        {
            if (!enabled)
            {
                _modActive = false;
                _initialBankPending = false;
                _audioResetPending = false;
                NativeKeyTimestamps.Detach();
                ClearInputState();
                AudioSettings.OnAudioConfigurationChanged -= OnAudioConfigurationChanged;
                DisposeRuntime();
                SaveSettings();
                modEntry.Logger.Log("Disabled.");
                return true;
            }

            try
            {
                NativeKeyTimestamps.Attach();
                DisposeRuntime();
                _settings.Sanitize();
                Localization.SetLanguage(_settings.Language);
                BuildDisabledKeySet();
                _engine = new KeyboardAudioEngine();
                _engine.SetMasterVolume(_settings.MasterVolume);
                _engine.SetReleaseVolume(_settings.ReleaseVolume);
                _engine.SetSoundEnabled(_settings.SoundEnabled);
                _engine.SetSingleSampleMode(_settings.UseSingleSample);

                _library = new PresetLibrary(_payloadDirectory ?? modEntry.Path, modEntry.Path, modEntry.Logger);
                _library.Scan();
                modEntry.Logger.Log(
                    "Settings: sound=" + (_settings.SoundEnabled ? "on" : "off") +
                    ", volume=" + _settings.MasterVolume.ToString("0.00", CultureInfo.InvariantCulture) +
                    ", releaseVolume=" + _settings.ReleaseVolume.ToString("0.00", CultureInfo.InvariantCulture) +
                    ", uiLanguage=" + Localization.Current +
                    ", forceFromKps=" + _settings.ForceFromKps +
                    ", onlyInLevels=" + _settings.OnlyInLevels +
                    ", disabledKeys=" + _disabledKeys.Count +
                    ", requestedPreset=" + _settings.PresetId + ".");

                _modActive = true;
                // Do not create AudioClips here. UMM calls OnToggle during its
                // startup injection, before ADOStartup logs "Setup Audio Settings".
                // Clips created there load without error but play silently until
                // that preset is replaced/reloaded. Defer the initial bank until
                // Unity's audio clock is running (or the safety timeout passes).
                _initialBankPending = true;
                _audioResetPending = false;
                _audioResetFrame = -1;
                string sceneName = SceneManager.GetActiveScene().name;
                _waitForStartupAudioReset = sceneName == "scnSplash";
                _startupAudioResetSeen = false;
                _enabledRealtime = Time.realtimeSinceStartup;
                _enabledFrame = Time.frameCount;
                AudioSettings.OnAudioConfigurationChanged -= OnAudioConfigurationChanged;
                AudioSettings.OnAudioConfigurationChanged += OnAudioConfigurationChanged;
                _inputFailed = false;
                _inputErrorLogged = false;
                _triggerCalls = 0;
                _playbackCalls = 0;
                _triggerTotalMicroseconds = 0.0;
                _triggerMaxMicroseconds = 0.0;
                ClearInputState();
                ConfigUI.NotifyPresetChanged();
                modEntry.Logger.Log(
                    "Enabled. LogicalVoices=" + AudioBudget.LogicalVoiceCount +
                    ", layersPerVoice=" + AudioBudget.LayersPerVoice +
                    ", presets=" + _library.Presets.Count +
                    ", requestedPreset=" + _settings.PresetId +
                    ", initialBankLoad=deferred until game startup/audio reset is complete.");
                return true;
            }
            catch (Exception exception)
            {
                _modActive = false;
                NativeKeyTimestamps.Detach();
                ClearInputState();
                AudioSettings.OnAudioConfigurationChanged -= OnAudioConfigurationChanged;
                DisposeRuntime();
                modEntry.Logger.LogException("KeyboardSound failed to enable.", exception);
                return false;
            }
        }

        private static void OnHideGui(ModEntry modEntry)
        {
            SaveSettings();
        }

        private static void OnSaveGui(ModEntry modEntry)
        {
            SaveSettings();
        }

        private static void OnUpdate(ModEntry modEntry, float deltaTime)
        {
            EnsureInitialBankLoaded();
            if (_engine != null)
            {
                _engine.TickScheduledPreview(Time.unscaledTime);
            }

            if (!_modActive || _inputFailed || _engine == null || _settings == null)
            {
                return;
            }

            if (!_settings.SoundEnabled)
            {
                UpdateKpsCapture(false, false);
                HeldKeys.Clear();
                return;
            }

            // Only the foreground-wide mode can safely be read in OnUpdate:
            // it depends solely on Unity's frame-latched Input. The level-only
            // mode keeps using OnLateUpdate so the game's own input snapshots
            // and gameplay state are already current for that frame.
            if (_settings.OnlyInLevels)
            {
                return;
            }

            if (!Application.isFocused)
            {
                UpdateKpsCapture(false, false);
                HeldKeys.Clear();
                ForegroundDownHandled.Clear();
                ForegroundUpHandled.Clear();
                _foregroundInputFrame = Time.frameCount;
                return;
            }

            try
            {
                _foregroundInputFrame = Time.frameCount;
                ForegroundDownHandled.Clear();
                ForegroundUpHandled.Clear();
                UpdateKpsCapture(true, true);

                GameKeySource.CollectForegroundKeyboard(PressedKeys);
                GameKeySource.CollectForegroundReleasedKeyboard(ReleasedKeys);
                foreach (KeyCode key in PressedKeys)
                {
                    ForegroundDownHandled.Add(key);
                }

                foreach (KeyCode key in ReleasedKeys)
                {
                    ForegroundUpHandled.Add(key);
                }

                ProcessInputSets(PressedKeys, ReleasedKeys);
            }
            catch (Exception exception)
            {
                ReportInputException(exception);
            }
        }

        private static void OnLateUpdate(ModEntry modEntry, float deltaTime)
        {
            EnsureInitialBankLoaded();
            if (_engine != null)
            {
                _engine.TickScheduledPreview(Time.unscaledTime);
            }

            if (!_modActive || _inputFailed || _engine == null || _settings == null)
            {
                return;
            }

            if (!_settings.SoundEnabled)
            {
                UpdateKpsCapture(false, false);
                HeldKeys.Clear();
                return;
            }

            if (!Application.isFocused)
            {
                UpdateKpsCapture(false, false);
                HeldKeys.Clear();
                return;
            }

            try
            {
                if (_settings.OnlyInLevels)
                {
                    bool gateOpen = GameKeySource.IsLevelGameplayGateOpen();
                    UpdateKpsCapture(gateOpen, true);
                    if (!gateOpen)
                    {
                        HeldKeys.Clear();
                        return;
                    }

                    GameKeySource.CollectPressedKeys(PressedKeys);
                    GameKeySource.CollectReleasedKeys(ReleasedKeys);
                    ProcessInputSets(PressedKeys, ReleasedKeys);
                    return;
                }

                UpdateKpsCapture(true, true);

                // Foreground Unity Input (down and up) was already processed
                // in OnUpdate. Keep only the game's accepted snapshot as a
                // late supplement for asynchronous keys inside a gameplay
                // window, and drop keys already handled earlier this frame.
                if (!GameKeySource.IsLevelGameplayGateOpen() || _foregroundInputFrame != Time.frameCount)
                {
                    return;
                }

                SupplementDownKeys.Clear();
                SupplementUpKeys.Clear();
                GameKeySource.CollectPressedKeys(SupplementDownKeys);
                GameKeySource.CollectReleasedKeys(SupplementUpKeys);
                if (_foregroundInputFrame == Time.frameCount)
                {
                    foreach (KeyCode key in ForegroundDownHandled)
                    {
                        SupplementDownKeys.Remove(key);
                    }

                    foreach (KeyCode key in ForegroundUpHandled)
                    {
                        SupplementUpKeys.Remove(key);
                    }
                }

                ProcessInputSets(SupplementDownKeys, SupplementUpKeys);
            }
            catch (Exception exception)
            {
                ReportInputException(exception);
            }
        }

        private static void ProcessInputSets(HashSet<KeyCode> pressed, HashSet<KeyCode> released)
        {
            if (pressed.Count > 0)
            {
                EmitDownKeys(pressed);
            }

            if (released.Count > 0)
            {
                EmitReleaseKeys(released);
            }
        }

        private static float NextPressForceGain(double fallbackKps)
        {
            if (_kpsUsingNative)
            {
                return KpsModel.CurrentGainOrFallback(fallbackKps);
            }

            // Without native async timestamps, the best clock available is the
            // current frame time when the press was actually observed.
            return KpsModel.RegisterPress(Time.unscaledTimeAsDouble, fallbackKps);
        }

        /// <summary>
        /// Independent uniform random gain for one eligible two-key-alternating
        /// or repeated-single-key sound event: -1.0 dB .. +1.0 dB. Called only
        /// on the main thread.
        /// </summary>
        private static float NextRandomJitterGain()
        {
            double dbOffset = (AlternationRandom.NextDouble() * 2.0 - 1.0) *
                              AlternatingKeyJitter.MaxJitterDb;
            return AlternatingKeyJitter.GainForDbOffset((float)dbOffset);
        }

        private static void UpdateKpsCapture(bool contextActive, bool processNative)
        {
            bool featureActive = contextActive && _modActive && _settings != null &&
                                 _settings.SoundEnabled && _settings.ForceFromKps;
            bool useNative = featureActive && IsAsyncNativeInputActive();
            if (featureActive != _kpsContextActive || useNative != _kpsUsingNative)
            {
                KpsModel.Reset();
                AlternationJitter.Reset();
                RepeatedJitter.Reset();
                NativeKeyTimestamps.Clear();
                _kpsContextActive = featureActive;
                _kpsUsingNative = useNative;
            }

            NativeKeyTimestamps.SetCaptureEnabled(featureActive && useNative);
            if (!featureActive || !useNative)
            {
                NativeKeyTimestamps.Clear();
                return;
            }

            if (!processNative)
            {
                return;
            }

            NativePressScratch.Clear();
            NativeKeyTimestamps.DrainPresses(NativePressScratch);
            if (NativePressScratch.Count == 0)
            {
                return;
            }

            double fallbackKps = GetBpmFallbackKps();
            for (int i = 0; i < NativePressScratch.Count; i++)
            {
                NativeKeyPress press = NativePressScratch[i];
                KeyCode key = SkyHookKeyMapper.SkyHookKeyToUnityKey(press.Label);
                if (!KeyCatalog.IsKeyboardKey(key) || _disabledKeys.Contains(key))
                {
                    continue;
                }

                KpsModel.RegisterPress(press.TimeSeconds, fallbackKps);
            }

            NativePressScratch.Clear();
        }

        private static bool IsAsyncNativeInputActive()
        {
            try
            {
                return RDInput.asyncKeyboard != null &&
                       Persistence.GetChosenAsynchronousInput() &&
                       AsyncInputManager.isActive;
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>
        /// Estimated single-key-rate from the game's live effective tempo. Used
        /// only when this press has no usable recent press interval. The game's
        /// effective beat rate is base BPM * current planet speed multiplier *
        /// song pitch; KPS is that value divided by 60.
        /// </summary>
        private static double GetBpmFallbackKps()
        {
            try
            {
                scrConductor conductor = scrConductor.instance;
                if (conductor == null || conductor.bpm <= 0f ||
                    float.IsNaN(conductor.bpm) || float.IsInfinity(conductor.bpm))
                {
                    return 0.0;
                }

                float pitch = 1f;
                if (conductor.song != null)
                {
                    pitch = conductor.song.pitch;
                }

                double speed = 1.0;
                scrController controller = scrController.instance;
                if (controller != null)
                {
                    scrPlayer player = controller.playerOne;
                    if (player != null && player.planetarySystem != null)
                    {
                        speed = player.planetarySystem.speed;
                    }
                }

                if (pitch <= 0f || float.IsNaN(pitch) || float.IsInfinity(pitch) ||
                    speed <= 0.0 || double.IsNaN(speed) || double.IsInfinity(speed))
                {
                    return 0.0;
                }

                double effectiveBpm = (double)conductor.bpm * speed * pitch;
                if (effectiveBpm <= 0.0 || double.IsNaN(effectiveBpm) || double.IsInfinity(effectiveBpm))
                {
                    return 0.0;
                }

                return effectiveBpm / 60.0;
            }
            catch (Exception)
            {
                // BPM is only a fallback estimate; a transient game-state read
                // failure must never prevent the key sound itself from playing.
                return 0.0;
            }
        }

        private static void ResetKpsSimulation()
        {
            KpsModel.Reset();
            AlternationJitter.Reset();
            RepeatedJitter.Reset();
            _kpsContextActive = false;
            _kpsUsingNative = false;
            NativeKeyTimestamps.SetCaptureEnabled(false);
            NativeKeyTimestamps.Clear();
        }

        internal static string KpsDiagnosticText
        {
            get
            {
                if (_settings == null)
                {
                    return Localization.T("kps.uninitialized");
                }

                if (!_settings.ForceFromKps)
                {
                    return Localization.T("kps.disabled");
                }

                if (!_kpsContextActive)
                {
                    return Localization.T("kps.inactive");
                }

                double fallbackKps = GetBpmFallbackKps();
                double kps = KpsModel.HasHistory ? KpsModel.CurrentKps : fallbackKps;
                string phase = KpsModel.HasMeasuredKps
                    ? Localization.T("kps.measured")
                    : Localization.T("kps.bpm");
                string source = _kpsUsingNative
                    ? Localization.T("kps.source.native")
                    : Localization.T("kps.source.frame");
                int tier = KpsForceModel.TierForKps(kps);
                float gain = KpsForceModel.GainForKps(kps);
                double decibels = 20.0 * Math.Log10(Math.Max(gain, 0.0001f));
                return Localization.F(
                    "kps.line",
                    kps.ToString("0.00", CultureInfo.InvariantCulture),
                    phase,
                    source,
                    tier + 1,
                    decibels.ToString("0.0", CultureInfo.InvariantCulture));
            }
        }

        private static void EmitDownKeys(HashSet<KeyCode> pressed)
        {
            LoadedSoundBank bank = _library != null ? _library.CurrentBank : null;
            if (bank == null)
            {
                return;
            }

            EnabledPressedKeys.Clear();
            foreach (KeyCode key in pressed)
            {
                if (!_disabledKeys.Contains(key))
                {
                    EnabledPressedKeys.Add(key);
                }
            }

            int count = EnabledPressedKeys.Count;
            if (count == 0)
            {
                return;
            }

            bool simulateForce = _settings.ForceFromKps && _kpsContextActive;
            double fallbackKps = simulateForce ? GetBpmFallbackKps() : 0.0;
            double pressTime = Time.unscaledTimeAsDouble;
            bool isChord = count > 1;
            if (simulateForce && isChord)
            {
                AlternationJitter.RegisterChord(pressTime);
                RepeatedJitter.RegisterChord(pressTime);
            }
            int chosen = 0;
            int selectionLimit = Math.Min(count, AudioBudget.LogicalVoiceCount);
            if (_settings.UseSingleSample)
            {
                int pool = bank.HasClips(bank.PreviewPool)
                    ? bank.PreviewPool
                    : bank.ResolvePool(KeySoundCategory.Letter);
                if (!bank.HasClips(pool))
                {
                    return;
                }

                foreach (KeyCode key in EnabledPressedKeys)
                {
                    if (chosen >= selectionLimit)
                    {
                        break;
                    }

                    ChoiceBuffer[chosen] = pool << 8;
                    PitchBuffer[chosen] = 1f;
                    float forceGain = simulateForce ? NextPressForceGain(fallbackKps) : 1f;
                    if (simulateForce && !isChord)
                    {
                        AlternationJitter.RegisterPress(pressTime, (int)key);
                        RepeatedJitter.RegisterPress(pressTime, (int)key);
                        double currentKps = KpsModel.CurrentKpsOrFallback(fallbackKps);
                        if (AlternationJitter.IsEligible(pressTime, currentKps, (int)key) ||
                            RepeatedJitter.IsEligible(pressTime, (int)key))
                        {
                            forceGain *= NextRandomJitterGain();
                        }
                    }

                    GainBuffer[chosen] = forceGain;
                    chosen++;
                    HeldKeys.Add(key);
                }
            }
            else
            {
                foreach (KeyCode key in EnabledPressedKeys)
                {
                    if (chosen >= selectionLimit)
                    {
                        break;
                    }

                    int requestedPool = (int)KeyCatalog.GetSoundCategory(key);
                    int pool = bank.ResolvePool((KeySoundCategory)requestedPool);
                    int poolSamples = bank.Clips[pool].Length;
                    if (poolSamples <= 0)
                    {
                        continue;
                    }

                    float position = PositionOf(key);
                    int variation = key == KeyCode.Space
                        ? LongestClipIndex(bank.Clips[pool])
                        : SampleVariationSelector.SpatialIndex(position, poolSamples);
                    variation = SampleVariationSelector.ApplyPrimaryOverride(
                        _library.CurrentPresetId, pool, (int)key, variation, poolSamples);
                    ChoiceBuffer[chosen] = (pool << 8) | variation;
                    PitchBuffer[chosen] = SampleVariationSelector.SpatialPitch(position);
                    float forceGain = simulateForce ? NextPressForceGain(fallbackKps) : 1f;
                    if (simulateForce && !isChord)
                    {
                        AlternationJitter.RegisterPress(pressTime, (int)key);
                        RepeatedJitter.RegisterPress(pressTime, (int)key);
                        double currentKps = KpsModel.CurrentKpsOrFallback(fallbackKps);
                        if (AlternationJitter.IsEligible(pressTime, currentKps, (int)key) ||
                            RepeatedJitter.IsEligible(pressTime, (int)key))
                        {
                            forceGain *= NextRandomJitterGain();
                        }
                    }

                    GainBuffer[chosen] = SampleVariationSelector.SpatialGain(position) * forceGain;
                    chosen++;
                    HeldKeys.Add(key);
                }
            }

            if (chosen == 0)
            {
                return;
            }

            long start = Stopwatch.GetTimestamp();
            _engine.Emit(ChoiceBuffer, chosen, false, PitchBuffer, GainBuffer);
            RecordPlayback(chosen, start);
        }

        private static void EmitReleaseKeys(HashSet<KeyCode> released)
        {
            LoadedSoundBank bank = _library != null ? _library.CurrentBank : null;
            if (bank == null || bank.TotalReleaseClipCount <= 0)
            {
                HeldKeys.ExceptWith(released);
                return;
            }

            int chosen = 0;
            int selectionLimit = Math.Min(released.Count, AudioBudget.LogicalVoiceCount);
            bool simulateForce = _settings.ForceFromKps && _kpsContextActive;
            double fallbackKps = simulateForce ? GetBpmFallbackKps() : 0.0;
            double releaseTime = simulateForce ? Time.unscaledTimeAsDouble : 0.0;
            double releaseKps = simulateForce ? KpsModel.CurrentKpsOrFallback(fallbackKps) : 0.0;
            if (_settings.UseSingleSample)
            {
                int pool = bank.ResolveReleasePool(KeySoundCategory.Letter);
                if (!bank.HasReleaseClips(pool))
                {
                    HeldKeys.ExceptWith(released);
                    return;
                }

                foreach (KeyCode key in released)
                {
                    if (!HeldKeys.Contains(key))
                    {
                        continue;
                    }

                    HeldKeys.Remove(key);
                    if (chosen >= selectionLimit)
                    {
                        continue;
                    }

                    ChoiceBuffer[chosen] = pool << 8;
                    PitchBuffer[chosen] = 1f;
                    float releaseGain = 1f;
                    if (simulateForce &&
                        (AlternationJitter.IsEligible(releaseTime, releaseKps, (int)key) ||
                         RepeatedJitter.IsEligible(releaseTime, (int)key)))
                    {
                        releaseGain *= NextRandomJitterGain();
                    }

                    GainBuffer[chosen] = releaseGain;
                    chosen++;
                }
            }
            else
            {
                foreach (KeyCode key in released)
                {
                    if (!HeldKeys.Remove(key))
                    {
                        continue;
                    }

                    if (chosen >= selectionLimit)
                    {
                        continue;
                    }

                    int requestedPool = (int)KeyCatalog.GetSoundCategory(key);
                    int pool = bank.ResolveReleasePool((KeySoundCategory)requestedPool);
                    if (!bank.HasReleaseClips(pool))
                    {
                        continue;
                    }

                    int poolSamples = bank.ReleaseClips[pool].Length;
                    if (poolSamples <= 0)
                    {
                        continue;
                    }

                    float position = PositionOf(key);
                    int variation = key == KeyCode.Space
                        ? LongestClipIndex(bank.ReleaseClips[pool])
                        : SampleVariationSelector.SpatialIndex(position, poolSamples);
                    ChoiceBuffer[chosen] = (pool << 8) | variation;
                    PitchBuffer[chosen] = SampleVariationSelector.SpatialPitch(position);
                    float releaseGain = SampleVariationSelector.SpatialGain(position);
                    if (simulateForce &&
                        (AlternationJitter.IsEligible(releaseTime, releaseKps, (int)key) ||
                         RepeatedJitter.IsEligible(releaseTime, (int)key)))
                    {
                        releaseGain *= NextRandomJitterGain();
                    }

                    GainBuffer[chosen] = releaseGain;
                    chosen++;
                }
            }

            if (chosen == 0)
            {
                return;
            }

            long start = Stopwatch.GetTimestamp();
            _engine.Emit(ChoiceBuffer, chosen, true, PitchBuffer, GainBuffer);
            RecordPlayback(chosen, start);
        }

        private static void RecordPlayback(int chosen, long start)
        {
            long elapsed = Stopwatch.GetTimestamp() - start;
            double microseconds = elapsed * 1000000.0 / Stopwatch.Frequency;
            _triggerCalls += chosen;
            _playbackCalls++;
            _triggerTotalMicroseconds += microseconds;
            if (microseconds > _triggerMaxMicroseconds)
            {
                _triggerMaxMicroseconds = microseconds;
            }
        }

        private static void ReportInputException(Exception exception)
        {
            HeldKeys.Clear();
            ResetKpsSimulation();
            if (!_inputErrorLogged)
            {
                _inputErrorLogged = true;
                _inputFailed = true;
                if (_modEntry != null)
                {
                    _modEntry.Logger.LogException("Input snapshot failed; key sounds are paused until re-enabled.", exception);
                }
            }
        }

        private static void ClearInputState()
        {
            HeldKeys.Clear();
            PressedKeys.Clear();
            ReleasedKeys.Clear();
            SupplementDownKeys.Clear();
            SupplementUpKeys.Clear();
            ForegroundDownHandled.Clear();
            ForegroundUpHandled.Clear();
            EnabledPressedKeys.Clear();
            _foregroundInputFrame = -1;
            ResetKpsSimulation();
        }

        private static Dictionary<KeyCode, float> BuildKeyPositions()
        {
            var map = new Dictionary<KeyCode, float>();
            for (int i = 0; i < KeyboardLayout.Keys.Length; i++)
            {
                KeyboardKeySpec spec = KeyboardLayout.Keys[i];
                float center = spec.X + spec.Width * 0.5f;
                float position = 0.8f * Mathf.Clamp01(center / KeyboardLayout.UnitsWide) +
                                 0.2f * Mathf.Clamp01(spec.Row / 5f);
                map[spec.Code] = Mathf.Clamp01(position);
            }

            return map;
        }

        private static float PositionOf(KeyCode key)
        {
            float position;
            if (KeyPositions.TryGetValue(key, out position))
            {
                return position;
            }

            // Keys outside the displayed 104-key layout (media/extra keys)
            // have no physical coordinate in the table. Keep them deterministic
            // and distributed across the pool.
            unchecked
            {
                uint hash = (uint)(int)key * 2654435761u;
                return hash / 4294967296f;
            }
        }

        private static int LongestClipIndex(AudioClip[] clips)
        {
            if (clips == null || clips.Length <= 1)
            {
                return 0;
            }

            int best = 0;
            float bestLength = clips[0] != null ? clips[0].length : 0f;
            for (int i = 1; i < clips.Length; i++)
            {
                float length = clips[i] != null ? clips[i].length : 0f;
                if (length > bestLength)
                {
                    best = i;
                    bestLength = length;
                }
            }

            return best;
        }

        internal static void SelectPreset(string requestedId)
        {
            if (!IsRuntimeReady)
            {
                return;
            }

            _engine.SetBank(null);
            string selectedId;
            string error;
            bool ok = _library.Select(requestedId, out selectedId, out error);
            _engine.SetBank(ok ? _library.CurrentBank : null);
            HeldKeys.Clear();
            _settings.PresetId = selectedId;
            _initialBankPending = false;
            _audioResetPending = false;

            if (!string.IsNullOrEmpty(error))
            {
                _lastMessage = Localization.F("status.preset_hint", error);
            }
            else
            {
                _lastMessage = Localization.F(
                    "status.preset_selected",
                    Localization.PresetName(_library.CurrentPresetId, _library.CurrentPresetName));
            }

            ConfigUI.NotifyPresetChanged();
        }

        internal static void ReloadPresets()
        {
            if (!IsRuntimeReady)
            {
                return;
            }

            _engine.SetBank(null);
            _library.Scan();
            string selectedId;
            string error;
            bool ok = _library.Select(_settings.PresetId, out selectedId, out error);
            _engine.SetBank(ok ? _library.CurrentBank : null);
            HeldKeys.Clear();
            _settings.PresetId = selectedId;
            _initialBankPending = false;
            _audioResetPending = false;

            if (!string.IsNullOrEmpty(error))
            {
                _lastMessage = Localization.F("status.preset_hint", error);
            }
            else
            {
                _lastMessage = Localization.F("status.scan_complete", _library.Presets.Count, _library.CustomCount);
            }

            ConfigUI.NotifyPresetChanged();
            SaveSettings();
        }

        internal static void PreviewSelected(int count)
        {
            EnsureInitialBankLoaded();
            if (_engine == null)
            {
                return;
            }

            if (count <= 1)
            {
                // Immediate, so a single click never depends on the OnUpdate
                // preview scheduler or on whether the game is paused.
                _engine.PreviewNow();
            }
            else
            {
                _engine.SchedulePreview(count);
            }
        }

        internal static void SetSoundEnabled(bool enabled)
        {
            _settings.SoundEnabled = enabled;
            ResetKpsSimulation();
            if (!enabled)
            {
                HeldKeys.Clear();
            }

            if (_engine != null)
            {
                _engine.SetSoundEnabled(enabled);
            }
        }

        internal static void SetMasterVolume(float volume)
        {
            if (float.IsNaN(volume) || float.IsInfinity(volume))
            {
                volume = KeyboardSoundSettings.DefaultMasterVolume;
            }

            _settings.MasterVolume = Mathf.Clamp01(volume);
            if (_engine != null)
            {
                _engine.SetMasterVolume(_settings.MasterVolume);
            }
        }

        internal static void SetReleaseVolume(float volume)
        {
            if (float.IsNaN(volume) || float.IsInfinity(volume))
            {
                volume = KeyboardSoundSettings.DefaultReleaseVolume;
            }

            _settings.ReleaseVolume = Mathf.Clamp01(volume);
            if (_engine != null)
            {
                _engine.SetReleaseVolume(_settings.ReleaseVolume);
            }
        }

        internal static void SetOnlyInLevels(bool onlyInLevels)
        {
            _settings.OnlyInLevels = onlyInLevels;
            ClearInputState();
        }

        internal static void SetUseSingleSample(bool enabled)
        {
            _settings.UseSingleSample = enabled;
            if (_engine != null)
            {
                _engine.SetSingleSampleMode(enabled);
            }
        }

        internal static void SetForceFromKps(bool enabled)
        {
            _settings.ForceFromKps = enabled;
            ResetKpsSimulation();
        }

        internal static void SetLanguage(string language)
        {
            if (_settings == null)
            {
                return;
            }

            string normalized = Localization.SetLanguage(language);
            if (string.Equals(_settings.Language, normalized, StringComparison.Ordinal))
            {
                return;
            }

            _settings.Language = normalized;
            _lastMessage = null;
            SaveSettings();
        }

        internal static bool IsKeyEnabled(KeyCode key)
        {
            return !_disabledKeys.Contains(key);
        }

        internal static void SetKeyEnabled(KeyCode key, bool enabled)
        {
            if (!KeyCatalog.IsKeyboardKey(key))
            {
                return;
            }

            if (enabled)
            {
                _disabledKeys.Remove(key);
            }
            else
            {
                _disabledKeys.Add(key);
            }
        }

        internal static void SetAllKeysEnabled(bool enabled)
        {
            if (enabled)
            {
                _disabledKeys.Clear();
                return;
            }

            for (int i = 0; i < KeyCatalog.Keys.Length; i++)
            {
                _disabledKeys.Add(KeyCatalog.Keys[i]);
            }
        }

        internal static void ResetTriggerStats()
        {
            _triggerCalls = 0;
            _playbackCalls = 0;
            _triggerTotalMicroseconds = 0.0;
            _triggerMaxMicroseconds = 0.0;
        }

        internal static void SaveSettings()
        {
            if (_modEntry == null || _settings == null)
            {
                return;
            }

            try
            {
                _settings.DisabledKeys = KeysToNames(_disabledKeys);
                _settings.Sanitize();
                ModSettings.Save(_settings, _modEntry);
            }
            catch (Exception exception)
            {
                _modEntry.Logger.LogException("Failed to save KeyboardSound settings.", exception);
            }
        }

        internal static void SaveFromUi()
        {
            SaveSettings();
            _lastMessage = Localization.T("status.saved");
        }

        /// <summary>
        /// Loads the saved preset once the game is actually running. Called from
        /// Update/LateUpdate and before a manual preview, so it never depends on
        /// the user clicking another preset to recover the startup preset.
        /// </summary>
        private static void EnsureInitialBankLoaded()
        {
            if (!_modActive || _engine == null || _library == null || _settings == null)
            {
                return;
            }

            if (!_initialBankPending && !_audioResetPending)
            {
                return;
            }

            if (Time.frameCount < _enabledFrame + 2)
            {
                return;
            }

            bool audioClockRunning = AudioSettings.dspTime > 0.0 && AudioSettings.outputSampleRate > 0;
            bool listenerPresent = UnityEngine.Object.FindFirstObjectByType<AudioListener>() != null;

            if (_initialBankPending)
            {
                // ADOFAI's scnSplash.GoToMenu() calls AudioSettings.Reset with the
                // saved DSP buffer size. AudioClips created before that Reset
                // load successfully but stay silent. Do not create the initial
                // bank until the splash scene is gone and the reset callback has
                // been observed (or a 10 s safety fallback expires).
                string sceneName = SceneManager.GetActiveScene().name;
                if (string.IsNullOrEmpty(sceneName) || sceneName == "scnSplash" || sceneName == "scnLoading")
                {
                    return;
                }

                if (_waitForStartupAudioReset && !_startupAudioResetSeen &&
                    Time.realtimeSinceStartup - _enabledRealtime < 10.0f)
                {
                    return;
                }

                if (!(audioClockRunning && listenerPresent) &&
                    Time.realtimeSinceStartup - _enabledRealtime < 10.0f)
                {
                    return;
                }

                _initialBankPending = false;
                _audioResetPending = false;
                SelectPreset(_settings.PresetId);
                if (_modEntry != null)
                {
                    _modEntry.Logger.Log(
                        "Initial preset loaded after game startup: resolvedPreset=" + _library.CurrentPresetId +
                        ", bankLoaded=" + _library.HasBank +
                        ", samples=" + (_library.CurrentBank != null ? _library.CurrentBank.TotalClipCount + _library.CurrentBank.TotalReleaseClipCount : 0) +
                        " (down=" + (_library.CurrentBank != null ? _library.CurrentBank.TotalClipCount : 0) +
                        ", release=" + (_library.CurrentBank != null ? _library.CurrentBank.TotalReleaseClipCount : 0) + ")" +
                        ", scene=" + sceneName +
                        ", startupAudioResetSeen=" + _startupAudioResetSeen + ".");
                }

                return;
            }

            // A later audio configuration change (output device, DSP buffer,
            // etc.) calls AudioSettings.Reset again. Recreate the bank from disk
            // on the following frame; selecting from the cached bank would hand
            // back the invalidated clips.
            if (Time.frameCount <= _audioResetFrame)
            {
                return;
            }

            if (!(audioClockRunning && listenerPresent) &&
                Time.realtimeSinceStartup - _audioResetRealtime < 3.0f)
            {
                return;
            }

            _audioResetPending = false;
            _engine.SetBank(null);
            _library.Scan();
            SelectPreset(_settings.PresetId);
            if (_modEntry != null)
            {
                _modEntry.Logger.Log(
                    "Reloaded preset after audio configuration change: resolvedPreset=" + _library.CurrentPresetId +
                    ", bankLoaded=" + _library.HasBank +
                    ", samples=" + (_library.CurrentBank != null ? _library.CurrentBank.TotalClipCount + _library.CurrentBank.TotalReleaseClipCount : 0) +
                    " (down=" + (_library.CurrentBank != null ? _library.CurrentBank.TotalClipCount : 0) +
                    ", release=" + (_library.CurrentBank != null ? _library.CurrentBank.TotalReleaseClipCount : 0) + ").");
            }
        }

        private static void OnAudioConfigurationChanged(bool deviceWasChanged)
        {
            if (!_modActive)
            {
                return;
            }

            _audioResetPending = true;
            _audioResetFrame = Time.frameCount;
            _audioResetRealtime = Time.realtimeSinceStartup;
            if (_initialBankPending)
            {
                _startupAudioResetSeen = true;
            }

            if (_modEntry != null)
            {
                _modEntry.Logger.Log(
                    "Audio configuration changed (deviceWasChanged=" + deviceWasChanged +
                    "); bank will be recreated after the reset.");
            }
        }

        private static void BuildDisabledKeySet()
        {
            _disabledKeys = new HashSet<KeyCode>();
            if (_settings.DisabledKeys == null)
            {
                return;
            }

            foreach (string entry in _settings.DisabledKeys)
            {
                KeyCode key;
                if (KeyCatalog.TryParseConfigKey(entry, out key))
                {
                    _disabledKeys.Add(key);
                }
            }
        }

        private static List<string> KeysToNames(HashSet<KeyCode> keys)
        {
            var result = new List<string>(keys.Count);
            for (int i = 0; i < KeyCatalog.Keys.Length; i++)
            {
                KeyCode key = KeyCatalog.Keys[i];
                if (keys.Contains(key))
                {
                    result.Add(key.ToString());
                }
            }

            return result;
        }

        private static void DisposeRuntime()
        {
            if (_engine != null)
            {
                _engine.Dispose();
                _engine = null;
            }

            if (_library != null)
            {
                _library.Dispose();
                _library = null;
            }
        }
    }
}
