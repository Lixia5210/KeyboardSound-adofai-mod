using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using KeyboardSound;

internal static class Program
{
    private static int _passed;
    private static int _failed;
    private const double SampleLoudnessTargetLufs = -12.0;
    private const double SampleLoudnessToleranceLu = 0.15;

    private static int Main(string[] args)
    {
        string soundDirectory = args.Length > 0
            ? Path.GetFullPath(args[0])
            : Path.Combine(AppContext.BaseDirectory, "Resources", "Sounds");

        Console.WriteLine("KeyboardSound pure-core tests");
        Console.WriteLine("Sounds: " + soundDirectory);
        Console.WriteLine();

        Run("bundled real-derived banks meet the multi-pool audio contract", () => TestBundledPresets(soundDirectory));
    Run("two-layer gain compensates listener and uses 2/N above two voices", TestGainBudget);
        Run("Option A fixes one primary sample per key; preview still round-robins", TestVariationSelector);
        Run("position mapping is smooth, clamped and stays within the gain budget", TestSpatialMapping);
        Run("global KPS force model uses BPM only without history and then measured taps", TestKpsForceModel);
        Run("raw decode preserves relative levels for bank-wide levelling", TestRawDecodeLevels);
        Run("PCM 8/16/24/32 and IEEE float 32 decode", TestPcmAndFloatMatrix);
        Run("WAVE_FORMAT_EXTENSIBLE, extra chunks and data-before-fmt", TestContainerVariants);
        Run("mono downmix and DC removal", TestDownmixAndDcRemoval);
        Run("malformed and unsupported files are rejected", TestRejections);
        Run("maximum duration is 5 seconds", TestDurationLimit);
        Run("UI text tables have complete Chinese, English and Korean entries", TestLocalizationTables);
        Run("language tags normalize and labels localize", TestLanguageSelection);
        Run("update version, release, asset and checksum parsing is strict", UpdateTests.TestParsing);
        Run("updater downloads, verifies and atomically installs a newer release", UpdateTests.TestSuccessfulInstall);
        Run("updater rejects unsafe or unverified packages and keeps the old payload", UpdateTests.TestFailuresAndFallback);

        Console.WriteLine();
        Console.WriteLine("RESULT: " + _passed + " passed, " + _failed + " failed");
        return _failed == 0 ? 0 : 1;
    }

    private static void Run(string name, Action test)
    {
        try
        {
            test();
            _passed++;
            Console.WriteLine("PASS  " + name);
        }
        catch (Exception exception)
        {
            _failed++;
            Console.WriteLine("FAIL  " + name);
            Console.WriteLine("      " + exception.Message);
        }
    }

