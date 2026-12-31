KeyboardSound built-in sound assets
===================================

The WAV files under mechanical/, deep/, laptop/, typewriter/, classic/ and
tactile/ (including each bank's release/ subfolder) are edited excerpts of
real keyboard/typewriter source samples distributed as CC0 1.0 (public domain
dedication). No oscillator or noise-synth material is used. Real
key-up (release) source samples; where a board never sampled a key-type-specific
release, an adapted approximation is derived from that board's generic release
and is marked in docs/release_manifest.json.

mechanical/ (preset builtin:blue, "樱桃茶轴 · 温润") uses the full Keyslam
"mx-brown" pack (CC0 1.0):

    https://keyslam.com/sounds/mx-brown/
    Original source sample: majod - "Mechanical Keyboard Cherry MX Brown",
    Freesound 400167, CC0 1.0
    https://freesound.org/s/400167/
    Keyslam sliced the single 48 kHz FLAC into characterisation takes and
    grouped them by strength.

    Down: 24 alpha takes -> letter pool; 14 wide takes -> the shared wide-key
    pool (Space uses it; Enter/Backspace fall back to it because this pack has
    no separate takes for them). All 14 wide takes are used regardless of the
    soft/medium/hard/slam labels. Modifier falls back to letter.
    Up: the 4 generic Keyslam up takes -> letter release pool. Space/Enter/
    Backspace releases are each one adaptation of the longest generic up take
    (pitch/low-shelf, see below); they are approximations, not source samples of
    those physical keys.

deep/ (preset builtin:red, "K10 机械键盘 · 深润") uses Cap's K10 down strokes:
    Sadiquecat - "Keychron k10 A to + individual keys" (Freesound 789628) and
    "Keychron k10 space_bar" (Freesound 789630), CC0 1.0, via the Cap project's
    input-sounds bundle (commit 1b89588d682b88610aa8cc0055f41ca6ce0f2f41).
    Cap's K10 excerpt contains no key-up segments. The release pool therefore
    uses the six generic up takes from Keyslam's "keychron" full pack,
    captured by uncouthtangents - "Keyboard Typing 80 WPM" (Freesound 721247,
    CC0 1.0), on a different Keychron board/session. This is disclosed as an
    approximation. Space/Enter/Backspace releases are adapted from the longest
    generic up take as above.

laptop/ (preset builtin:laptop, "苹果笔记本 · 轻敲") and typewriter/
(preset builtin:typewriter, "复古打字机 · 敲击") use Cap's real down and real
release strokes:
    laptop      khenshom - "Computer keyboard typing and keystrokes -
                Apple MacBook Pro 2018", Freesound 565645, CC0 1.0
    typewriter  Nox_Sound - "Foley_Object_Typewriter_Keys_&_Return_Mono_NTG4.wav",
                Freesound 550340, CC0 1.0
    Cap's editor assets split these source samples into key-down and key-up
    strokes. KeyboardSound uses Cap's offsets (samples.json for down;
    third_party/cap-input-sounds/releases.json for up), keeping the real
    per-key-type releases that Cap supplies.

classic/ (preset builtin:classic, "经典办公 · 利落") uses 16 single-key WAVs
from Clatterbox's "classic" pack:

    https://github.com/zordhalo/clatterbox
    src-tauri/resources/packs/classic/
    Original: unicaegames - "Keyboard Soundpack 1 - Typing and Single
    Keystrokes" (OpenGameArt, CC0 1.0)
    https://opengameart.org/content/keyboard-soundpack-1-typing-and-single-keystrokes
    Source notes name a Cherry KC 1000 captured with a Shure SM7B and
    post-processed with iZotope Neutron 2. Each 250 ms WAV contains a press
    burst and a release burst; the classic import splits each file at the measured valley
    between the two bursts. Press halves feed the letter down pool; release
    halves feed the letter release pool. The pack has no wide-key source samples,
    so those keys use the letter fallback (down and release), except that
    Space/Enter/Backspace releases are adapted from the longest real release
    half as below. The 16 single-key source samples are generic, not a source sample
    of all those physical keys.

