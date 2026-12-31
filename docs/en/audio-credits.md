# Built-in sound credits (1.0.0)

All built-in WAVs are derivatives of CC0 1.0 source samples. See [audio-license.md](audio-license.md) for the full notice. No synthesized/oscillator material is used.

| Bank / preset | Press source samples | Release source samples | License |
|---|---|---|---|
| `mechanical/release/` and `mechanical/` → `builtin:blue` "樱桃茶轴 · 温润" | majod — Mechanical Keyboard Cherry MX Brown, 24 alpha + 14 wide takes, via Keyslam `mx-brown` ([Freesound 400167](https://freesound.org/s/400167/)) | Same Keyslam `mx-brown` pack's 4 real generic up takes (letters); wide releases adapted from the longest generic up take | CC0 1.0 |
| `deep/` → `builtin:red` "K10 机械键盘 · 深润" | Sadiquecat — Keychron k10 A to + individual keys and Keychron k10 space_bar ([789628](https://freesound.org/people/Sadiquecat/sounds/789628/), [789630](https://freesound.org/people/Sadiquecat/sounds/789630/)) via Cap | **Keyslam `keychron` pack's 6 real generic up takes** (uncouthtangents — Keyboard Typing 80 WPM, [Freesound 721247](https://freesound.org/s/721247/)); different Keychron board/session, a disclosed approximation. Wide releases adapted from the longest generic up | CC0 1.0 |
| `laptop/` → `builtin:laptop` "苹果笔记本 · 轻敲" | khenshom — Computer keyboard typing and keystrokes - Apple MacBook Pro 2018 ([565645](https://freesound.org/people/khenshom/sounds/565645/)) via Cap | Same source's real Cap release slices: 5 letter, 2 space, 2 enter, 2 backspace, 1 modifier | CC0 1.0 |
| `typewriter/` → `builtin:typewriter` "复古打字机 · 敲击" | Nox_Sound — Foley_Object_Typewriter_Keys_&_Return_Mono_NTG4.wav ([550340](https://freesound.org/people/Nox_Sound/sounds/550340/)) via Cap | Same source's real Cap release slices: 4 letter, 1 space, 1 enter, 1 backspace | CC0 1.0 |
| `classic/` → `builtin:classic` "经典办公 · 利落" | unicaegames — Keyboard Soundpack 1, 16 single-key takes, via Clatterbox `classic` ([OpenGameArt](https://opengameart.org/content/keyboard-soundpack-1-typing-and-single-keystrokes)); press halves of the 250 ms files | Release halves of the same 16 files: 16 real letter release takes; wide releases adapted from the longest real release half | CC0 1.0 |
| `tactile/` → `builtin:tactile` "触感键盘 · 厚实" | StavSounds 12 single-key; alpinemesh Enter; yottasounds Backspace, via Clatterbox `tactile` | Foxfire- — key release ([Freesound 570755](https://freesound.org/people/Foxfire-/sounds/570755/)), Clatterbox `up-01.mp3`: 1 real generic release; wide releases adapted from it | CC0 1.0 |

Source pages for tactile presses: StavSounds [766628](https://freesound.org/people/StavSounds/sounds/766628/)–766635 and 766637–766640; alpinemesh [627647](https://freesound.org/people/alpinemesh/sounds/627647/); yottasounds [380141](https://freesound.org/people/yottasounds/sounds/380141/).

## Source packs and processing

- **mechanical**: the full [Keyslam `mx-brown` pack](https://keyslam.com/sounds/mx-brown/) (one 48 kHz FLAC + its JSON): 24 alpha down takes, 14 wide down takes, 4 generic up takes. The 14 wide down takes all feed one shared wide-key pool; KeyboardSound no longer splits them by soft/medium/hard/slam. Enter/Backspace have no dedicated takes and resolve to that Space pool; modifier resolves to letters. The 4 real up takes are the letter release pool. No Keyslam application code is redistributed.
- **deep**: K10 key-down strokes from Cap's `deep.opus`, 15 real takes. Cap's K10 excerpt has no release strokes, so K10's release pool uses real Keychron up takes from Keyslam's `keychron` pack; this is a different source sample and is marked as an approximation. K10's space/enter/backspace releases are adapted from that pack's longest generic up take. Only Cap's CC0 audio and our offset tables (`samples.json`, `releases.json`) are kept; Cap code is AGPL-3.0 and is not redistributed.
- **laptop/typewriter**: Cap's `laptop.opus` and `typewriter.opus`, using real down strokes in `samples.json` and real per-key-type release strokes in `releases.json`. Cap source code is not redistributed.
- **classic**: 16 Clatterbox `classic` WAVs, originally unicaegames' OpenGameArt pack. Each 250 ms file holds a press and a release burst; beta.7 splits them at the measured valley (`CLASSIC_SPLIT_MS`). Only letter source samples exist, so all down/release wide keys and modifier use the letter fallback; no real Space down sample exists. The 3 wide releases are adapted from the longest real release half. No Clatterbox code/docs are redistributed.
- **tactile**: 12 single-key MP3s, one Enter and one Backspace from Clatterbox's `tactile` pack, plus its `up-01.mp3` release. Mixed boards/mics; no real Space or modifier press/release, so those keys use the letter fallback. The 3 wide releases are adapted from the single real release. No Clatterbox code/docs are redistributed.

`tools/import_real_samples.py` writes every down base source sample once (original pitch) and adds **one** +0.25% varispeed variant for a subset of bases. It trims pre-attack silence (1 ms pre-roll), applies low-shelf/RMS emphasis to early wide-key down pools where real samples exist, peak/RMS masters to one window, removes DC and fades edges. No oscillator/noise synthesis and no waveshaping distortion. `tools/import_release_samples.py` picks real release takes, splits classic files, creates the adapted wide releases (Space −1.0%/+2.5 dB @190 Hz; Enter −0.6%/+1.5 dB @200 Hz; Backspace −1.5%/+3.0 dB @180 Hz), and masters them quieter than presses (nominal peak 0.90 ±0.4 dB, cap 0.98; RMS about −19.5..−15.5 dBFS, +1.5 dB allowance for wide keys). Each release file records whether it is adapted and its source take in `docs/release_manifest.json`.

**Final delivered loudness (1.0.0):** after the import-stage processing described above, all 210 shipped WAVs were processed once by `tools/normalize_sample_loudness.py`: DC removal, BS.1770 K-weighted (ungated full-clip mean square) normalization to **−12.0 LUFS**, peak ≤0.98, a look-ahead peak limiter only where a quiet file needed a boost, and 0.5 ms edge fades. The import-stage RMS/peak windows and wide-key RMS allowance are historical processing details; the delivered files are equal in K-weighted loudness, not in peak or plain RMS. Do not repeatedly re-run the final tool on already mastered files (edge fades accumulate).

## Wide-release disclosure

The release source samples below are **not** separate source samples of Space/Enter/Backspace:

- mechanical Space/Enter/Backspace: each adapted from the longest real generic MX Brown up take;
- deep Space/Enter/Backspace: each adapted from the longest real generic Keychron up take (itself from a different board than the K10 presses);
- classic Space/Enter/Backspace: each adapted from the longest real classic letter release;
- tactile Space/Enter/Backspace: each adapted from its only generic release take.

Laptop and typewriter wide releases are real per-category Cap pieces. All other releases (keys that fall back to letters) play a real generic release from their bank/pack.

## Sample counts (1.0.0)

Down WAVs (`Resources/Sounds/<pack>/*.wav`):

| Pool | mechanical (MX Brown) | deep (K10) | laptop (MacBook) | typewriter | classic (Office) | tactile |
|---|---:|---:|---:|---:|---:|---:|
| letter | 36 | 10 | 7 | 6 | 24 | 18 |
| space | 21 | 3 | 3 | 1 | 0 | 0 |
| enter | 0 | 3 | 3 | 2 | 0 | 2 |
| backspace | 0 | 3 | 3 | 1 | 0 | 1 |
| modifier | 0 | 3 | 2 | 0 | 0 | 0 |
| **total** | **57** | **22** | **18** | **10** | **24** | **21** |

Down total **152** = 102 real base takes + 50 variants (mechanical 19, deep 7, laptop 6, typewriter 3, classic 8, tactile 7).

Release WAVs (`Resources/Sounds/<pack>/release/*.wav`):

| Pool | mechanical | deep | laptop | typewriter | classic | tactile |
|---|---:|---:|---:|---:|---:|---:|
| letter | 4 | 6 | 5 | 4 | 16 | 1 |
| space | 1 | 1 | 2 | 1 | 1 | 1 |
| enter | 1 | 1 | 2 | 1 | 1 | 1 |
| backspace | 1 | 1 | 2 | 1 | 1 | 1 |
| modifier | 0 | 0 | 1 | 0 | 0 | 0 |
| **total** | **7** | **9** | **12** | **7** | **19** | **4** |

Release total **58** = 46 real release takes + 12 adapted wide approximations. Grand total **210** WAVs.

Modifier down falls back to letters for mechanical, typewriter, classic and tactile; Enter/Backspace down fall back to the shared Space pool for mechanical and to letters for classic; Space/Enter/Backspace down fall back to letters for classic and tactile (tactile has real Enter/Backspace). Modifier releases fall back to letters for mechanical, deep, typewriter, classic and tactile.

The former mechanical sources (Keyslam `mx-blue`/Cherry MX Blue, EricsSoundschmiede Freesound 382057; earlier Lumea/grcekh and Cap/AdrianoAnjos sources) are no longer used and their files/entries were removed.