    private static void TestBundledPresets(string directory)
    {
        // Pool order: letter, space, enter, backspace, modifier.
        var packs = new[]
        {
            (Name: "mechanical", Counts: new[] { 36, 21, 0, 0, 0 }, Releases: new[] { 4, 1, 1, 1, 0 }),
            (Name: "deep", Counts: new[] { 10, 3, 3, 3, 3 }, Releases: new[] { 6, 1, 1, 1, 0 }),
            (Name: "laptop", Counts: new[] { 7, 3, 3, 3, 2 }, Releases: new[] { 5, 2, 2, 2, 1 }),
            (Name: "typewriter", Counts: new[] { 6, 1, 2, 1, 0 }, Releases: new[] { 4, 1, 1, 1, 0 }),
            (Name: "classic", Counts: new[] { 24, 0, 0, 0, 0 }, Releases: new[] { 16, 1, 1, 1, 0 }),
            (Name: "tactile", Counts: new[] { 18, 0, 2, 1, 0 }, Releases: new[] { 1, 1, 1, 1, 0 }),
        };
        string[] categoryNames = { "letter", "space", "enter", "backspace", "modifier" };
        var hashes = new HashSet<string>();
        int totalSamples = 0;
        int totalReleaseSamples = 0;

        foreach (var pack in packs)
        {
            string packDirectory = Path.Combine(directory, pack.Name);
            Assert(Directory.Exists(packDirectory), pack.Name + " sample directory missing");
            int expectedFiles = pack.Counts.Sum();
            string[] actualFiles = Directory.GetFiles(packDirectory, "*.wav", SearchOption.TopDirectoryOnly);
            Assert(actualFiles.Length == expectedFiles, pack.Name + ": expected " + expectedFiles + " WAVs, got " + actualFiles.Length);

            int packFirstAudible = int.MaxValue;
            double packMinDuration = double.MaxValue;
            double packMaxDuration = 0d;
            double packMinLufs = double.MaxValue;
            double packMaxLufs = double.MinValue;
            float packMinPeak = float.MaxValue;
            float packMaxPeak = 0f;

            for (int pool = 0; pool < pack.Counts.Length; pool++)
            {
                for (int index = 1; index <= pack.Counts[pool]; index++)
                {
                    string fileName = categoryNames[pool] + "-" + index.ToString("00") + ".wav";
                    string path = Path.Combine(packDirectory, fileName);
                    Assert(File.Exists(path), pack.Name + "/" + fileName + " missing");
                    byte[] bytes = File.ReadAllBytes(path);
                    string hash = Convert.ToHexString(SHA256.HashData(bytes));
                    Assert(hashes.Add(hash), pack.Name + "/" + fileName + " duplicates another sample");

                    WavAudio audio;
                    string error;
                    Assert(WavDecoder.TryDecodeRaw(bytes, out audio, out error), pack.Name + "/" + fileName + ": " + error);
                    Assert(audio.SampleRate == 48000, fileName + ": sample rate is " + audio.SampleRate);
                    Assert(audio.SourceChannels == 1, fileName + ": channels is " + audio.SourceChannels);
                    Assert(audio.SourceBitsPerSample == 16, fileName + ": bit depth is " + audio.SourceBitsPerSample);
                    double durationMs = audio.DurationSeconds * 1000.0;
                    Assert(durationMs >= 35.0 && durationMs <= 800.0, fileName + ": unusual duration " + durationMs);
                    Assert(audio.NormalizedPeak > 0.45f && audio.NormalizedPeak <= AudioBudget.ClipPeak + 0.005f,
                        fileName + ": raw peak outside intended range: " + audio.NormalizedPeak);

                    double sumSquares = 0d;
                    int firstAudible = -1;
                    for (int i = 0; i < audio.Samples.Length; i++)
                    {
                        float s = audio.Samples[i];
                        Assert(!float.IsNaN(s) && !float.IsInfinity(s), fileName + ": non-finite sample");
                        sumSquares += s * s;
                        if (firstAudible < 0 && Math.Abs(s) > 0.01f)
                        {
                            firstAudible = i;
                        }
                    }

                    double rms = Math.Sqrt(sumSquares / audio.Samples.Length);
                    // Raw decoding removes residual DC, so allow a small offset at the boundary.
                    Assert(Math.Abs(audio.Samples[0]) < 0.02f, fileName + ": first sample should start near zero");
                    Assert(firstAudible >= 0 && firstAudible <= 1440, fileName + ": audible onset too late (" + firstAudible + " samples)");
                    Assert(Math.Abs(audio.Samples[audio.Samples.Length - 1]) < 0.02f, fileName + ": tail should reach near zero");
                    double loudness = KWeightedLoudness(audio.Samples);
                    Assert(Math.Abs(loudness - SampleLoudnessTargetLufs) <= SampleLoudnessToleranceLu,
                        fileName + ": K-weighted loudness outside normalized target (" + loudness.ToString("0.###") + " LUFS)");

                    packFirstAudible = Math.Min(packFirstAudible, firstAudible);
                    packMinDuration = Math.Min(packMinDuration, durationMs);
                    packMaxDuration = Math.Max(packMaxDuration, durationMs);
                    packMinLufs = Math.Min(packMinLufs, loudness);
                    packMaxLufs = Math.Max(packMaxLufs, loudness);
                    packMinPeak = Math.Min(packMinPeak, audio.NormalizedPeak);
                    packMaxPeak = Math.Max(packMaxPeak, audio.NormalizedPeak);
                    totalSamples++;
                }
            }

            Assert(packMinPeak > 0.45f, pack.Name + ": peak level collapsed");
            Console.WriteLine(
                "      " + pack.Name.PadRight(10) + " " + expectedFiles.ToString().PadLeft(2) + " samples | " +
                packMinDuration.ToString("0") + "-" + packMaxDuration.ToString("0") + " ms | peak " +
                packMinPeak.ToString("0.000") + "-" + packMaxPeak.ToString("0.000") + " | LUFS " +
                packMinLufs.ToString("0.00") + ".." + packMaxLufs.ToString("0.00") + " | onset<=" +
                ((packFirstAudible * 1000.0) / 48000.0).ToString("0.00") + " ms");

            // Key-up (release) recordings live in <pack>/release and have
            // their own, lower loudness window.
            string releaseDirectory = Path.Combine(packDirectory, "release");
            int expectedReleaseFiles = pack.Releases.Sum();
            Assert(expectedReleaseFiles > 0, pack.Name + ": no release files declared");
            Assert(Directory.Exists(releaseDirectory), pack.Name + ": release directory missing");
            string[] actualReleaseFiles = Directory.GetFiles(releaseDirectory, "*.wav", SearchOption.TopDirectoryOnly);
            Assert(actualReleaseFiles.Length == expectedReleaseFiles,
                pack.Name + ": expected " + expectedReleaseFiles + " release WAVs, got " + actualReleaseFiles.Length);

            int releaseFirstAudible = int.MaxValue;
            double releaseMinDuration = double.MaxValue;
            double releaseMaxDuration = 0d;
            double releaseMinLufs = double.MaxValue;
            double releaseMaxLufs = double.MinValue;
            float releaseMinPeak = float.MaxValue;
            float releaseMaxPeak = 0f;
            for (int pool = 0; pool < pack.Releases.Length; pool++)
            {
                for (int index = 1; index <= pack.Releases[pool]; index++)
                {
                    string fileName = categoryNames[pool] + "-" + index.ToString("00") + ".wav";
                    string path = Path.Combine(releaseDirectory, fileName);
                    Assert(File.Exists(path), pack.Name + "/release/" + fileName + " missing");
                    byte[] bytes = File.ReadAllBytes(path);
                    string hash = Convert.ToHexString(SHA256.HashData(bytes));
                    Assert(hashes.Add(hash), pack.Name + "/release/" + fileName + " duplicates another sample");

                    WavAudio audio;
                    string error;
                    Assert(WavDecoder.TryDecodeRaw(bytes, out audio, out error),
                        pack.Name + "/release/" + fileName + ": " + error);
                    Assert(audio.SampleRate == 48000, fileName + ": release sample rate is " + audio.SampleRate);
                    Assert(audio.SourceChannels == 1, fileName + ": release channels is " + audio.SourceChannels);
                    Assert(audio.SourceBitsPerSample == 16, fileName + ": release bit depth is " + audio.SourceBitsPerSample);
                    double durationMs = audio.DurationSeconds * 1000.0;
                    Assert(durationMs >= 20.0 && durationMs <= 800.0, fileName + ": unusual release duration " + durationMs);
                    Assert(audio.NormalizedPeak > 0.45f && audio.NormalizedPeak <= AudioBudget.ClipPeak + 0.005f,
                        fileName + ": release raw peak outside intended range: " + audio.NormalizedPeak);

                    double sumSquares = 0d;
                    int firstAudible = -1;
                    for (int i = 0; i < audio.Samples.Length; i++)
                    {
                        float s = audio.Samples[i];
                        Assert(!float.IsNaN(s) && !float.IsInfinity(s), fileName + ": non-finite release sample");
                        sumSquares += s * s;
                        if (firstAudible < 0 && Math.Abs(s) > 0.01f)
                        {
                            firstAudible = i;
                        }
                    }

                    Assert(Math.Abs(audio.Samples[0]) < 0.02f, fileName + ": release first sample should start near zero");
                    Assert(firstAudible >= 0 && firstAudible <= 1440,
                        fileName + ": release audible onset too late (" + firstAudible + " samples)");
                    Assert(Math.Abs(audio.Samples[audio.Samples.Length - 1]) < 0.02f,
                        fileName + ": release tail should reach near zero");
                    double loudness = KWeightedLoudness(audio.Samples);
                    Assert(Math.Abs(loudness - SampleLoudnessTargetLufs) <= SampleLoudnessToleranceLu,
                        fileName + ": release K-weighted loudness outside normalized target (" + loudness.ToString("0.###") + " LUFS)");

                    releaseFirstAudible = Math.Min(releaseFirstAudible, firstAudible);
                    releaseMinDuration = Math.Min(releaseMinDuration, durationMs);
                    releaseMaxDuration = Math.Max(releaseMaxDuration, durationMs);
                    releaseMinLufs = Math.Min(releaseMinLufs, loudness);
                    releaseMaxLufs = Math.Max(releaseMaxLufs, loudness);
                    releaseMinPeak = Math.Min(releaseMinPeak, audio.NormalizedPeak);
                    releaseMaxPeak = Math.Max(releaseMaxPeak, audio.NormalizedPeak);
                    totalReleaseSamples++;
                }
            }

            Assert(releaseMaxPeak > 0.65f, pack.Name + ": release peak level collapsed");
            Assert(Math.Max(packMaxPeak, releaseMaxPeak) > 0.975f,
                pack.Name + ": no sample uses the loud headroom across down+release");
            Console.WriteLine(
                "      " + pack.Name.PadRight(10) + " release " + expectedReleaseFiles.ToString().PadLeft(2) + " | " +
                releaseMinDuration.ToString("0") + "-" + releaseMaxDuration.ToString("0") + " ms | peak " +
                releaseMinPeak.ToString("0.000") + "-" + releaseMaxPeak.ToString("0.000") + " | LUFS " +
                releaseMinLufs.ToString("0.00") + ".." + releaseMaxLufs.ToString("0.00") + " | onset<=" +
                ((releaseFirstAudible * 1000.0) / 48000.0).ToString("0.00") + " ms");
        }

        Assert(totalSamples == 152, "expected 152 down samples, got " + totalSamples);
        Assert(totalReleaseSamples == 58, "expected 58 release samples, got " + totalReleaseSamples);
        Console.WriteLine("      total: " + totalSamples + " down + " + totalReleaseSamples +
                          " release = " + (totalSamples + totalReleaseSamples) + " unique WAVs");
    }

    private static void TestLocalizationTables()
    {
        var placeholder = new Regex(@"\{(\d+)\}", RegexOptions.Compiled);
        int textCount = 0;
        foreach (KeyValuePair<string, string[]> entry in Localization.Entries)
        {
            textCount++;
            Assert(entry.Value != null && entry.Value.Length == 3,
                entry.Key + ": expected exactly Chinese, English and Korean entries");

            for (int language = 0; language < 3; language++)
            {
                Assert(!string.IsNullOrWhiteSpace(entry.Value[language]),
                    entry.Key + ": translation " + language + " is empty");
            }

            string expected = string.Join(",", placeholder.Matches(entry.Value[0]).Cast<Match>()
                .Select(match => match.Groups[1].Value).Distinct().OrderBy(value => value));
            for (int language = 1; language < 3; language++)
            {
                string actual = string.Join(",", placeholder.Matches(entry.Value[language]).Cast<Match>()
                    .Select(match => match.Groups[1].Value).Distinct().OrderBy(value => value));
                Assert(actual == expected,
                    entry.Key + ": format placeholders differ in language " + language);
            }
        }

        Assert(textCount >= 55, "expected the complete settings UI text table, got " + textCount + " entries");

        string[] builtInIds =
        {
            "builtin:blue", "builtin:red", "builtin:laptop",
            "builtin:typewriter", "builtin:classic", "builtin:tactile",
        };
        foreach (string id in builtInIds)
        {
            Assert(!string.IsNullOrWhiteSpace(Localization.PresetName(id, null)),
                id + ": localized preset name missing");
        }
    }