tactile/ (preset builtin:tactile, "触感键盘 · 厚实") uses 12 single-key MP3s,
one Enter MP3 and one Backspace MP3 from Clatterbox's "tactile" pack (all CC0):

    https://github.com/zordhalo/clatterbox
    src-tauri/resources/packs/tactile/
    StavSounds: Freesound 766628-766635 and 766637-766640
    Enter: alpinemesh, Freesound 627647
    Backspace: yottasounds, Freesound 380141
    Release: Foxfire- , Freesound 570755 (Clatterbox up-01.mp3)
    The source pack is a mixed set of boards/mics and has no real Space or
    modifier press/release source samples; those keys use the letter down/release
    fallback, except that Space/Enter/Backspace releases are adapted from the
    single generic real release as below.

Wide-key release approximations: for mechanical/deep/classic/tactile, Space,
Enter and Backspace releases each come from one real generic release take
(the longest available), with a tiny pitch and low-shelf change for audible
weight difference:
    Space      -1.0 % pitch, +2.5 dB low shelf @ 190 Hz
    Enter      -0.6 % pitch, +1.5 dB low shelf @ 200 Hz
    Backspace  -1.5 % pitch, +3.0 dB low shelf @ 180 Hz
These are approximations; they are not separate source samples of each wide key.
Laptop and typewriter use their real Cap releases for these key types.

Down import mastering (pre-final): each real base source sample is written once at its original
pitch, plus ONE +0.25 % varispeed variant for a subset of bases, with a
low-shelf EQ lift (+3.0 to +4.5 dB; 180-230 Hz) and +1.5 dB RMS target for
Space/Enter/Backspace where those pools have real samples. Takes are
DC-filtered, faded, peak/RMS mastered with a look-ahead limiter (no electronic
synthesis, no waveshaping distortion), de-DC'ed again, edge-faded, and encoded
as 48 kHz / 16-bit / mono PCM WAV with peaks at or below 0.98. Pre-attack
silence in the Clatterbox takes was trimmed (with a 1 ms pre-roll). Classic's
press/release split precedes this processing.

Release import mastering (pre-final): the real release strokes above are DC-filtered, given the
same wide-key EQ treatment only for the adapted wide approximations listed
above, faded (0.5 ms in / up to 6 ms out), and peak/RMS mastered with a
nominal peak of 0.90 (±0.4 dB, ceiling 0.98), an RMS window of about -19.5 to
-15.5 dBFS with +1.5 dB allowance for wide keys, then de-DC'ed, edge-faded and
encoded as 48 kHz / 16-bit / mono PCM WAV.

Final loudness pass: after the import-stage processing above, all 210 shipped
WAVs are processed once by tools/normalize_sample_loudness.py: DC removal,
BS.1770 K-weighted (ungated full-clip mean square) normalization to -12.0 LUFS,
peak ceiling 0.98, a look-ahead peak limiter only where a quiet file needs a
boost, and 0.5 ms edge fades. The import-stage RMS/peak windows and the
wide-key RMS allowance above therefore do not describe the final relative
loudness of the delivered files; all delivered files are equal in K-weighted
loudness, not in peak or plain RMS. Re-running the final tool on already
mastered files is not recommended because the edge fades would accumulate.

Counts (unchanged since beta.7; final 1.0.0 files total 210)
-----------------------------------------------
Down WAVs: 152 = 102 real base source samples + 50 +0.25 % variants
    mechanical 38 bases (24 letter + 14 wide) + 19 variants = 57
    deep       15 bases + 7 variants = 22
    laptop     12 bases + 6 variants = 18
    typewriter  7 bases + 3 variants = 10
    classic    16 bases + 8 variants = 24
    tactile    14 bases + 7 variants = 21
Release WAVs: 58 = 46 real release takes + 12 adapted wide approximations
    mechanical  4 real + 3 adapted = 7
    deep        6 real (different Keychron board, approximation) + 3 adapted = 9
    laptop     12 real = 12
    typewriter  7 real = 7
    classic    16 real + 3 adapted = 19
    tactile     1 real + 3 adapted = 4
Total: 152 down + 58 release = 210 WAVs. All are mono 48 kHz 16-bit PCM.

No attribution is required by CC0. Credits are retained here and in CREDITS.md
for provenance. The original authors do not endorse this mod.
