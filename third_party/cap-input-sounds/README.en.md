# Cap input-sounds source samples

This folder keeps the unmodified **CC0 1.0 source samples** used to produce three of KeyboardSound's six built-in sample banks (deep, laptop, typewriter):

- `deep.opus`, `laptop.opus`, `typewriter.opus` — 48 kHz mono Ogg Opus files from the `crates/editor/assets/input-sounds/` folder of [Cap](https://github.com/capsoftware/cap), commit `1b89588d682b88610aa8cc0055f41ca6ce0f2f41`.
- `samples.json` — a small project-maintained table of frame ranges for each key-down stroke in those source samples. It was derived from Cap's public input-sounds sample map; no Cap source code is included.
- `releases.json` — a small project-maintained table of frame ranges for each key-up stroke in the laptop and typewriter source samples (deep has no usable release in Cap's pack; its release comes from a disclosed Keychron approximation).

The other banks use different CC0 sources: `mechanical/` (`builtin:blue`) uses real **Cherry MX Brown** down and release takes from Keyslam's `mx-brown` full pack, captured by **majod** ([Freesound 400167](https://freesound.org/s/400167/)); `deep/` (`builtin:red`) uses the K10 presses above plus **generic Keychron release takes from Keyslam's `keychron` pack** captured by **uncouthtangents** ([Freesound 721247](https://freesound.org/s/721247/)) as a disclosed same-brand approximation; `classic/` (`builtin:classic`) uses unicaegames' OpenGameArt "Keyboard Soundpack 1" via Clatterbox's `classic` pack; `tactile/` (`builtin:tactile`) uses StavSounds, alpinemesh, yottasounds and Foxfire- source samples via Clatterbox's `tactile` pack. See `third_party/keyslam-mx-brown/README.md`, `keyslam-keychron/README.md` and the `clatterbox-classic` / `clatterbox-tactile` READMEs. Cap's old mechanical keyboard source sample (AdrianoAnjos, Freesound 404298) and the short-lived Lumea/grcekh HHKB source are no longer used; their files and offset entries were removed.

Cap's source samples are released as CC0 1.0 (public domain dedication) in their input-sounds asset README. Cap's own source code is AGPL-3.0; none of that code (or Cap documentation text) is redistributed here. Credits for the original source samples used by this mod:

| Bank | Original sound | Source author | Freesound |
|---|---|---|---|
| deep | Keychron k10 A to + individual keys; Keychron k10 space_bar | Sadiquecat | [789628](https://freesound.org/people/Sadiquecat/sounds/789628/), [789630](https://freesound.org/people/Sadiquecat/sounds/789630/) |
| laptop | Computer keyboard typing and keystrokes - Apple MacBook Pro 2018 | khenshom | [565645](https://freesound.org/people/khenshom/sounds/565645/) |
| typewriter | Foley_Object_Typewriter_Keys_&_Return_Mono_NTG4.wav | Nox_Sound | [550340](https://freesound.org/people/Nox_Sound/sounds/550340/) |

The source Opus/WAV files and the offset tables are **not** included in the installed mod/zip. They are kept in the source project for provenance and reproducibility. `tools/import_real_samples.py` decodes the Opus files, takes the key-down strokes listed in `samples.json`, creates closely related pitch variants of those real takes, adds low-shelf/RMS emphasis to large-key pools, and writes the loud mastered WAVs under `Resources/Sounds/<bank>/`. `tools/import_release_samples.py` takes the key-up strokes listed in `releases.json` for laptop/typewriter. No oscillator/noise-synth material is used.