    private static void TestLanguageSelection()
    {
        string previous = Localization.Current;
        try
        {
            Assert(Localization.Normalize(null) == Localization.Chinese, "missing language must default to Chinese");
            Assert(Localization.Normalize("zh-Hans") == Localization.Chinese, "zh-Hans must map to Chinese");
            Assert(Localization.Normalize("en-US") == Localization.English, "en-US must map to English");
            Assert(Localization.Normalize("ko-KR") == Localization.Korean, "ko-KR must map to Korean");
            Assert(Localization.Normalize("fr-FR") == Localization.Chinese, "unsupported language must fall back to Chinese");

            Localization.SetLanguage("en");
            Assert(Localization.Current == Localization.English, "English must be selected");
            Assert(Localization.T("save.button") == "Save settings", "English save label");
            Assert(Localization.PresetName("builtin:blue", "fallback") == "Cherry MX Brown · Warm",
                "English built-in preset name");
            Assert(Localization.PresetDescription("custom:x", false, Localization.CustomSingleDescription)
                    .StartsWith("Custom single-sample", StringComparison.Ordinal),
                "generic custom preset description must be localized");
            Assert(Localization.PresetName("custom:x", "My Sounds") == "My Sounds",
                "custom preset names must never be translated");

            Localization.SetLanguage("ko");
            Assert(Localization.T("save.button") == "설정 저장", "Korean save label");
            Assert(Localization.PresetName("builtin:blue", "fallback") == "체리 MX 브라운 · 따뜻함",
                "Korean built-in preset name");

            Localization.SetLanguage("zh-CN");
            Assert(Localization.T("save.button") == "保存设置", "Chinese save label");
            Assert(Localization.F("version.footer", "1.0.0").Contains("1.0.0"),
                "version placeholder must be formatted");
        }
        finally
        {
            Localization.SetLanguage(previous);
        }
    }

    private static void TestGainBudget()
    {
        Assert(AudioBudget.LogicalVoiceCount == 16, "logical voice count");
        Assert(AudioBudget.LayersPerVoice == 2, "layers per voice");
        Assert(AudioBudget.VoiceCount == 32, "physical source count");

        float[] masters = { 0f, 0.25f, 0.75f, 1f };
        float[] listeners = { 0f, 0.125f, 0.25f, 0.5f, 0.75f, 1f };
        foreach (float listener in listeners)
        {
            foreach (float master in masters)
            {
                float budget = AudioBudget.PreListenerBudget(true, master, listener);
                for (int active = 1; active <= AudioBudget.LogicalVoiceCount; active++)
                {
                    float gain = AudioBudget.NormalizedGain(true, master, active, listener);
                    float prePeak = active * AudioBudget.LayersPerVoice * gain * AudioBudget.ClipPeak;
                    float expectedPrePeak = active == 1 ? budget : 2f * budget;
                    AssertNear(prePeak, expectedPrePeak, 0.00003f,
                        "pre-listener peak at master=" + master + ", listener=" + listener + ", active=" + active);
                    Assert(budget <= AudioBudget.MaxPreListenerPeak * master + 0.00001f, "pre-listener cap");
                    Assert(gain <= 1.000001f, "per-source volume must stay clampable to 1.0");
                    float postPeak = prePeak * Math.Min(Math.Max(listener, 0f), 1f);
                    float maxPostPeak = (active == 1 ? AudioBudget.TargetPostListenerPeak : 2f * AudioBudget.TargetPostListenerPeak) * master;
                    Assert(postPeak <= maxPostPeak + 0.00003f,
                        "post-listener output peak at master=" + master + ", listener=" + listener + ", active=" + active);
                }
            }
        }

        // The game's maximum global volume sets AudioListener.volume = 0.5.
        // At 100%, the internal budget is 1.90 and the post-listener peak is 0.95.
        AssertNear(AudioBudget.PreListenerBudget(true, 1f, 0.5f), 1.90f, 0.00001f, "budget at game default max listener");
        AssertNear(AudioBudget.NormalizedGain(true, 1f, 1, 0.5f), 1.90f / (2f * AudioBudget.ClipPeak), 0.00001f,
            "single logical voice, two layers, 100% at game max");
        AssertNear(AudioBudget.NormalizedGain(true, 1f, 2, 0.5f), 1.90f / (2f * AudioBudget.ClipPeak), 0.00001f,
            "two logical voices are not attenuated");
        AssertNear(AudioBudget.NormalizedGain(true, 0.75f, 2, 0.5f), 1.425f / (2f * AudioBudget.ClipPeak), 0.00001f,
            "two voices at 75% are not attenuated");
        AssertNear(AudioBudget.NormalizedGain(true, 0.75f, 3, 0.5f),
            1.425f / (2f * AudioBudget.ClipPeak) * (2f / 3f), 0.00001f, "three voices use 2/3 gain");
        AssertNear(AudioBudget.NormalizedGain(true, 1f, 4, 0.5f),
            1.90f / (2f * AudioBudget.ClipPeak) * 0.5f, 0.00001f, "four voices use 1/2 gain");
        AssertNear(AudioBudget.NormalizedGain(true, 1f, 16, 0.5f),
            1.90f / (2f * AudioBudget.ClipPeak) * (2f / 16f), 0.00001f, "sixteen voices use 2/16 gain");
        AssertNear(AudioBudget.ConcurrencyGain(1), 1f, 0.00001f, "one voice concurrency factor");
        AssertNear(AudioBudget.ConcurrencyGain(2), 1f, 0.00001f, "two voice concurrency factor");
        AssertNear(AudioBudget.ConcurrencyGain(3), 2f / 3f, 0.00001f, "three voice concurrency factor");
        AssertNear(AudioBudget.ConcurrencyGain(4), 0.5f, 0.00001f, "four voice concurrency factor");
        AssertNear(AudioBudget.PreListenerBudget(true, 1f, 1f), 0.95f, 0.00001f, "budget when listener is unity");
        AssertNear(AudioBudget.PreListenerBudget(true, 1f, 0.25f), 1.96f, 0.00001f, "pre-listener cap at low listener");
        Assert(AudioBudget.NormalizedGain(false, 1f, 1, 0.5f) == 0f, "disabled sound must be silent");
        Assert(AudioBudget.NormalizedGain(true, float.NaN, 1, 0.5f) == 0f, "NaN volume must be silent");
        Assert(AudioBudget.NormalizedGain(true, 0f, 1, 0.5f) == 0f, "zero volume must be silent");
        Assert(AudioBudget.NormalizedGain(true, 1f, 1, 0f) == 0f, "muted game listener must silence mod sound");
        AssertNear(AudioBudget.PreListenerBudget(true, 2f, 0.5f), 1.90f, 0.00001f, "master clamps to 1");
        AssertNear(AudioBudget.NormalizedGain(true, 1f, 0, 0.5f), AudioBudget.NormalizedGain(true, 1f, 1, 0.5f), 0.00001f,
            "zero active voices treated as one");
        // Compared with beta.3 (single layer, 0.9604 internal at listener 0.5 -> output 0.48),
        // the two-layer single-voice output peak at the game's maximum global volume is 0.95 (~+6 dB).
        AssertNear(AudioBudget.PreListenerBudget(true, 1f, 0.5f) * 0.5f, 0.95f, 0.00001f, "post-listener peak at game max");
    }

