# Changelog

Notable changes to KeyboardSound.

## [1.0.0] - 2026-12-31

First stable release.

### Added

- Added the bilingual `DISCLAIMER.md` following the 7th Beat Games modding guidelines: independent third-party project with no affiliation or warranty, PC only, mod/UMM stability and crash risk, remove the mod loader after game updates if issues appear, audio only with no advantage, no account/licensing/DLC bypass, no game files included or redistributed, and logging of the modified environment. Synchronized to the README, release package, installed copy, and GitHub Release.
- Startup auto-update: the stable `KeyboardSound.dll` bootstrap checks the GitHub latest release on every game launch. For a newer version it downloads `KeyboardSound-<version>.zip`, verifies `SHA256SUMS.txt` and the GitHub digest, extracts safely into `Versions/<version>/`, then loads the new `KeyboardSound.Core.dll` from bytes so it is active in the same launch without a restart. Failures keep the previous payload and log `[Update]` lines; `Settings.xml` and custom `CustomSounds` are preserved.
- Six built-in presets built from CC0 1.0 keyboard and typewriter source samples: Cherry MX Brown, Keychron K10, MacBook, typewriter, Classic Office, and Tactile.
- 210 built-in WAV files: 152 key-down and 58 key-up samples, each mastered to the same K-weighted loudness target.
- Spatial key mapping with one fixed primary sample per physical key, small position-based pitch and gain offsets, and the Space longest-sample rule.
- Mechanical-preset W override: W uses `letter-04.wav` instead of the unusually long `letter-07.wav` take, while staying distinct from its immediate neighbours.
- KPS-based press loudness simulation with four tiers (−12 / −6 / −3 / 0 dB), 30 ms chord grouping, 50% smoothing, 2 s idle reset, and BPM-based initial estimation.
- Two-key alternation random volume: for KPS 6–12 (inclusive) with six strictly alternating sound-producing single-key presses, both keys receive independent random ±1.0 dB offsets on key-down and key-up from the sixth press onward. A third key, a chord, or more than 2 seconds of idle breaks the run.
- Repeated single-key random volume: regardless of KPS, when the last three sound-producing single-key presses are the same key with no gap longer than 0.5 seconds, that key receives independent random ±1.0 dB offsets on key-down and key-up from the third press onward. A different key starts a new count; a chord or more than 0.5 seconds of idle breaks/resets it; the rule is gated by the KPS simulation switch.
- Independent key-up volume (`ReleaseVolume`).
- Single-sample mode, only-in-levels gating, individual key switches on a 104-key layout, and live diagnostics.
- Settings UI in Simplified Chinese, English, and Korean, with language-aware fonts.
- Optional native asynchronous key timestamps through SkyHook when the game's asynchronous input is active.
- Custom sounds via single WAV files or multi-sample subfolders, with key-type prefixes and optional release samples.

### Changed

- Concurrency gain: 1–2 active logical voices are unattenuated; 3 or more use `2 / active` per voice instead of dividing by the active count.
- All built-in WAVs now share one final loudness pass (BS.1770 K-weighted, ungated full-clip mean square, −12.0 LUFS target, peak ceiling 0.98). The runtime master, KPS, release, spatial, and concurrency gain formulas were not changed by this pass.
- Settings schema is now 6. Existing settings migrate forward: `ReleaseVolume` defaults to 0.6 for very old files, `ForceFromKps` defaults to on for pre-schema-5 files, and `Language` defaults to `zh-CN` for pre-schema-6 files.

### Fixed

- Reduced irregular loudness between presets and between key-down and key-up samples.
- Reduced mechanical-preset W's long-tail mismatch with neighbouring keys.
- Existing settings are preserved across updates; only missing fields are migrated.

### Compatibility

- Tested with A Dance of Fire and Ice 3.4.2 (Unity 6000.3.25f1) and Unity Mod Manager 0.33.3.0 on Windows.
- Audio-only: no judgement, input, game-setting, or save changes.
- Developed with .NET SDK 8; the runtime assembly targets .NET Standard 2.1.
