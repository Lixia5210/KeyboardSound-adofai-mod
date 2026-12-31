# Keyslam `mx-brown` full pack (CC0 source samples)

Unmodified source files used to build the **樱桃茶轴 · 温润** (`builtin:blue`, `Resources/Sounds/mechanical`) bank:

- `mx-brown.flac` — 48 kHz mono FLAC, 42 characterisation takes from one Cherry MX Brown board.
- `mx-brown.json` — Keyslam's metadata: source/credit, take rate, release flag and stroke ranges.

Retrieved from <https://keyslam.com/sounds/mx-brown.flac> and <https://keyslam.com/sounds/mx-brown.json>. The metadata names the original source sample:

| Field | Value |
|---|---|
| Source author | majod |
| Source sample | Mechanical Keyboard Cherry MX Brown |
| Source | <https://freesound.org/s/400167/> |
| License | CC0 1.0 (public domain dedication) |
| Slicing / strength bands | Keyslam (`mx-brown` pack, `rate` 48000) |

Metadata groups: `alpha` (24 down takes), `space` (14 down takes), `enter`/`backspace` metadata aliases over the same wide takes, `modifier` (24), and four generic `up` takes (26.8–121.5 ms). Down takes are grouped by `soft`/`medium`/`hard`/`slam` in the JSON; KeyboardSound uses **all** 24 `alpha` takes and **all** 14 `space` (wide) takes without splitting by strength.

KeyboardSound uses:

- 24 alpha down takes → letter pool (12 of them also get one +0.25% variant);
- 14 wide down takes → shared wide-key pool (space, and enter/backspace when no dedicated takes exist; 7 also get one +0.25% variant);
- 4 generic up takes → letter release pool; the single longest generic up take is pitch/low-shelf adapted once each for the space/enter/backspace release pools.

The sampled sweep of each take is captured by `tools/import_real_samples.py` and `tools/import_release_samples.py`. Down and release files are re-mastered as described in `Resources/Sounds/LICENSE.txt`. No Keyslam application code is redistributed; only the CC0 audio and JSON metadata are kept. The source author and Keyslam do not endorse this mod.