    private static void TestVariationSelector()
    {
        var selector = new SampleVariationSelector();
        int[] keys = new int[16];
        int[] pools = new int[16];
        for (int i = 0; i < keys.Length; i++)
        {
            keys[i] = 65 + i;
            pools[i] = 0;
        }

        int[] sizes = { 8, 3, 0, 0, 0, 0 };
        selector.BuildPrimaryMap(keys, pools, sizes);

        // Option A: the first eight keys get eight distinct fixed primaries.
        var used = new HashSet<int>();
        for (int i = 0; i < 8; i++)
        {
            int index = selector.Primary(0, keys[i], 8);
            Assert(index >= 0 && index < 8, "primary index out of range");
            Assert(used.Add(index), "keys within pool capacity reused a primary: " + index);
        }

        // Keys beyond pool capacity still get a valid fixed primary.
        for (int i = 8; i < 16; i++)
        {
            int index = selector.Primary(0, keys[i], 8);
            Assert(index >= 0 && index < 8, "overflow primary out of range");
        }

        // The same key pressed repeatedly always returns the same sample (Option A).
        int primaryA = selector.Primary(0, 65, 8);
        for (int press = 0; press < 10; press++)
        {
            Assert(selector.Primary(0, 65, 8) == primaryA, "same key changed sample on repeated press");
        }

        // Rebuilding with the same fixed catalog order is deterministic.
        var rebuilt = new SampleVariationSelector();
        rebuilt.BuildPrimaryMap(keys, pools, sizes);
        for (int i = 0; i < keys.Length; i++)
        {
            Assert(rebuilt.Primary(0, keys[i], 8) == selector.Primary(0, keys[i], 8), "primary map was not deterministic");
        }

        // Pools are independent: same numeric index in another pool is allowed.
        int[] secondPoolKeys = { 200, 201, 202 };
        int[] secondPoolGroups = { 1, 1, 1 };
        selector.BuildPrimaryMap(secondPoolKeys, secondPoolGroups, sizes);
        var secondUsed = new HashSet<int>();
        for (int i = 0; i < secondPoolKeys.Length; i++)
        {
            int index = selector.Primary(1, secondPoolKeys[i], 3);
            Assert(index >= 0 && index < 3, "second pool index out of range");
            Assert(secondUsed.Add(index), "second pool keys reused a primary");
        }

        Assert(selector.Primary(0, 12, 1) == 0, "single-sample pool must return zero");

        // The built-in mechanical bank uses 96 letter samples. The collision
        // mask must cover more than 64 slots and still assign every key a
        // distinct primary until the pool is exhausted.
        var large = new SampleVariationSelector();
        int[] largeKeys = new int[128];
        int[] largePools = new int[128];
        for (int i = 0; i < largeKeys.Length; i++)
        {
            largeKeys[i] = 1000 + i;
            largePools[i] = 0;
        }

        int[] largeSizes = { 128, 0, 0, 0, 0, 0 };
        large.BuildPrimaryMap(largeKeys, largePools, largeSizes);
        var largeUsed = new HashSet<int>();
        for (int i = 0; i < largeKeys.Length; i++)
        {
            int index = large.Primary(0, largeKeys[i], 128);
            Assert(index >= 0 && index < 128, "large-pool primary out of range");
            Assert(largeUsed.Add(index), "large pool reused a primary within capacity: " + index);
        }

        // Unmapped keys get a deterministic in-range fallback and stay fixed.
        int fallback = selector.Primary(2, 250, 5);
        Assert(fallback >= 0 && fallback < 5, "fallback index out of range");
        Assert(selector.Primary(2, 250, 5) == fallback, "fallback primary was not fixed");

        // Preview rotation is a simple independent round-robin.
        var preview = new SampleVariationSelector();
        Assert(preview.NextPreview(1) == 0, "single preview sample");
        Assert(preview.NextPreview(1) == 0, "single preview sample repeated");
        Assert(preview.NextPreview(3) == 0 && preview.NextPreview(3) == 1 &&
               preview.NextPreview(3) == 2 && preview.NextPreview(3) == 0, "preview round-robin");

        selector.ResetAll();
        int afterReset = selector.Primary(0, 65, 8);
        Assert(afterReset >= 0 && afterReset < 8, "selector failed after reset");
    }

    private static void TestSpatialMapping()
    {
        const int samples = 36;
        Assert(SampleVariationSelector.SpatialIndex(-1f, samples) == 0, "negative position must clamp to first sample");
        Assert(SampleVariationSelector.SpatialIndex(2f, samples) == samples - 1, "position above one must clamp to last sample");
        Assert(SampleVariationSelector.SpatialIndex(0.5f, 1) == 0, "single sample pool must return zero");

        int previous = SampleVariationSelector.SpatialIndex(0f, samples);
        for (int i = 1; i <= 208; i++)
        {
            float position = i / 208f;
            int index = SampleVariationSelector.SpatialIndex(position, samples);
            Assert(index >= previous, "sample index must not move backwards as position increases");
            Assert(index - previous <= 1, "small position steps must advance by at most one sample");
            previous = index;
        }

        Assert(previous == samples - 1, "rightmost key must reach the final sample");

        // Mechanical W override: letter-07 (alpha-soft-5) is a 231.5 ms outlier,
        // so W moves to letter-04 (alpha-soft-3, 102.5 ms). The replacement must
        // stay distinct from W's immediate neighbours.
        float qPosition = 0.8f * (2f / 23f) + 0.2f * (2f / 5f);
        float wPosition = 0.8f * (3f / 23f) + 0.2f * (2f / 5f);
        float ePosition = 0.8f * (4f / 23f) + 0.2f * (2f / 5f);
        float twoPosition = 0.8f * (2.5f / 23f) + 0.2f * (1f / 5f);
        float sPosition = 0.8f * (3.25f / 23f) + 0.2f * (3f / 5f);
        Assert(SampleVariationSelector.SpatialIndex(qPosition, samples) == 5, "Q primary index");
        Assert(SampleVariationSelector.SpatialIndex(wPosition, samples) == 6, "W spatial index before override");
        Assert(SampleVariationSelector.SpatialIndex(ePosition, samples) == 7, "E primary index");
        Assert(SampleVariationSelector.SpatialIndex(twoPosition, samples) == 4, "2 primary index");
        Assert(SampleVariationSelector.SpatialIndex(sPosition, samples) == 8, "S primary index");
        int wOverride = SampleVariationSelector.ApplyPrimaryOverride("builtin:blue", 0, 119, 6, samples);
        Assert(wOverride == 3, "mechanical W must use letter-04 index 3");
        Assert(wOverride != 4 && wOverride != 5 && wOverride != 7 && wOverride != 8,
            "mechanical W must remain distinct from its immediate neighbours");
        Assert(SampleVariationSelector.ApplyPrimaryOverride("builtin:blue", 0, 119, 6, 6) == 6,
            "mechanical W release pool must keep its spatial index");
        Assert(SampleVariationSelector.ApplyPrimaryOverride("builtin:red", 0, 119, 6, samples) == 6,
            "W override must apply only to the mechanical preset");
        Assert(SampleVariationSelector.ApplyPrimaryOverride("builtin:blue", 1, 119, 6, samples) == 6,
            "W override must apply only to the letter pool");
        Assert(SampleVariationSelector.ApplyPrimaryOverride("builtin:blue", 0, 68, 6, samples) == 6,
            "W override must apply only to the W key");

        // Near neighbours differ only marginally in pitch/gain; far keys differ more.
        float nearPitch = Math.Abs(SampleVariationSelector.SpatialPitch(0.50f) -
                                    SampleVariationSelector.SpatialPitch(0.51f));
        float farPitch = Math.Abs(SampleVariationSelector.SpatialPitch(0f) -
                                  SampleVariationSelector.SpatialPitch(1f));
        Assert(farPitch > nearPitch * 10f, "pitch difference must grow with distance");
        Assert(farPitch > 0.0079f && farPitch < 0.0081f, "pitch range must be about ±0.4%");
        Assert(Math.Abs(SampleVariationSelector.SpatialPitch(0.5f) - 1f) < 1e-6f, "centre position must be pitch-neutral");

        for (int i = 0; i <= 100; i++)
        {
            float position = i / 100f;
            float gain = SampleVariationSelector.SpatialGain(position);
            Assert(gain <= 1f && gain >= 0.954f, "spatial gain must never exceed unity or leave the -0.4 dB budget");
        }

        Assert(Math.Abs(SampleVariationSelector.SpatialGain(0.5f) - 1f) < 1e-6f, "centre position must be gain-neutral");
        Assert(SampleVariationSelector.SpatialGain(1f) < SampleVariationSelector.SpatialGain(0.75f), "gain must fall toward the edge");
    }

