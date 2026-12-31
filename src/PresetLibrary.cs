using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using ModEntry = UnityModManagerNet.UnityModManager.ModEntry;

namespace KeyboardSound
{
    /// <summary>
    /// One selectable preset. A preset is a bank of real key recordings grouped
    /// into six pools: letter, space, enter, backspace, modifier and general.
    /// </summary>
    internal sealed class SoundPreset
    {
        // Built-in down banks use a larger vocabulary. Custom banks keep the
        // original, conservative limits so user folders cannot accidentally
        // allocate hundreds of long clips. Release (key-up) banks have their
        // own, smaller caps.
        public const int MaximumBuiltInSamplesPerPool = 128;
        public const int MaximumBuiltInSamplesPerBank = 256;
        public const int MaximumCustomSamplesPerPool = 32;
        public const int MaximumCustomSamplesPerBank = 64;
        public const int MaximumBuiltInReleasePerPool = 32;
        public const int MaximumBuiltInReleasePerBank = 128;
        public const int MaximumCustomReleasePerPool = 16;
        public const int MaximumCustomReleasePerBank = 64;

        private readonly List<string>[] _paths;
        private readonly List<string>[] _releasePaths;
        private readonly int _maxSamplesPerPool;
        private readonly int _maxSamplesPerBank;
        private readonly int _maxReleasePerPool;
        private readonly int _maxReleasePerBank;

        public readonly string Id;
        public readonly string DisplayName;
        public readonly string Description;
        public readonly string SourceLocation;
        public readonly bool IsBuiltIn;

        public int SampleCount { get; private set; }
        public int ReleaseSampleCount { get; private set; }
        public int PreviewPool { get; private set; }

        public SoundPreset(string id, string displayName, string description, string sourceLocation, bool isBuiltIn)
        {
            Id = id;
            DisplayName = displayName;
            Description = description;
            SourceLocation = sourceLocation;
            IsBuiltIn = isBuiltIn;
            _maxSamplesPerPool = isBuiltIn ? MaximumBuiltInSamplesPerPool : MaximumCustomSamplesPerPool;
            _maxSamplesPerBank = isBuiltIn ? MaximumBuiltInSamplesPerBank : MaximumCustomSamplesPerBank;
            _maxReleasePerPool = isBuiltIn ? MaximumBuiltInReleasePerPool : MaximumCustomReleasePerPool;
            _maxReleasePerBank = isBuiltIn ? MaximumBuiltInReleasePerBank : MaximumCustomReleasePerBank;
            _paths = new List<string>[KeySoundCategoryInfo.Count];
            _releasePaths = new List<string>[KeySoundCategoryInfo.Count];
            for (int i = 0; i < _paths.Length; i++)
            {
                _paths[i] = new List<string>();
                _releasePaths[i] = new List<string>();
            }

            PreviewPool = (int)KeySoundCategory.Letter;
        }

        public IReadOnlyList<string> PathsAt(int pool)
        {
            return _paths[pool];
        }

        public IReadOnlyList<string> ReleasePathsAt(int pool)
        {
            return _releasePaths[pool];
        }

        /// <summary>Adds a sample while enforcing the bank's per-pool/total caps.</summary>
        public bool TryAddPath(int pool, string path)
        {
            if (pool < 0 || pool >= _paths.Length)
            {
                return false;
            }

            if (_paths[pool].Count >= _maxSamplesPerPool || SampleCount >= _maxSamplesPerBank)
            {
                return false;
            }

            _paths[pool].Add(path);
            SampleCount++;
            return true;
        }

        /// <summary>Adds a key-up (release) sample with its own caps.</summary>
        public bool TryAddReleasePath(int pool, string path)
        {
            if (pool < 0 || pool >= _releasePaths.Length)
            {
                return false;
            }

            if (_releasePaths[pool].Count >= _maxReleasePerPool ||
                ReleaseSampleCount >= _maxReleasePerBank)
            {
                return false;
            }

            _releasePaths[pool].Add(path);
            ReleaseSampleCount++;
            return true;
        }

