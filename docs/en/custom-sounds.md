# KeyboardSound custom sound folder (1.0.0)

This is the English version of `CustomSounds/README.txt`.

Three ways to add sounds:

1. **Single WAV:** put one `.wav` file directly in `CustomSounds/`. It becomes a single-sample preset in which every key shares that source sample.
2. **Folder with multiple WAVs:** create a subfolder under `CustomSounds/` and put several `.wav` files in it. It becomes a multi-sample preset.
   - The physical key position maps smoothly to the primary sample: nearby keys are similar, distant keys differ more; pitch changes by at most about ±0.4% and position-based gain by 0 to about −0.4 dB. A given key always uses the same sample.
   - When **Single-sample mode** is enabled in the panel, every key plays only the first sample of the preset's preview pool (normally the `letter` pool).
3. **Optional key-type prefixes:** filenames inside a preset subfolder can start with:

   ```text
   letter-01.wav  space-01.wav  enter-01.wav  backspace-01.wav  modifier-01.wav
   ```

   WAVs without one of these prefixes go to the `general` pool. Missing pools fall back in this order: Enter/Backspace try Space first, then `general`, then `letter`. Space uses the longest sample in its resolved pool for both key-down and key-up.

## Optional key-up samples

Create a `release` subfolder inside the preset subfolder and put key-up WAVs there. The same prefixes distinguish key types:

```text
letter-01.wav  space-01.wav  enter-01.wav  backspace-01.wav  modifier-01.wav
```

If there is no `release` folder, or a key type is missing, the key-up fallback applies (Enter/Backspace try Space first, then `general`, `letter`, and finally any non-empty pool). A key-up sound plays only for keys whose key-down sound actually played.

## KPS-based press loudness

If **Simulate key force from KPS** is enabled, key-down sounds are multiplied by a global gain of about 0.25–1.00 (−12/−6/−3/0 dB, depending on recent key rate). The force tier itself does not affect key-up sounds. It changes only volume; it does not replace samples or change timbre. It applies to custom presets as well.

In addition, when that switch is on and the current global KPS is 6–12 (inclusive), six strictly alternating sound-producing single-key presses between two keys give those two keys independent random ±1.0 dB offsets on both key-down and key-up sounds from the sixth press onward. A chord, a third key, or more than 2 seconds of idle breaks the alternation.

Regardless of KPS, when the last three sound-producing single-key presses are the same key and no gap is longer than 0.5 seconds, that key's key-down and key-up sounds each receive independent random ±1.0 dB offsets from the third press onward. A chord breaks the run; more than 0.5 seconds of idle resets it.

After adding files, open UMM → KeyboardSound and click **Rescan & reload WAVs**. No restart is needed.

## Size limits

- Up to 64 press samples and 64 key-up samples per preset.
- Press samples: up to 32 per pool.
- Key-up samples: up to 16 per pool.
- Maximum WAV file size: 16 MiB.

## Supported formats

- RIFF/WAVE PCM 8/16/24/32-bit or IEEE float 32-bit
- `WAVE_FORMAT_EXTENSIBLE`
- 1–8 channels (downmixed to mono)
- 8–192 kHz
- Maximum 5 seconds per file

MP3/OGG/FLAC/ADPCM are not supported. Raster scanning does not recurse into a second level of subfolders.

## Loudness and quality

Built-in presets are based on real source samples and are mastered to a common K-weighted loudness (target −12 LUFS) with peak processing. Custom presets are peak-normalised as a bank, but they are **not** automatically brought to the built-in −12 LUFS target. Excessively noisy or clipped source samples are not automatically repaired. For best results, use 48 kHz, 16-bit, mono source samples around 40–200 ms with no long silence at the start.

If a file in use is deleted or damaged, the mod falls back to the default built-in preset, shows the reason in the panel, and writes the detailed error to `UMM Log.txt`.
