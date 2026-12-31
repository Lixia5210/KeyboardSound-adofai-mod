# Clatterbox "Tactile" source samples (CC0)

This folder holds the real down-stroke source samples and the generic release take used for the `builtin:tactile` / **触感键盘 · 厚实** preset.

## Source and license

- Pack: Clatterbox built-in pack `tactile`, from the [Clatterbox repository](https://github.com/zordhalo/clatterbox), path `src-tauri/resources/packs/tactile/`.
- Every audio file is **CC0 1.0**; Clatterbox checked each Freesound page individually.
- This is a mixed set of boards/mics (as the original pack also notes): the 12 single-key takes are by **StavSounds**, the Enter take is by **alpinemesh**, and the Backspace take is by **yottasounds**.
- The Clatterbox repository's code is Apache-2.0; the audio pack is CC0. No Clatterbox application code or documentation text is redistributed here.

| Local file | Freesound sound | Author | Source |
|---|---|---|---|
| `down-01.mp3` | 766628 | StavSounds | https://freesound.org/people/StavSounds/sounds/766628/ |
| `down-02.mp3` | 766629 | StavSounds | https://freesound.org/people/StavSounds/sounds/766629/ |
| `down-03.mp3` | 766630 | StavSounds | https://freesound.org/people/StavSounds/sounds/766630/ |
| `down-04.mp3` | 766631 | StavSounds | https://freesound.org/people/StavSounds/sounds/766631/ |
| `down-05.mp3` | 766632 | StavSounds | https://freesound.org/people/StavSounds/sounds/766632/ |
| `down-06.mp3` | 766633 | StavSounds | https://freesound.org/people/StavSounds/sounds/766633/ |
| `down-07.mp3` | 766634 | StavSounds | https://freesound.org/people/StavSounds/sounds/766634/ |
| `down-08.mp3` | 766635 | StavSounds | https://freesound.org/people/StavSounds/sounds/766635/ |
| `down-09.mp3` | 766637 | StavSounds | https://freesound.org/people/StavSounds/sounds/766637/ |
| `down-10.mp3` | 766638 | StavSounds | https://freesound.org/people/StavSounds/sounds/766638/ |
| `down-11.mp3` | 766639 | StavSounds | https://freesound.org/people/StavSounds/sounds/766639/ |
| `down-12.mp3` | 766640 | StavSounds | https://freesound.org/people/StavSounds/sounds/766640/ |
| `enter-down-01.mp3` | 627647 | alpinemesh | https://freesound.org/people/alpinemesh/sounds/627647/ |
| `backspace-down-01.mp3` | 380141 | yottasounds | https://freesound.org/people/yottasounds/sounds/380141/ |

The original pack also has `up-01.mp3` (a Foxfire- key-release source sample, Freesound 570755); it is copied here and used as tactile's **letter release** take. Beta.7 derives the space/enter/backspace release approximations from this single generic source sample by a small pitch/low-shelf change (disclosed in docs/release_manifest.json).

## What is included

- `down-01..12.mp3` — 12 real single-key down strokes (durations 142–256 ms; decoded to 48 kHz mono by the importer).
- `enter-down-01.mp3` — one real Enter down stroke.
- `backspace-down-01.mp3` — one real Backspace down stroke.
- There is **no real Space or modifier press source sample** in this pack, so the mod falls back to the letter down pool for those keys. Key-up now plays release sounds: the real `up-01.mp3` for letters, and adapted approximations for space/enter/backspace. Modifier releases fall back to the letter release pool.

`tools/import_real_samples.py` decodes the MP3s via ffmpeg to 48 kHz mono, adds a small subset of +0.25 % pitch variants (6 of 12 single-key takes, 1 Enter variant), matches the mod's loudness window, and writes the preset under `Resources/Sounds/tactile/`. `tools/import_release_samples.py` decodes `up-01.mp3`, levels it, and writes the letter release take under `Resources/Sounds/tactile/release/`.