        public void FinishScan()
        {
            for (int i = 0; i < _paths.Length; i++)
            {
                _paths[i].Sort(StringComparer.OrdinalIgnoreCase);
                _releasePaths[i].Sort(StringComparer.OrdinalIgnoreCase);
            }

            SampleCount = 0;
            ReleaseSampleCount = 0;
            for (int i = 0; i < _paths.Length; i++)
            {
                SampleCount += _paths[i].Count;
                ReleaseSampleCount += _releasePaths[i].Count;
            }

            // Prefer a letter take for previews, then a general bank, then any pool.
            int[] preference =
            {
                (int)KeySoundCategory.Letter,
                (int)KeySoundCategory.General,
                (int)KeySoundCategory.Space,
                (int)KeySoundCategory.Enter,
                (int)KeySoundCategory.Backspace,
                (int)KeySoundCategory.Modifier,
            };
            PreviewPool = preference[0];
            for (int i = 0; i < preference.Length; i++)
            {
                if (_paths[preference[i]].Count > 0)
                {
                    PreviewPool = preference[i];
                    break;
                }
            }
        }
    }

    /// <summary>In-memory AudioClips and pool resolution for the selected preset.</summary>
    internal sealed class LoadedSoundBank
    {
        public readonly AudioClip[][] Clips = new AudioClip[KeySoundCategoryInfo.Count][];
        public readonly AudioClip[][] ReleaseClips = new AudioClip[KeySoundCategoryInfo.Count][];
        public int PreviewPool { get; set; }
        public int TotalClipCount { get; set; }
        public int TotalReleaseClipCount { get; set; }

        public LoadedSoundBank()
        {
            for (int i = 0; i < Clips.Length; i++)
            {
                Clips[i] = new AudioClip[0];
                ReleaseClips[i] = new AudioClip[0];
            }
        }

        public bool HasClips(int pool)
        {
            return pool >= 0 && pool < Clips.Length && Clips[pool] != null && Clips[pool].Length > 0;
        }

        public bool HasReleaseClips(int pool)
        {
            return pool >= 0 && pool < ReleaseClips.Length &&
                   ReleaseClips[pool] != null && ReleaseClips[pool].Length > 0;
        }

        /// <summary>
        /// Falls back from a missing recorded key shape to a general (unprefixed
        /// custom) pool, then to letters, then to any available pool.
        /// </summary>
        public int ResolvePool(KeySoundCategory category)
        {
            int requested = (int)category;
            if (HasClips(requested))
            {
                return requested;
            }

            // A wide-key recording made for Space is also the right material
            // when Enter/Backspace have no dedicated takes (e.g. a source that
            // only provides one shared wide-key group).
            if ((category == KeySoundCategory.Enter || category == KeySoundCategory.Backspace) &&
                HasClips((int)KeySoundCategory.Space))
            {
                return (int)KeySoundCategory.Space;
            }

            int general = (int)KeySoundCategory.General;
            if (HasClips(general))
            {
                return general;
            }

            int letter = (int)KeySoundCategory.Letter;
            if (HasClips(letter))
            {
                return letter;
            }

            for (int i = 0; i < Clips.Length; i++)
            {
                if (HasClips(i))
                {
                    return i;
                }
            }

            return requested;
        }

        /// <summary>
        /// Key-up pool fallback. Enter/Backspace may use a real Space release
        /// pool before falling back to general/letter, then any available pool.
        /// </summary>
        public int ResolveReleasePool(KeySoundCategory category)
        {
            int requested = (int)category;
            if (HasReleaseClips(requested))
            {
                return requested;
            }

            if ((category == KeySoundCategory.Enter || category == KeySoundCategory.Backspace) &&
                HasReleaseClips((int)KeySoundCategory.Space))
            {
                return (int)KeySoundCategory.Space;
            }

            int general = (int)KeySoundCategory.General;
            if (HasReleaseClips(general))
            {
                return general;
            }

            int letter = (int)KeySoundCategory.Letter;
            if (HasReleaseClips(letter))
            {
                return letter;
            }

            for (int i = 0; i < ReleaseClips.Length; i++)
            {
                if (HasReleaseClips(i))
                {
                    return i;
                }
            }

            return requested;
        }
    }