    private static void TestKpsForceModel()
    {
        float[] expectedGains = { 0.2511886f, 0.5011872f, 0.7079458f, 1.0f };
        for (int i = 0; i < expectedGains.Length; i++)
        {
            AssertNear(KpsForceModel.TierGains[i], expectedGains[i], 0.00001f,
                "force tier " + i + " gain should match -12/-6/-3/0 dB");
        }

        Assert(KpsForceModel.TierForKps(0.0) == 0, "zero KPS is soft");
        Assert(KpsForceModel.TierForKps(2.0) == 0, "2.0 KPS is soft");
        Assert(KpsForceModel.TierForKps(3.499) == 0, "below 3.5 KPS is soft");
        Assert(KpsForceModel.TierForKps(3.5) == 1, "3.5 KPS enters medium");
        Assert(KpsForceModel.TierForKps(4.999) == 1, "below 5.0 KPS stays medium");
        Assert(KpsForceModel.TierForKps(5.0) == 2, "5.0 KPS enters hard");
        Assert(KpsForceModel.TierForKps(6.499) == 2, "below 6.5 KPS stays hard");
        Assert(KpsForceModel.TierForKps(6.5) == 3, "6.5 KPS enters slam");
        Assert(KpsForceModel.TierForKps(15.0) == 3, "above 6.5 KPS stays slam");
        Assert(KpsForceModel.TierForKps(double.NaN) == 0, "NaN KPS falls back to soft");

        var model = new KpsForceModel();
        Assert(!model.HasHistory, "fresh model has no press history");
        AssertNear(model.CurrentGainOrFallback(2.0), KpsForceModel.TierGains[0], 0.00001f,
            "BPM-only query gives the soft gain but must not create history");
        Assert(!model.HasHistory, "querying a fallback gain must not start history");

        // First press has no interval: use the BPM estimate for this press.
        float gain = model.RegisterPress(0.0, 6.5);
        AssertNear(gain, KpsForceModel.TierGains[3], 0.00001f, "first press uses BPM estimate");
        Assert(model.HasHistory && !model.HasMeasuredKps, "BPM-only press is not a measured KPS");
        AssertNear((float)model.CurrentKps, 6.5f, 0.0001f, "first press KPS comes from BPM");

        // Second distinct press gives an actual 2.0 KPS interval. The BPM value
        // must not be blended into the first measured value.
        gain = model.RegisterPress(0.5, 6.5);
        Assert(model.HasMeasuredKps, "second hit group establishes measured KPS");
        AssertNear((float)model.CurrentKps, 2.0f, 0.0001f, "0.5 s interval is 2.0 KPS");
        AssertNear(gain, KpsForceModel.TierGains[0], 0.00001f, "2 KPS plays soft");

        // A second key of the same chord (within 30 ms) must neither create a
        // huge KPS nor move the reference time for the next group.
        gain = model.RegisterPress(0.51, 6.5);
        AssertNear((float)model.CurrentKps, 2.0f, 0.0001f, "chord partner must not change KPS");
        AssertNear(gain, KpsForceModel.TierGains[0], 0.00001f, "chord partner uses same tier");

        // 0.25 s after the chord's first press: instantaneous 4 KPS, smoothed
        // half-way from 2 -> 3 KPS (still the soft tier).
        gain = model.RegisterPress(0.75, 6.5);
        AssertNear((float)model.CurrentKps, 3.0f, 0.0002f, "first measured transition is smoothed 50%");
        Assert(gain < KpsForceModel.TierGains[1], "3 KPS remains in the soft tier");

        // 0.20 s later: instantaneous 5 KPS, smoothed 3 -> 4 KPS (medium).
        gain = model.RegisterPress(0.95, 6.5);
        AssertNear((float)model.CurrentKps, 4.0f, 0.0002f, "0.2 s interval settles at 4 KPS");
        AssertNear(gain, KpsForceModel.TierGains[1], 0.00001f, "4 KPS plays medium");

        // 0.15 s later: instantaneous 6.667 KPS, smoothed 4 -> 5.333 KPS (hard).
        gain = model.RegisterPress(1.10, 6.5);
        AssertNear((float)model.CurrentKps, 5.333333f, 0.0005f, "fast interval enters 5 KPS range");
        AssertNear(gain, KpsForceModel.TierGains[2], 0.00001f, "5.33 KPS plays hard");

        // More than 2 s without a press: history is stale, so the next press
        // uses the BPM estimate and starts a new history.
        gain = model.RegisterPress(3.5, 2.0);
        AssertNear(gain, KpsForceModel.TierGains[0], 0.00001f, "post-idle press uses BPM estimate");
        Assert(!model.HasMeasuredKps, "post-idle BPM press has no measured KPS yet");
        AssertNear((float)model.CurrentKps, 2.0f, 0.0001f, "post-idle BPM value becomes current KPS");
        Assert(model.HasHistory, "post-idle press starts a new history");

        gain = model.RegisterPress(4.0, 2.0);
        AssertNear(gain, KpsForceModel.TierGains[0], 0.00001f, "0.5 s after idle is measured at 2 KPS");
        AssertNear((float)model.CurrentKps, 2.0f, 0.0001f, "post-idle measured KPS replaces BPM estimate");

        model.Reset();
        Assert(!model.HasHistory && !model.HasMeasuredKps, "Reset clears history");
        AssertNear((float)model.CurrentKps, 0f, 0.00001f, "Reset clears current KPS");

        var clampModel = new KpsForceModel();
        AssertNear(clampModel.RegisterPress(0.0, 100.0), KpsForceModel.TierGains[3], 0.00001f,
            "very fast BPM estimate clamps to slam");
        AssertNear((float)clampModel.CurrentKps, (float)KpsForceModel.MaxKps, 0.0001f,
            "BPM fallback clamps to max KPS");

        // 1.0.0 two-key alternating random-gain eligibility.
        AssertNear(AlternatingKeyJitter.GainForDbOffset(0f), 1f, 0.000001f, "-0 dB gain");
        AssertNear(AlternatingKeyJitter.GainForDbOffset(-1f), 0.891251f, 0.00001f, "-1 dB gain");
        AssertNear(AlternatingKeyJitter.GainForDbOffset(1f), 1.1220185f, 0.00001f, "+1 dB gain");
        AssertNear(AlternatingKeyJitter.MaxGainMultiplier, 1.1220185f, 0.00001f,
            "jitter gain ceiling");

        var alternation = new AlternatingKeyJitter();
        int[] alternatingKeys = { 4, 8, 4, 8, 4, 8 };
        double pressTime = 10.0;
        for (int i = 0; i < alternatingKeys.Length; i++)
        {
            if (i > 0)
            {
                pressTime += 0.1; // 10 KPS
            }

            alternation.RegisterPress(pressTime, alternatingKeys[i]);
            bool eligible = alternation.IsEligible(pressTime, 10.0, alternatingKeys[i]);
            if (i < AlternatingKeyJitter.RequiredPresses - 1)
            {
                Assert(!eligible, "fewer than six alternating presses must not qualify");
            }
            else
            {
                Assert(eligible, "six alternating presses at 10 KPS must qualify");
            }
        }

        Assert(alternation.IsEligible(pressTime, 6.0, 8), "6 KPS lower boundary must qualify");
        Assert(alternation.IsEligible(pressTime, 12.0, 4), "12 KPS upper boundary must qualify");
        Assert(!alternation.IsEligible(pressTime, 5.999, 8), "below 6 KPS must not qualify");
        Assert(!alternation.IsEligible(pressTime, 12.001, 8), "above 12 KPS must not qualify");
        Assert(!alternation.IsEligible(pressTime, double.NaN, 8), "NaN KPS must not qualify");
        Assert(!alternation.IsEligible(pressTime, 10.0, 65), "third key must not qualify as a pair member");
        Assert(alternation.IsEligible(pressTime + 2.0, 10.0, 8), "2 s idle boundary must still qualify");
        Assert(!alternation.IsEligible(pressTime + 2.001, 10.0, 8), "stale alternating run must not qualify");

        alternation.RegisterPress(pressTime + 0.1, 65);
        Assert(!alternation.IsEligible(pressTime + 0.1, 10.0, 65), "third key must break the alternating run");
        Assert(!alternation.IsEligible(pressTime + 0.1, 10.0, 8), "old pair must not stay eligible after a break");

        // Near-simultaneous presses break the run and trigger a short cooldown.
        alternation.Reset();
        alternation.RegisterPress(20.0, 4);
        alternation.RegisterPress(20.01, 8);
        Assert(alternation.RecentPressCount == 0, "a chord/near-simultaneous press must reset the run");
        alternation.RegisterPress(20.02, 4);
        Assert(alternation.RecentPressCount == 0, "a press inside the chord cooldown must be ignored");
        double start = 20.05;
        for (int i = 0; i < 5; i++)
        {
            alternation.RegisterPress(start + i * 0.1, (i & 1) == 0 ? 4 : 8);
            Assert(alternation.RecentPressCount == i + 1, "presses after the cooldown must start a new run");
        }

        Assert(!alternation.IsEligible(start + 0.4, 10.0, 4), "five presses after a chord must not qualify");
        alternation.RegisterPress(start + 0.5, 8);
        Assert(alternation.IsEligible(start + 0.5, 10.0, 8), "six alternating presses after a chord must qualify");

        alternation.RegisterPress(start + 3.0, 8);
        Assert(alternation.RecentPressCount == 1, "more than 2 s without a press must start a new run");
        Assert(!alternation.IsEligible(start + 3.0, 10.0, 8), "a single press after idle must not qualify");

        var queryModel = new KpsForceModel();
        AssertNear((float)queryModel.CurrentKpsOrFallback(7.0), 7f, 0.0001f, "KPS query must return BPM fallback");
        Assert(!queryModel.HasHistory, "KPS query must not create history");
        queryModel.RegisterPress(0.0, 7.0);
        AssertNear((float)queryModel.CurrentKpsOrFallback(2.0), 7f, 0.0001f,
            "KPS query must return the measured/current value once history exists");

        // 1.0.0 repeated single-key random-gain eligibility (KPS range independent).
        var repeated = new RepeatedKeyJitter();
        repeated.RegisterPress(30.0, 87);
        Assert(!repeated.IsEligible(30.0, 87), "one press must not qualify for repeated-key jitter");
        repeated.RegisterPress(30.1, 87);
        Assert(!repeated.IsEligible(30.1, 87), "two presses must not qualify for repeated-key jitter");
        repeated.RegisterPress(30.2, 87);
        Assert(repeated.IsEligible(30.2, 87), "third consecutive same-key press must qualify regardless of KPS");
        Assert(!repeated.IsEligible(30.2, 65), "a different key must not qualify as the repeated key");
        Assert(repeated.IsEligible(30.7, 87), "0.5 s idle boundary must still qualify for repeated-key jitter");
        Assert(!repeated.IsEligible(30.7001, 87), "more than 0.5 s idle must not qualify for repeated-key jitter");

        repeated.RegisterPress(30.3, 65);
        Assert(!repeated.IsEligible(30.3, 65), "a different key starts a new one-press streak");
        Assert(!repeated.IsEligible(30.3, 87), "the old key must not qualify after a different key");
        repeated.RegisterPress(30.4, 65);
        repeated.RegisterPress(30.5, 65);
        Assert(repeated.IsEligible(30.5, 65), "three presses of the new key must qualify");

        repeated.RegisterChord(40.0);
        Assert(!repeated.IsEligible(40.0, 65), "a chord must reset the repeated-key run");
        repeated.RegisterPress(40.01, 87);
        Assert(repeated.StreakCount == 0, "a press inside the chord cooldown must not start a streak");
        repeated.RegisterPress(40.05, 87);
        Assert(repeated.StreakCount == 1, "a press after cooldown must start a new repeated-key streak");
        repeated.RegisterPress(40.15, 87);
        repeated.RegisterPress(40.25, 87);
        Assert(repeated.IsEligible(40.25, 87), "three presses after a chord must qualify");
        repeated.RegisterPress(40.76, 87);
        Assert(repeated.StreakCount == 1, "more than 0.5 s idle must reset the repeated-key streak");
        Assert(!repeated.IsEligible(40.76, 87), "one press after idle must not qualify");
    }

