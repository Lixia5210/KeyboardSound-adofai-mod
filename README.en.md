# KeyboardSound

Real keyboard click sounds for **A Dance of Fire and Ice (ADOFAI)**, installed through **Unity Mod Manager (UMM)**.

KeyboardSound is an **audio-only** mod. It adds key-down and key-up sounds from six source-sample presets, a fixed position-based sample mapping, KPS-based press loudness, and independent key-up volume. It does not change judgement, input handling, game settings, or save data.

[简体中文](README.md) · [Changelog](CHANGELOG.en.md) · [Releases](../../releases)

> **Release status:** **KeyboardSound `1.0.0` is officially released.** Download `KeyboardSound-1.0.0.zip` and its checksum from [Releases](../../releases/tag/v1.0.0). Once 1.0.0 is installed, future higher versions will be fetched automatically from Releases when the game starts.

> **Usage notice — please read:** KeyboardSound is an independent third-party community mod and is not affiliated with, partnered with, or endorsed by 7th Beat Games or its affiliates. 7th Beat Games provides no warranty for this mod and is not responsible for problems caused by third-party mods. **Mods and Unity Mod Manager may reduce game stability or cause crashes. If compatibility problems appear after a game update, first remove UMM and this mod and wait for a compatible release.** This mod is for PC only and adds audio feedback only. It does not provide a gameplay advantage, bypass account/licensing/DLC checks, or include game files. Once enabled, UMM, game, or mod logs record that the mod was loaded. See [DISCLAIMER.md](DISCLAIMER.md) for the full notice.

## Download and install

**Current version: `1.0.0`.** The release asset is `KeyboardSound-1.0.0.zip`, available from [Releases](../../releases/tag/v1.0.0) or [all Releases](../../releases).

Requirements:

- Windows (developed and tested on Windows)
- A Dance of Fire and Ice **3.4.2** (Unity 6000.3.25f1)
- Unity Mod Manager **0.33.3.0** or newer

Only 3.4.2 has been tested. Other game versions and UMM versions may work, but are not guaranteed.

Installation:

1. Close the game.
2. Install Unity Mod Manager if it is not installed yet.
3. Download `KeyboardSound-1.0.0.zip` from Releases (a `SHA256SUMS.txt` file is also provided).
4. Extract it so that `Info.json`, `KeyboardSound.dll` (the stable bootstrap), `KeyboardSound.Core.dll` (the mod core), `DISCLAIMER.md`, `Resources/`, and `CustomSounds/` are directly inside:

   ```text
   ...\A Dance of Fire and Ice\Mods\KeyboardSound\
   ```

5. Start the game and open the KeyboardSound settings from UMM.

When updating an existing installation:

- Close the game first.
- Keep your `Settings.xml` and your own files under `CustomSounds/`.
- Replace `Info.json`, `KeyboardSound.dll`, `KeyboardSound.Core.dll`, and `Resources/` with the new versions. Remove old `KeyboardSound.dll.*.cache` files if UMM created any. Normal updates only require starting the game; manual replacement is not needed.
- If downgrading or reinstalling manually, also delete `Versions/` and `UpdateCache/`, which only hold automatic-update cache, before placing the desired version in the root.

The release package does not contain a `Settings.xml`. A fresh installation uses these defaults:

| Setting | Default |
|---|---|
| Master switch | On |
| Master volume | 100% |
| Key-up volume | 60% |
| Only in levels | On |
| Single-sample mode | Off |
| Simulate key force from KPS | On |
| UI language | Simplified Chinese (`zh-CN`) |
| Preset | `builtin:blue` — Cherry MX Brown · Warm |
### Automatic updates

Starting with this version, every time the game starts with the mod enabled the stable bootstrap `KeyboardSound.dll` checks this repository's **latest public GitHub release** (drafts and pre-releases are excluded) in the background. No token, account, or manual download is required:

1. Download starts only when the remote version is newer than the highest installed version. Equal/older versions or a repository with no published release leave the installation unchanged.
2. The release must provide `KeyboardSound-<version>.zip` (for example `KeyboardSound-1.0.1.zip`) and `SHA256SUMS.txt`. Download URLs must belong to GitHub Releases of `Lixia5210/KeyboardSound-adofai-mod`.
3. The bootstrap verifies the zip SHA-256, release asset size, and GitHub API `sha256` digest when supplied. It rejects missing/conflicting checksums, version mismatches, path traversal, oversized entries, missing built-in WAVs (210 required), missing resource documentation, or missing core binaries.
4. A verified package is extracted to a temporary directory and moved to `Mods\KeyboardSound\Versions\<version>\`; baseline files are not overwritten. Installation is not considered complete until the new core activates.
5. The new `KeyboardSound.Core.dll` is loaded from bytes in its version directory, so the **new version is active in the current launch without exiting or restarting the game**. `Settings.xml`, custom `CustomSounds`, and key filters stay in the original `Mods\KeyboardSound` root and are not modified by updates.
6. On offline/startup network failures, missing releases, verification/extraction/install failures, or core activation failures, the existing usable payload remains active. The UMM settings footer and `[Update]` lines in `Log.txt` report the result; a failed update does not hang the game.

`KeyboardSound.dll` is kept deliberately stable; normal feature changes belong in `KeyboardSound.Core.dll`. If a future package also carries a new bootstrap binary, it is placed at the baseline path for the **next launch**. The current process keeps using its already-loaded bootstrap but immediately loads the new core from this update. A version whose activation fails receives a `.load-failed` marker and the older payload is used, preventing repeated downloads of the same broken release on every launch; delete that marker to retry manually.

When publishing a new version, maintainers must bump every version consistently (`Info.json`, `KeyboardSound.Core.csproj`, `KeyboardSound.csproj`, `Plugin.Version`, `tools/build.ps1`), create a non-draft, non-prerelease GitHub Release tagged `v<version>`, and upload both `KeyboardSound-<version>.zip` and a `SHA256SUMS.txt` containing the zip's line. `v1.0.0` is now published; because 1.0.0 is already the latest installed version, automatic downloading will trigger only after a higher version (for example `v1.0.1`) is published.

## Features

### Six built-in presets

| Preset | Folder | Key-down WAVs | Key-up WAVs | Total |
|---|---|---:|---:|---:|
| Cherry MX Brown · Warm (`builtin:blue`) | `mechanical` | 57 | 7 | 64 |
| Keychron K10 · Deep & Rich (`builtin:red`) | `deep` | 22 | 9 | 31 |
| MacBook · Light Tap (`builtin:laptop`) | `laptop` | 18 | 12 | 30 |
| Vintage Typewriter · Clack (`builtin:typewriter`) | `typewriter` | 10 | 7 | 17 |
| Classic Office · Crisp (`builtin:classic`) | `classic` | 24 | 19 | 43 |
| Tactile Keyboard · Thick (`builtin:tactile`) | `tactile` | 21 | 4 | 25 |
| **Total** | | **152** | **58** | **210** |

All 210 built-in WAVs are mono, 48 kHz, 16-bit PCM. They are derived from CC0 1.0 source samples and are mastered to the same K-weighted loudness (−12.0 LUFS target), with peaks capped at 0.98. Equal loudness does not mean equal peak level or equal plain RMS.

### Key mapping and sound selection

- Each physical key has one deterministic primary sample. Pressing the same key repeatedly plays the same sample; there is no random sample selection or random panning.
- Normal mode maps the key's physical position on a 104-key ANSI layout to a sample index, then applies a small fixed pitch offset of about ±0.4% and an edge attenuation of at most about −0.4 dB.
- Adjacent keys therefore receive the same or neighbouring takes; distant keys differ more.
- Space uses the longest clip in its resolved pool.
- In the mechanical preset (`builtin:blue`), W is moved from the unusually long `letter-07.wav` take to `letter-04.wav`, while staying different from its immediate neighbours (Q, E, 2, 3, S).
- Key types without their own source samples fall back through the other pools: Enter/Backspace may use the Space pool, then general, then letter.

### KPS-based press loudness

When **Simulate key force from KPS** is enabled, all enabled keys share one of four press-loudness tiers. The tier itself changes only key-down gain and does not change timbre or sample selection; separate two-key alternation and repeated-single-key rules can apply a random offset to both key-down and key-up sounds (see below).

| Global KPS | Press gain |
|---|---:|
| Below 3.5 | −12 dB |
| 3.5 to below 5.0 | −6 dB |
| 5.0 to below 6.5 | −3 dB |
| 6.5 and above | 0 dB |

- Presses within 30 ms are treated as one chord group; only the interval between groups updates KPS.
- Instantaneous KPS is `1 / interval` (clamped to 0.1–15).
- The first measured group is used directly. Later groups use 50% smoothing toward the new instantaneous value.
- After about 2 seconds without a press, the history resets.
- A press with no usable history uses the game's live effective BPM divided by 60 as an initial estimate.
- With asynchronous input enabled and active, native event timestamps are used. Otherwise the mod uses frame time, which is quantised to the frame rate.
- KPS is global and approximate: it is not per-hand or per-key force, and it is not a gameplay input.

### Two-key alternation random volume

While **Simulate key force from KPS** is enabled and its capture context is active:

- the current smoothed global KPS is **6–12 (inclusive)**;
- the last six sound-producing single-key down events alternate strictly between two distinct keys (ABABAB or BABABA);
- a third key, a multi-key batch, a chord/near-simultaneous press less than 30 ms apart, or more than 2 seconds of idle breaks the alternating run.

When these conditions hold, starting with the sixth press, every qualifying alternating key-down and every key-up of those two keys receives an independent uniform random **±1.0 dB** volume offset. The first five presses are not randomized. Key-down and key-up use separate random values; key-up randomization also requires the alternating state and KPS range to hold at release and the released key to be one of the pair. The factor multiplies the existing KPS force, spatial gain, or key-up gain; it does not change samples, pitch, timing, or latency.

Unity caps `AudioSource.volume` at 1.0. At the highest KPS tier with base level near the ceiling, the positive side of the +1 dB offset may be partly truncated; negative offsets are fully applied. The random gain can increase clipping risk.

### Repeated-single-key random volume

While **Simulate key force from KPS** is enabled and its capture context is active, **regardless of KPS**:

- the last three sound-producing single-key down events are the same key;
- no gap between consecutive presses is longer than 0.5 seconds (exactly 0.5 seconds still qualifies).

When these conditions hold, from the third press onward every key-down and every key-up of that key receives an independent uniform random **±1.0 dB** volume offset; the first two presses are not randomized. Key-down and key-up use separate random values; key-up randomization also requires the key to remain in the same repeated-key run at release and the last press to be at most 0.5 seconds old. Pressing a different key starts a new count for that key; a chord (multi-key batch or consecutive presses less than 30 ms apart) breaks the run; more than 0.5 seconds of idle resets it. This rule does not check the KPS range, but it is governed by the KPS simulation switch; its factor multiplies the existing gains and does not change samples, pitch, timing, or latency. The Unity volume-ceiling and clipping notes above also apply.

### Other controls

- **Key-up volume**: an independent 0–100% gain, multiplied by master volume. The default is 60%. Because the built-in WAVs are loudness-matched, 100% uses the full key-up sample level rather than making key-up quieter by design.
- **Single-sample mode**: every key plays the first sample of the current preset (and the first key-up sample on release).
- **Only in levels**: on by default; sound is limited to the actual gameplay input window. When off, every foreground physical keyboard key makes a sound in any game state, while the game window is focused.
- **Individual key switches**: toggle standard 104-key positions in the UI. This only filters sound; it does not change what the game registers.
- **UI languages**: Simplified Chinese, English, and Korean, switchable at the top of the settings window and saved in `Settings.xml`.
- **Custom sounds**: drop a WAV into `CustomSounds/`, or use subfolders for multi-sample presets. See the [Custom sound guide](docs/en/custom-sounds.md).

### Audio-only by design

KeyboardSound has no Harmony patches, no private reflection, no input injection, and no calls to judgement or scoring code. It reads public game input state, only adds audio through its own `AudioSource` objects, and never changes `AudioListener.volume` or any game volume setting.

## How it works

### Voice pool and volume

- 16 logical voices, each played through two identical in-phase `AudioSource` layers (32 sources total). When all voices are busy, the oldest is reused.
- A single voice is budgeted against the current `AudioListener.volume` so that a 0.98-peak sample lands near 0.95 after the game's listener stage at maximum global volume.
- **1–2 active logical voices are not attenuated.** From 3 voices onward, each voice is multiplied by `2 / active` (about −3.5 dB at 3 voices and −6 dB at 4 voices).
- The first two voices can therefore sum above full scale when their peaks align. Game music and other sounds also share the output. There is currently no limiter or soft-clipper in the mod.

### Settings compatibility

Settings use `SchemaVersion` 6. Older settings are migrated on load/save:

- `ReleaseVolume` defaults to 0.6 for very old files without it.
- `ForceFromKps` defaults to on for files older than schema 5.
- `Language` defaults to `zh-CN` for files older than schema 6.
- Existing master volume, key filters, preset choice, and other valid values are preserved.

`Settings.xml` is stored in the mod folder by UMM. Only valid keyboard keys are kept in `DisabledKeys`.

### Custom samples

- Top-level `.wav` file in `CustomSounds/` → one single-sample preset.
- Subfolder containing `.wav` files → one multi-sample preset.
- File name prefixes choose the key-type pool: `letter-`, `space-`, `enter-`, `backspace-`, `modifier-`; unprefixed files go to `general`.
- Optional `release/` subfolder holds key-up WAVs with the same prefixes.
- Supported input: PCM 8/16/24/32-bit or IEEE float 32-bit, `WAVE_FORMAT_EXTENSIBLE`, 1–8 channels, 8–192 kHz, at most 5 seconds, at most 16 MiB per file. Everything is decoded to mono in memory.
- Up to 64 custom presets. Each custom preset supports up to 32 press samples per pool and 64 press samples total; key-up limits are 16 per pool and 64 total.
- Custom files are decoded and bank-peak-normalised, but they are **not** run through the built-in −12 LUFS loudness pipeline. Prepare custom samples if you want matched perceived loudness.
- After changing files, use **Rescan & reload WAVs** in the settings; no restart is needed.

## Build from source

Requirements for building:

- .NET SDK 8 or newer (the test project targets `net8.0`)
- Windows PowerShell
- An installed copy of A Dance of Fire and Ice with its `A Dance of Fire and Ice_Data\Managed` assemblies, including Unity Mod Manager and `SkyHook.Unity.dll`

The build script requires the game folder explicitly:

```powershell
powershell -ExecutionPolicy Bypass -File tools\build.ps1 -GameDir "C:\path\to\A Dance of Fire and Ice"
```

Add `-Install` to copy the staged build into `Mods\KeyboardSound`. The script refuses to run while the game is running. Outputs:

```text
..\dist\KeyboardSound\
..\release\KeyboardSound-1.0.0.zip
```

Run the offline tests with:

```powershell
dotnet run --project tests\KeyboardSound.Tests\KeyboardSound.Tests.csproj -c Release
```

The build script compiles `KeyboardSound.Core.csproj` (the hot-updatable core) and then `KeyboardSound.csproj` (the stable bootstrap/updater), and runs the tests. The 1.0.0 suite has 16 tests covering the 210-WAV contract and loudness target, voice pooling and concurrency, sample selection and the W override, the KPS model and two-key/repeated-single-key jitter eligibility, WAV decoding edge cases, the zh-CN/en/ko UI text tables, and update version/manifest/checksum parsing, verified atomic installation, unsafe-package rejection and old-payload fallback.

### Rebuilding audio assets

Optional; only needed if you change the source samples. Requires Python 3.10+, NumPy, and ffmpeg:

```powershell
python tools\import_real_samples.py --ffmpeg "<path-to-ffmpeg.exe>"
python tools\import_release_samples.py --ffmpeg "<path-to-ffmpeg.exe>"
python tools\normalize_sample_loudness.py
```

The two import scripts overwrite the built-in WAVs and manifests with import-stage levels. The final script must be run after them to bring all 210 files to the delivered −12.0 LUFS target. **Do not run the final script repeatedly on already-mastered files**, because its edge fades accumulate. The import scripts' RMS windows and wide-key RMS allowance are pre-final processing details, not the delivered relative levels.

## Project layout

```text
src/            C# runtime, settings, audio engine, UI, localization; src/Bootstrap is the stable updater/loader
src/Bootstrap/  Version check, release parsing, SHA-256 verification, safe zip extraction, atomic install, byte[] core loading
Resources/      210 built-in WAVs, license, and detailed credits
CustomSounds/   Empty user drop-in folder (README only in this repo)
third_party/    CC0 source audio and source tables with provenance notes
tools/          Import, final loudness, and build scripts
tests/          Dependency-free offline test project
docs/           Audio and release manifests
```

## Credits and license

- **Original materials (code, binaries, build and test scripts, documentation, translations, interface text, audio-processing material, logos, and promotional artwork):** Copyright © 2026 lixia KeyboardSound, **All Rights Reserved (ARR)**. Modification, copying, redistribution, resale, or commercial use requires prior written permission; the limited permission and full terms are in [LICENSE](LICENSE). This is not an open-source project.
- **Built-in audio:** the 210 WAV files are edited derivatives of CC0 1.0 source samples and remain available under CC0 1.0, outside the ARR restrictions. See the [audio license](docs/en/audio-license.md) and the full attribution table in [audio credits](docs/en/audio-credits.md). The source samples and project-maintained cut tables are under [third_party/](third_party/).
- **Source sample credits:** majod (Cherry MX Brown, via Keyslam `mx-brown`); Sadiquecat (Keychron K10 down takes via Cap) and uncouthtangents (Keychron up takes via Keyslam `keychron`); khenshom (MacBook Pro 2018) and Nox_Sound (typewriter) via Cap; unicaegames (Classic Office via Clatterbox); StavSounds, alpinemesh, yottasounds, and Foxfire- (Tactile via Clatterbox).
- **Approximations are disclosed:** some presets use generic key-up takes adapted for Space/Enter/Backspace, and the K10 key-up pool comes from a different Keychron board/session. Details and per-file notes are in the manifests and credit files.

This is a community mod. A Dance of Fire and Ice and Unity Mod Manager are not included, and their authors do not endorse this project.

## Known limitations

- Developed and tested against ADOFAI 3.4.2 and UMM 0.33.3.0. Compatibility with other versions is not guaranteed.
- KPS tiering itself is a global loudness simulation, not real force or per-hand force, and changes only key-down gain; the independent two-key alternation and repeated-single-key ±1 dB rules also affect qualifying key-up sounds.
- The 1–2-voice concurrency rule can produce summed peaks above full scale during chords or dense passages; no limiter is built in.
- Some wide-key and modifier source samples are approximations or fallbacks rather than separate source samples for each physical key.
- UI layout and audio feel in the actual game should be checked in the target environment; only the pure-core logic is covered by automated tests.
- Custom sample loudness is not matched to the built-in banks automatically.
- Automatic updates use GitHub's public Releases API (unauthenticated hourly quota; subject to network/proxy availability) and fall back to the installed payload on failure. Updates are integrity-checked but not publisher-signature verified, so their trust relies on GitHub HTTPS and repository-account security.
- If a new core fails during hot activation the old payload is used and a `.load-failed` marker is recorded. Sounds do not migrate across processes; checks and switches happen at game startup. A new bootstrap binary shipped in a future package becomes effective on the following launch.

## Links

- [简体中文说明](README.md)
- [Changelog](CHANGELOG.en.md)
- [Audio license](docs/en/audio-license.md)
- [Audio credits](docs/en/audio-credits.md)
- [Audio and release manifests](docs/)
- [Third-party source samples](third_party/)
- [Unity Mod Manager](https://www.nexusmods.com/site/mods/21)