    /// <summary>
    /// Owns the preset catalog and all AudioClips it creates. Built-in banks come
    /// from Resources/Sounds/{mechanical,deep,laptop,typewriter}; custom banks
    /// come from top-level WAV files or subfolders in CustomSounds.
    /// </summary>
    internal sealed class PresetLibrary : IDisposable
    {
        public const int MaximumCustomPresets = 64;

        private sealed class PendingSample
        {
            public int Pool;
            public WavAudio Audio;
            public string ClipName;
        }

        private readonly ModEntry.ModLogger _logger;
        private readonly string _builtInDirectory;
        private readonly string _customDirectory;
        private readonly List<SoundPreset> _presets = new List<SoundPreset>();
        private readonly Dictionary<string, LoadedSoundBank> _banks = new Dictionary<string, LoadedSoundBank>(StringComparer.OrdinalIgnoreCase);
        private bool _disposed;

        public IReadOnlyList<SoundPreset> Presets => _presets;
        public LoadedSoundBank CurrentBank { get; private set; }
        public string CurrentPresetId { get; private set; }
        public string CurrentPresetName { get; private set; }
        public string CustomDirectoryPath => _customDirectory;
        public int CustomCount { get; private set; }
        public bool HasBank => CurrentBank != null;

        public PresetLibrary(string builtInPayloadPath, string userDataPath, ModEntry.ModLogger logger)
        {
            _logger = logger;
            _builtInDirectory = Path.Combine(builtInPayloadPath, "Resources", "Sounds");
            _customDirectory = Path.Combine(userDataPath, "CustomSounds");
            CurrentPresetId = BuiltInPresets.DefaultId;
            CurrentPresetName = BuiltInPresets.All[0].DisplayName;
        }

        public void Scan()
        {
            ThrowIfDisposed();
            ReleaseBanks();
            _presets.Clear();
            CurrentBank = null;
            CurrentPresetId = BuiltInPresets.DefaultId;
            CurrentPresetName = BuiltInPresets.All[0].DisplayName;

            foreach (BuiltInPreset builtIn in BuiltInPresets.All)
            {
                SoundPreset preset = ScanBuiltIn(builtIn);
                _presets.Add(preset);
                if (preset.SampleCount == 0)
                {
                    _logger.Warning("No WAV samples found for built-in preset '" + builtIn.Id + "' in " + preset.SourceLocation);
                }
            }

            var custom = new List<SoundPreset>();
            try
            {
                Directory.CreateDirectory(_customDirectory);

                var topLevelFiles = new List<string>();
                foreach (string path in Directory.EnumerateFiles(_customDirectory, "*", SearchOption.TopDirectoryOnly))
                {
                    if (string.Equals(Path.GetExtension(path), ".wav", StringComparison.OrdinalIgnoreCase))
                    {
                        topLevelFiles.Add(path);
                    }
                }

                topLevelFiles.Sort(StringComparer.OrdinalIgnoreCase);
                foreach (string path in topLevelFiles)
                {
                    if (custom.Count >= MaximumCustomPresets)
                    {
                        break;
                    }

                    string fileName = Path.GetFileName(path);
                    SoundPreset preset = new SoundPreset(
                        "custom:" + fileName,
                        Path.GetFileNameWithoutExtension(fileName),
                        Localization.CustomSingleDescription,
                        path,
                        false);
                    preset.TryAddPath((int)KeySoundCategory.General, path);
                    preset.FinishScan();
                    custom.Add(preset);
                }

                var folders = new List<string>(Directory.EnumerateDirectories(_customDirectory, "*", SearchOption.TopDirectoryOnly));
                folders.Sort(StringComparer.OrdinalIgnoreCase);
                foreach (string folder in folders)
                {
                    if (custom.Count >= MaximumCustomPresets)
                    {
                        break;
                    }

                    SoundPreset preset = ScanCustomFolder(folder);
                    if (preset != null)
                    {
                        custom.Add(preset);
                    }
                }

                if (custom.Count >= MaximumCustomPresets)
                {
                    _logger.Warning("CustomSounds contains more presets than the supported maximum; extras are ignored.");
                }
            }
            catch (Exception exception)
            {
                _logger.Warning("Unable to scan CustomSounds: " + exception.Message);
            }

            custom.Sort((a, b) => string.Compare(a.DisplayName, b.DisplayName, StringComparison.OrdinalIgnoreCase));
            _presets.AddRange(custom);
            CustomCount = custom.Count;
            _logger.Log("Preset scan: " + _presets.Count + " total, " + CustomCount + " custom.");
        }