    private static void TestRawDecodeLevels()
    {
        byte[] quiet = BuildWav(1, 16, 1, 48000, 2000, (frame, channel) => (float)Math.Sin(frame * 0.1) * 0.2f);
        byte[] loud = BuildWav(1, 16, 1, 48000, 2000, (frame, channel) => (float)Math.Sin(frame * 0.1 + 0.2) * 0.4f);
        WavAudio rawQuiet;
        WavAudio rawLoud;
        WavAudio normQuiet;
        WavAudio normLoud;
        string error;
        Assert(WavDecoder.TryDecodeRaw(quiet, out rawQuiet, out error), error);
        Assert(WavDecoder.TryDecodeRaw(loud, out rawLoud, out error), error);
        Assert(WavDecoder.TryDecode(quiet, out normQuiet, out error), error);
        Assert(WavDecoder.TryDecode(loud, out normLoud, out error), error);

        AssertNear(rawQuiet.NormalizedPeak, 0.20f, 0.002f, "raw quiet peak should be preserved");
        AssertNear(rawLoud.NormalizedPeak, 0.40f, 0.002f, "raw loud peak should be preserved");
        Assert(rawLoud.NormalizedPeak > rawQuiet.NormalizedPeak * 1.8f, "raw decode should preserve relative levels");
        AssertNear(normQuiet.NormalizedPeak, WavDecoder.TargetPeak, 0.00002f, "normalised quiet peak");
        AssertNear(normLoud.NormalizedPeak, WavDecoder.TargetPeak, 0.00002f, "normalised loud peak");
    }

    private static void TestPcmAndFloatMatrix()
    {
        var cases = new[]
        {
            (Tag: 1, Bits: 8, Channels: 1),
            (Tag: 1, Bits: 16, Channels: 1),
            (Tag: 1, Bits: 24, Channels: 1),
            (Tag: 1, Bits: 32, Channels: 1),
            (Tag: 3, Bits: 32, Channels: 1),
            (Tag: 1, Bits: 16, Channels: 2),
            (Tag: 1, Bits: 24, Channels: 2),
            (Tag: 3, Bits: 32, Channels: 2),
            (Tag: 1, Bits: 16, Channels: 8),
        };

        foreach (var c in cases)
        {
            int frames = 2400;
            byte[] wav = BuildWav(c.Tag, c.Bits, c.Channels, 48000, frames, (frame, channel) =>
            {
                double phase = frame * 0.073 + channel * 0.19;
                return (float)(Math.Sin(phase) * 0.8 + (channel == 0 ? 0.0 : 0.08 * (channel + 1)));
            });
            WavAudio audio;
            string error;
            string label = "tag=" + c.Tag + ", bits=" + c.Bits + ", channels=" + c.Channels;
            Assert(WavDecoder.TryDecode(wav, out audio, out error), label + ": " + error);
            Assert(audio.Samples.Length == frames, label + ": frame count");
            Assert(audio.SourceChannels == c.Channels, label + ": channel metadata");
            Assert(audio.SourceBitsPerSample == c.Bits, label + ": bit metadata");
            Assert(audio.SampleRate == 48000, label + ": rate metadata");
            AssertNear(audio.NormalizedPeak, WavDecoder.TargetPeak, 0.00002f, label + ": normalised peak");
            double mean = audio.Samples.Average(s => (double)s);
            Assert(Math.Abs(mean) < 0.00001, label + ": DC not removed (" + mean + ")");
            Assert(audio.Samples.All(s => !float.IsNaN(s) && !float.IsInfinity(s)), label + ": non-finite output");
        }
    }

    private static void TestContainerVariants()
    {
        // Extra LIST chunk before fmt; data chunk before fmt; canonical fmt first.
        foreach (bool extensible in new[] { false, true })
        {
            foreach (bool listChunk in new[] { false, true })
            {
                foreach (bool dataFirst in new[] { false, true })
                {
                    byte[] wav = BuildWav(1, 16, 1, 44100, 1200,
                        (frame, channel) => (float)Math.Sin(frame * 0.11) * 0.6f,
                        extensible, listChunk, dataFirst);
                    WavAudio audio;
                    string error;
                    string label = "ext=" + extensible + ", list=" + listChunk + ", dataFirst=" + dataFirst;
                    Assert(WavDecoder.TryDecode(wav, out audio, out error), label + ": " + error);
                    Assert(audio.Samples.Length == 1200, label + ": frame count");
                    Assert(audio.SampleRate == 44100, label + ": sample rate");
                    AssertNear(audio.NormalizedPeak, WavDecoder.TargetPeak, 0.00002f, label + ": peak");
                }
            }
        }

        byte[] floatExtensible = BuildWav(3, 32, 1, 48000, 1000,
            (frame, channel) => (float)Math.Sin(frame * 0.09) * 0.5f,
            extensible: true);
        WavAudio floatAudio;
        string floatError;
        Assert(WavDecoder.TryDecode(floatExtensible, out floatAudio, out floatError), "float extensible: " + floatError);
        Assert(floatAudio.Samples.Length == 1000, "float extensible frame count");
    }

