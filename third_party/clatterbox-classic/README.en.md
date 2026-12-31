# Clatterbox "Classic Office" source samples (CC0)

This folder holds the 16 unmodified single-key WAVs used for the `builtin:classic` / **经典办公 · 利落** preset.

## Source and license

- Pack: Clatterbox built-in pack `classic` ("Classic Office"), from the [Clatterbox repository](https://github.com/zordhalo/clatterbox), path `src-tauri/resources/packs/classic/`.
- Original source: [Keyboard Soundpack 1 — Typing and Single Keystrokes](https://opengameart.org/content/keyboard-soundpack-1-typing-and-single-keystrokes) by **unicaegames**, released as **CC0 1.0**.
- The source sample notes in the original pack say the keyboard was a **Cherry KC 1000**, captured with a Shure SM7B and post-processed with iZotope Neutron 2 (informational only; not a claim by KeyboardSound).
- Clatterbox selected 16 of the 32 "Single Keys" takes and shipped them as `down-01..16.wav`; those 16 files are copied here unchanged.
- The Clatterbox repository's code is Apache-2.0; the audio pack is CC0. No Clatterbox application code or documentation text is redistributed here.

## What is included

- `down-01.wav` … `down-16.wav` — 48 kHz stereo, 16-bit, 250 ms each. Each file contains **two** transients: the key press and the key release. Beta.7 splits the 16 files into press and release halves; the press halves feed the letter down pool and the release halves feed the letter release pool.
- There are **no separate space / enter / backspace / modifier source samples** in this pack. The mod therefore falls back to the letter pool for those keys (the preset description says so).
- There are no separate wide-key press/release source sample; space/enter/backspace releases are derived from the longest real release half by a small pitch/low-shelf change (disclosed in docs/release_manifest.json).

`tools/import_real_samples.py` decodes these WAVs to 48 kHz mono, splits press and release at the measured valley (see `CLASSIC_SPLIT_MS`), adds a small subset of +0.25 % pitch variants to the press halves (8 of 16 takes), levels them to the mod's RMS/peak window, and writes the preset under `Resources/Sounds/classic/`. `tools/import_release_samples.py` levels the 16 real release halves and writes `Resources/Sounds/classic/release/`.