        private SoundPreset ScanBuiltIn(BuiltInPreset builtIn)
        {
            string directory = Path.Combine(_builtInDirectory, builtIn.FolderName);
            var preset = new SoundPreset(
                builtIn.Id,
                builtIn.DisplayName,
                builtIn.Description,
                directory,
                true);

            var files = ReadTopLevelWavs(directory);
            foreach (string path in files)
            {
                int pool = KeySoundCategoryInfo.PoolFromFileName(Path.GetFileName(path));
                if (!preset.TryAddPath(pool, path))
                {
                    _logger.Warning("Sample limit reached while scanning built-in preset " + builtIn.Id + "; extra files ignored.");
                    break;
                }
            }

            var releaseFiles = ReadTopLevelWavs(Path.Combine(directory, "release"));
            foreach (string path in releaseFiles)
            {
                int pool = KeySoundCategoryInfo.PoolFromFileName(Path.GetFileName(path));
                if (!preset.TryAddReleasePath(pool, path))
                {
                    _logger.Warning("Release sample limit reached while scanning built-in preset " + builtIn.Id + "; extra files ignored.");
                    break;
                }
            }

            preset.FinishScan();
            return preset;
        }

        private SoundPreset ScanCustomFolder(string folder)
        {
            var files = ReadTopLevelWavs(folder);
            if (files.Count == 0)
            {
                return null;
            }

            string folderName = Path.GetFileName(folder);
            var preset = new SoundPreset(
                "customdir:" + folderName,
                folderName,
                Localization.CustomMultiDescription,
                folder,
                false);
            bool limitLogged = false;
            foreach (string path in files)
            {
                int pool = KeySoundCategoryInfo.PoolFromFileName(Path.GetFileName(path));
                if (!preset.TryAddPath(pool, path) && !limitLogged)
                {
                    limitLogged = true;
                    _logger.Warning("Sample limit reached while scanning custom folder " + folderName + "; extra files ignored.");
                }
            }

            var releaseFiles = ReadTopLevelWavs(Path.Combine(folder, "release"));
            foreach (string path in releaseFiles)
            {
                int pool = KeySoundCategoryInfo.PoolFromFileName(Path.GetFileName(path));
                if (!preset.TryAddReleasePath(pool, path) && !limitLogged)
                {
                    limitLogged = true;
                    _logger.Warning("Release sample limit reached while scanning custom folder " + folderName + "; extra files ignored.");
                }
            }

            preset.FinishScan();
            return preset.SampleCount > 0 ? preset : null;
        }

        private static List<string> ReadTopLevelWavs(string directory)
        {
            var files = new List<string>();
            try
            {
                if (!Directory.Exists(directory))
                {
                    return files;
                }

                foreach (string path in Directory.EnumerateFiles(directory, "*", SearchOption.TopDirectoryOnly))
                {
                    if (string.Equals(Path.GetExtension(path), ".wav", StringComparison.OrdinalIgnoreCase))
                    {
                        files.Add(path);
                    }
                }
            }
            catch (Exception)
            {
                // A missing/unreadable optional directory is reported by the empty file list.
            }

            files.Sort(StringComparer.OrdinalIgnoreCase);
            return files;
        }