    private static void TestDownmixAndDcRemoval()
    {
        int frames = 1600;
        byte[] wav = BuildWav(1, 16, 2, 48000, frames, (frame, channel) =>
        {
            float signal = (float)Math.Sin(frame * 0.083);
            // Same signal on both channels -> downmix must remain 1x, not 2x.
            return signal;
        });
        WavAudio audio;
        string error;
        Assert(WavDecoder.TryDecode(wav, out audio, out error), error);
        Assert(audio.Samples.Length == frames, "stereo downmix frame count");
        AssertNear(audio.NormalizedPeak, WavDecoder.TargetPeak, 0.00002f, "stereo downmix peak");

        // DC only: after offset removal the clip is silent and must be rejected.
        byte[] dc = BuildWav(1, 16, 1, 48000, 800, (frame, channel) => 0.31f);
        WavAudio dcAudio;
        string dcError;
        Assert(!WavDecoder.TryDecode(dc, out dcAudio, out dcError), "DC-only WAV must be rejected");
        Assert(!string.IsNullOrEmpty(dcError), "DC-only error message missing");

        // Offset + AC: offset must be removed, AC peak normalised.
        byte[] offset = BuildWav(1, 16, 1, 48000, 800, (frame, channel) => (float)(Math.Sin(frame * 0.2) * 0.2 + 0.35));
        WavAudio offsetAudio;
        string offsetError;
        Assert(WavDecoder.TryDecode(offset, out offsetAudio, out offsetError), offsetError);
        double mean = offsetAudio.Samples.Average(s => (double)s);
        Assert(Math.Abs(mean) < 0.00001, "DC offset survived decode");
        AssertNear(offsetAudio.NormalizedPeak, WavDecoder.TargetPeak, 0.00002f, "offset AC peak");
    }

    private static void TestRejections()
    {
        WavAudio audio;
        string error;
        Assert(!WavDecoder.TryDecode(null, out audio, out error) && error != null, "null accepted");
        Assert(!WavDecoder.TryDecode(Array.Empty<byte>(), out audio, out error) && error != null, "empty accepted");
        Assert(!WavDecoder.TryDecode(Encoding.ASCII.GetBytes("not a wave file at all"), out audio, out error) && error != null, "garbage accepted");

        byte[] valid = BuildWav(1, 16, 1, 48000, 960, (frame, channel) => (float)Math.Sin(frame * 0.1) * 0.4f);
        Assert(!WavDecoder.TryDecode(valid.Take(valid.Length - 7).ToArray(), out audio, out error) && error != null, "truncated accepted");

        byte[] badFormat = BuildWav(2, 4, 1, 48000, 960, (frame, channel) => 0f);
        Assert(!WavDecoder.TryDecode(badFormat, out audio, out error) && error != null, "ADPCM accepted");

        byte[] tooManyChannels = BuildWav(1, 16, 9, 48000, 100, (frame, channel) => 0f);
        Assert(!WavDecoder.TryDecode(tooManyChannels, out audio, out error) && error != null, "9 channels accepted");

        byte[] lowRate = BuildWav(1, 16, 1, 4000, 100, (frame, channel) => 0f);
        Assert(!WavDecoder.TryDecode(lowRate, out audio, out error) && error != null, "4 kHz accepted");

        byte[] highRate = BuildWav(1, 16, 1, 384000, 100, (frame, channel) => 0f);
        Assert(!WavDecoder.TryDecode(highRate, out audio, out error) && error != null, "384 kHz accepted");

        byte[] unsupportedBits = BuildWav(1, 12, 1, 48000, 100, (frame, channel) => 0f);
        Assert(!WavDecoder.TryDecode(unsupportedBits, out audio, out error) && error != null, "12-bit accepted");

        byte[] nanFloat = BuildWav(3, 32, 1, 48000, 64, (frame, channel) => frame == 5 ? float.NaN : 0.1f);
        Assert(!WavDecoder.TryDecode(nanFloat, out audio, out error) && error != null, "NaN float accepted");

        byte[] silent = BuildWav(1, 16, 1, 48000, 800, (frame, channel) => 0f);
        Assert(!WavDecoder.TryDecode(silent, out audio, out error) && error != null, "silent accepted");

        byte[] noData = StripChunk(valid, "data");
        Assert(!WavDecoder.TryDecode(noData, out audio, out error) && error != null, "missing data accepted");
        byte[] noFmt = StripChunk(valid, "fmt ");
        Assert(!WavDecoder.TryDecode(noFmt, out audio, out error) && error != null, "missing fmt accepted");

        byte[] zeroFrames = BuildWav(1, 16, 1, 48000, 0, (frame, channel) => 0f);
        Assert(!WavDecoder.TryDecode(zeroFrames, out audio, out error) && error != null, "zero frames accepted");

        byte[] oddBlockAlign = (byte[])valid.Clone();
        int fmtOffset = FindChunk(oddBlockAlign, "fmt ");
        oddBlockAlign[fmtOffset + 12] = 4; // blockAlign = 4 for 16-bit mono is invalid
        Assert(!WavDecoder.TryDecode(oddBlockAlign, out audio, out error) && error != null, "wrong blockAlign accepted");

        byte[] twoData = ConcatWithSecondData(valid);
        Assert(!WavDecoder.TryDecode(twoData, out audio, out error) && error != null, "two data chunks accepted");
    }

    private static void TestDurationLimit()
    {
        byte[] exactlyFive = BuildWav(1, 8, 1, 8000, 40000, (frame, channel) => (float)Math.Sin(frame * 0.05) * 0.4f);
        WavAudio audio;
        string error;
        Assert(WavDecoder.TryDecode(exactlyFive, out audio, out error), "5-second WAV rejected: " + error);
        Assert(audio.DurationSeconds == 5f, "5-second duration mismatch");

        byte[] tooLong = BuildWav(1, 8, 1, 8000, 40001, (frame, channel) => (float)Math.Sin(frame * 0.05) * 0.4f);
        Assert(!WavDecoder.TryDecode(tooLong, out audio, out error) && error != null, "5.000125-second WAV accepted");
    }

    // ---------- synthetic WAV builders ----------