        /// <summary>
        /// Selects a preset, loading every sample in its bank on demand. Falls back
        /// to the default built-in preset when the requested one is missing/corrupt.
        /// </summary>
        public bool Select(string requestedId, out string selectedId, out string error)
        {
            ThrowIfDisposed();
            error = null;
            CurrentBank = null;
            string wanted = requestedId;

            if (!Contains(wanted))
            {
                if (!string.IsNullOrEmpty(requestedId))
                {
                    error = "Preset not found: " + requestedId + ". Fell back to the default preset.";
                    _logger.Warning(error);
                }

                wanted = BuiltInPresets.DefaultId;
            }

            string firstError;
            LoadedSoundBank bank = LoadBank(wanted, out firstError);
            if (bank != null)
            {
                SetCurrent(wanted, bank);
                selectedId = wanted;
                return true;
            }

            if (wanted != BuiltInPresets.DefaultId)
            {
                string fallbackError;
                LoadedSoundBank fallback = LoadBank(BuiltInPresets.DefaultId, out fallbackError);
                if (fallback != null)
                {
                    error = firstError + " Fallback to the default preset succeeded.";
                    SetCurrent(BuiltInPresets.DefaultId, fallback);
                    selectedId = BuiltInPresets.DefaultId;
                    _logger.Warning(error);
                    return true;
                }

                error = firstError + " Default preset also failed: " + fallbackError;
            }
            else
            {
                error = firstError;
            }

            SetCurrent(wanted, null);
            selectedId = wanted;
            _logger.Error(error);
            return false;
        }

        private void SetCurrent(string id, LoadedSoundBank bank)
        {
            CurrentBank = bank;
            CurrentPresetId = id;
            CurrentPresetName = null;
            for (int i = 0; i < _presets.Count; i++)
            {
                if (string.Equals(_presets[i].Id, id, StringComparison.OrdinalIgnoreCase))
                {
                    CurrentPresetName = _presets[i].DisplayName;
                    break;
                }
            }

            if (CurrentPresetName == null)
            {
                CurrentPresetName = id;
            }
        }

        private bool Contains(string id)
        {
            if (string.IsNullOrEmpty(id))
            {
                return false;
            }

            for (int i = 0; i < _presets.Count; i++)
            {
                if (string.Equals(_presets[i].Id, id, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        private LoadedSoundBank LoadBank(string id, out string error)
        {
            error = null;
            LoadedSoundBank cached;
            if (_banks.TryGetValue(id, out cached))
            {
                return cached;
            }

            SoundPreset preset = null;
            for (int i = 0; i < _presets.Count; i++)
            {
                if (string.Equals(_presets[i].Id, id, StringComparison.OrdinalIgnoreCase))
                {
                    preset = _presets[i];
                    break;
                }
            }

            if (preset == null)
            {
                error = "Preset not found: " + id;
                return null;
            }

            var pending = new List<PendingSample>();
            var pendingRelease = new List<PendingSample>();
            float maximumPeak = 0f;
            string lastReadError = null;
            for (int pool = 0; pool < KeySoundCategoryInfo.Count; pool++)
            {
                IReadOnlyList<string> paths = preset.PathsAt(pool);
                for (int i = 0; i < paths.Count; i++)
                {
                    WavAudio audio;
                    string readError;
                    if (!WavFileLoader.TryReadRaw(paths[i], out audio, out readError))
                    {
                        lastReadError = readError;
                        _logger.Warning("Skipped WAV in preset '" + preset.Id + "': " + Path.GetFileName(paths[i]) + " - " + readError);
                        continue;
                    }

                    if (audio.NormalizedPeak > maximumPeak)
                    {
                        maximumPeak = audio.NormalizedPeak;
                    }

                    string clipName = "KeyboardSound:" + preset.Id + ":" +
                                      KeySoundCategoryInfo.NameOf(pool) + ":" +
                                      Path.GetFileNameWithoutExtension(paths[i]);
                    pending.Add(new PendingSample { Pool = pool, Audio = audio, ClipName = clipName });
                }

                IReadOnlyList<string> releasePaths = preset.ReleasePathsAt(pool);
                for (int i = 0; i < releasePaths.Count; i++)
                {
                    WavAudio audio;
                    string readError;
                    if (!WavFileLoader.TryReadRaw(releasePaths[i], out audio, out readError))
                    {
                        lastReadError = readError;
                        _logger.Warning("Skipped release WAV in preset '" + preset.Id + "': " +
                                        Path.GetFileName(releasePaths[i]) + " - " + readError);
                        continue;
                    }

                    if (audio.NormalizedPeak > maximumPeak)
                    {
                        maximumPeak = audio.NormalizedPeak;
                    }

                    string clipName = "KeyboardSound:" + preset.Id + ":release:" +
                                      KeySoundCategoryInfo.NameOf(pool) + ":" +
                                      Path.GetFileNameWithoutExtension(releasePaths[i]);
                    pendingRelease.Add(new PendingSample { Pool = pool, Audio = audio, ClipName = clipName });
                }
            }

            if (pending.Count == 0 || maximumPeak <= 0f)
            {
                error = "Preset '" + preset.DisplayName + "' has no usable WAV samples" +
                        (lastReadError != null ? ": " + lastReadError : ".");
                return null;
            }

            // Level the whole bank with one gain so relative differences between
            // recorded keys are preserved, then clamp at the audio headroom ceiling.
            float bankGain = AudioBudget.ClipPeak / maximumPeak;
            var lists = new List<AudioClip>[KeySoundCategoryInfo.Count];
            var releaseLists = new List<AudioClip>[KeySoundCategoryInfo.Count];
            for (int i = 0; i < lists.Length; i++)
            {
                lists[i] = new List<AudioClip>();
                releaseLists[i] = new List<AudioClip>();
            }

            int loadedClips = 0;
            string lastClipError = null;
            for (int i = 0; i < pending.Count; i++)
            {
                PendingSample sample = pending[i];
                AudioClip clip;
                string clipError;
                if (!WavFileLoader.TryCreateClip(sample.ClipName, sample.Audio, bankGain, out clip, out clipError))
                {
                    lastClipError = clipError;
                    _logger.Warning("Skipped WAV clip '" + sample.ClipName + "': " + clipError);
                    continue;
                }

                lists[sample.Pool].Add(clip);
                loadedClips++;
            }

            int loadedReleaseClips = 0;
            for (int i = 0; i < pendingRelease.Count; i++)
            {
                PendingSample sample = pendingRelease[i];
                AudioClip clip;
                string clipError;
                if (!WavFileLoader.TryCreateClip(sample.ClipName, sample.Audio, bankGain, out clip, out clipError))
                {
                    lastClipError = clipError;
                    _logger.Warning("Skipped release WAV clip '" + sample.ClipName + "': " + clipError);
                    continue;
                }

                releaseLists[sample.Pool].Add(clip);
                loadedReleaseClips++;
            }

            if (loadedClips == 0)
            {
                error = "Preset '" + preset.DisplayName + "' has no loadable audio clips" +
                        (lastClipError != null ? ": " + lastClipError : ".");
                return null;
            }

            var bank = new LoadedSoundBank();
            for (int pool = 0; pool < bank.Clips.Length; pool++)
            {
                bank.Clips[pool] = lists[pool].ToArray();
                bank.ReleaseClips[pool] = releaseLists[pool].ToArray();
            }

            bank.TotalClipCount = loadedClips;
            bank.TotalReleaseClipCount = loadedReleaseClips;
            bank.PreviewPool = bank.ResolvePool(KeySoundCategory.Letter);
            _banks[id] = bank;
            return bank;
        }

        private void ReleaseBanks()
        {
            foreach (KeyValuePair<string, LoadedSoundBank> pair in _banks)
            {
                LoadedSoundBank bank = pair.Value;
                if (bank == null)
                {
                    continue;
                }

                for (int pool = 0; pool < bank.Clips.Length; pool++)
                {
                    AudioClip[] clips = bank.Clips[pool];
                    if (clips == null)
                    {
                        continue;
                    }

                    for (int i = 0; i < clips.Length; i++)
                    {
                        if (clips[i] != null)
                        {
                            UnityEngine.Object.Destroy(clips[i]);
                        }
                    }

                    AudioClip[] releaseClips = bank.ReleaseClips[pool];
                    if (releaseClips == null)
                    {
                        continue;
                    }

                    for (int i = 0; i < releaseClips.Length; i++)
                    {
                        if (releaseClips[i] != null)
                        {
                            UnityEngine.Object.Destroy(releaseClips[i]);
                        }
                    }
                }
            }

            _banks.Clear();
            CurrentBank = null;
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            ReleaseBanks();
            _presets.Clear();
        }

        private void ThrowIfDisposed()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(PresetLibrary));
            }
        }
    }
}