    private static byte[] BuildWav(
        int effectiveTag,
        int bits,
        int channels,
        int sampleRate,
        int frames,
        Func<int, int, float> sampleAt,
        bool extensible = false,
        bool listChunk = false,
        bool dataFirst = false)
    {
        int bytesPerSample = Math.Max(1, bits / 8);
        int blockAlign = Math.Max(1, channels * bytesPerSample);
        byte[] data = new byte[blockAlign * frames];
        int cursor = 0;
        for (int frame = 0; frame < frames; frame++)
        {
            for (int channel = 0; channel < channels; channel++)
            {
                float value = sampleAt(frame, channel);
                int offset = cursor;
                cursor += bytesPerSample;
                if (effectiveTag == 3)
                {
                    WriteSingle(data, offset, value);
                    continue;
                }

                switch (bits)
                {
                    case 8:
                        data[offset] = (byte)Math.Clamp((int)Math.Round(value * 127f) + 128, 0, 255);
                        break;
                    case 16:
                        WriteInt16(data, offset, (short)Math.Clamp((int)Math.Round(value * 32767f), short.MinValue, short.MaxValue));
                        break;
                    case 24:
                        int v24 = Math.Clamp((int)Math.Round(value * 8388607f), -8388608, 8388607);
                        data[offset] = (byte)v24;
                        data[offset + 1] = (byte)(v24 >> 8);
                        data[offset + 2] = (byte)(v24 >> 16);
                        break;
                    case 32:
                        int v32 = (int)Math.Clamp(Math.Round((double)value * 2147483647.0), int.MinValue, int.MaxValue);
                        WriteInt32(data, offset, v32);
                        break;
                    default:
                        // Allows intentionally unsupported bit depths to reach the parser.
                        break;
                }
            }
        }

        byte[] fmtPayload;
        if (extensible)
        {
            fmtPayload = new byte[40];
            WriteInt16(fmtPayload, 0, unchecked((short)0xFFFE));
            WriteInt16(fmtPayload, 2, (short)channels);
            WriteInt32(fmtPayload, 4, sampleRate);
            WriteInt32(fmtPayload, 8, Math.Max(1, sampleRate * blockAlign));
            WriteInt16(fmtPayload, 12, (short)blockAlign);
            WriteInt16(fmtPayload, 14, (short)bits);
            WriteInt16(fmtPayload, 16, 22);
            WriteInt16(fmtPayload, 18, (short)bits);
            WriteInt32(fmtPayload, 20, channels == 2 ? 3 : 4);
            WriteInt16(fmtPayload, 24, (short)effectiveTag);
        }
        else
        {
            fmtPayload = new byte[16];
            WriteInt16(fmtPayload, 0, (short)effectiveTag);
            WriteInt16(fmtPayload, 2, (short)channels);
            WriteInt32(fmtPayload, 4, sampleRate);
            WriteInt32(fmtPayload, 8, Math.Max(1, sampleRate * blockAlign));
            WriteInt16(fmtPayload, 12, (short)blockAlign);
            WriteInt16(fmtPayload, 14, (short)bits);
        }

        using var body = new MemoryStream();
        using var writer = new BinaryWriter(body, Encoding.ASCII, leaveOpen: true);
        writer.Write(Encoding.ASCII.GetBytes("WAVE"));
        if (listChunk)
        {
            WriteChunk(writer, "LIST", Encoding.ASCII.GetBytes("INFOISFT\u0006\u0000\u0000\u0000test\u0000\u0000"));
        }

        if (dataFirst)
        {
            WriteChunk(writer, "data", data);
            WriteChunk(writer, "fmt ", fmtPayload);
        }
        else
        {
            WriteChunk(writer, "fmt ", fmtPayload);
            WriteChunk(writer, "data", data);
        }

        writer.Flush();
        byte[] bodyBytes = body.ToArray();
        using var riff = new MemoryStream();
        using var final = new BinaryWriter(riff, Encoding.ASCII, leaveOpen: true);
        final.Write(Encoding.ASCII.GetBytes("RIFF"));
        final.Write(bodyBytes.Length);
        final.Write(bodyBytes);
        final.Flush();
        return riff.ToArray();
    }

    private static void WriteChunk(BinaryWriter writer, string id, byte[] payload)
    {
        writer.Write(Encoding.ASCII.GetBytes(id));
        writer.Write(payload.Length);
        writer.Write(payload);
        if ((payload.Length & 1) != 0)
        {
            writer.Write((byte)0);
        }
    }

    private static byte[] StripChunk(byte[] file, string id)
    {
        using var body = new MemoryStream();
        using var writer = new BinaryWriter(body, Encoding.ASCII, leaveOpen: true);
        writer.Write(Encoding.ASCII.GetBytes("WAVE"));
        int position = 12;
        byte[] target = Encoding.ASCII.GetBytes(id);

        while (position + 8 <= file.Length)
        {
            bool remove = file[position] == target[0] && file[position + 1] == target[1] &&
                          file[position + 2] == target[2] && file[position + 3] == target[3];
            int size = BitConverter.ToInt32(file, position + 4);
            int payloadStart = position + 8;
            if (!remove)
            {
                writer.Write(file, position, 8 + size + (size & 1));
            }

            position = payloadStart + size + (size & 1);
        }

        writer.Flush();
        byte[] rest = body.ToArray();
        using var output = new MemoryStream();
        using var result = new BinaryWriter(output, Encoding.ASCII, leaveOpen: true);
        result.Write(Encoding.ASCII.GetBytes("RIFF"));
        result.Write(rest.Length);
        result.Write(rest);
        result.Flush();
        return output.ToArray();
    }

    private static int FindChunk(byte[] file, string id)
    {
        int position = 12;
        while (position + 8 <= file.Length)
        {
            if (file[position] == id[0] && file[position + 1] == id[1] &&
                file[position + 2] == id[2] && file[position + 3] == id[3])
            {
                return position + 8;
            }

            int size = BitConverter.ToInt32(file, position + 4);
            position += 8 + size + (size & 1);
        }

        throw new InvalidOperationException("Chunk not found: " + id);
    }

    private static byte[] ConcatWithSecondData(byte[] file)
    {
        int fmt = FindChunk(file, "fmt ") - 8;
        int fmtPayloadSize = BitConverter.ToInt32(file, fmt + 4);
        int data = FindChunk(file, "data") - 8;
        int dataPayloadSize = BitConverter.ToInt32(file, data + 4);
        using var body = new MemoryStream();
        using var writer = new BinaryWriter(body, Encoding.ASCII, leaveOpen: true);
        writer.Write(Encoding.ASCII.GetBytes("WAVE"));
        writer.Write(file, fmt, 8 + fmtPayloadSize + (fmtPayloadSize & 1));
        writer.Write(file, data, 8 + dataPayloadSize + (dataPayloadSize & 1));
        writer.Write(file, data, 8 + dataPayloadSize + (dataPayloadSize & 1));
        writer.Flush();
        byte[] payload = body.ToArray();
        using var output = new MemoryStream();
        using var result = new BinaryWriter(output, Encoding.ASCII, leaveOpen: true);
        result.Write(Encoding.ASCII.GetBytes("RIFF"));
        result.Write(payload.Length);
        result.Write(payload);
        result.Flush();
        return output.ToArray();
    }

    private static void WriteInt16(byte[] destination, int offset, short value)
    {
        destination[offset] = (byte)value;
        destination[offset + 1] = (byte)(value >> 8);
    }

    private static void WriteInt32(byte[] destination, int offset, int value)
    {
        destination[offset] = (byte)value;
        destination[offset + 1] = (byte)(value >> 8);
        destination[offset + 2] = (byte)(value >> 16);
        destination[offset + 3] = (byte)(value >> 24);
    }

    private static void WriteSingle(byte[] destination, int offset, float value)
    {
        byte[] bytes = BitConverter.GetBytes(value);
        Buffer.BlockCopy(bytes, 0, destination, offset, 4);
    }

    /// <summary>
    /// BS.1770 K-weighted, ungated full-clip loudness at 48 kHz. All shipped
    /// keyboard samples are short, so the full-clip mean square is used as the
    /// relative perceptual loudness target (-12.0 LUFS).
    /// </summary>
    private static double KWeightedLoudness(float[] samples)
    {
        double shelfZ1 = 0.0;
        double shelfZ2 = 0.0;
        double highPassZ1 = 0.0;
        double highPassZ2 = 0.0;
        double sumSquares = 0.0;
        for (int i = 0; i < samples.Length; i++)
        {
            double x = samples[i];
            double shelf = 1.53512485958697 * x + shelfZ1;
            shelfZ1 = -2.69169618940638 * x - (-1.69065929318241) * shelf + shelfZ2;
            shelfZ2 = 1.19839281085285 * x - 0.73248077421585 * shelf;

            double highPass = shelf + highPassZ1;
            highPassZ1 = -2.0 * shelf - (-1.99004745483398) * highPass + highPassZ2;
            highPassZ2 = shelf - 0.99007225036621 * highPass;
            sumSquares += highPass * highPass;
        }

        double meanSquare = sumSquares / Math.Max(1, samples.Length);
        return -0.691 + 10.0 * Math.Log10(Math.Max(meanSquare, 1e-20));
    }

    private static void Assert(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidOperationException(message);
        }
    }

    private static void AssertNear(float actual, float expected, float tolerance, string message)
    {
        if (Math.Abs(actual - expected) > tolerance)
        {
            throw new InvalidOperationException(message + ": expected " + expected + ", got " + actual);
        }
    }
}
