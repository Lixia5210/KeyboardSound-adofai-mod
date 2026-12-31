#!/usr/bin/env python3
"""Build loud, bounded keyboard banks from CC0 real recordings.

Base material:
* mechanical (builtin:blue): the real Cherry MX Brown down takes from
  Keyslam's full "mx-brown" pack under third_party/keyslam-mx-brown
  (majod, Freesound 400167, CC0). The 24 single-key takes go to letter and
  all 14 wide-key takes go to the shared wide-key pool (space; enter and
  backspace share it when they have no dedicated recordings);
* deep/laptop/typewriter: the 48 kHz mono Opus files under
  third_party/cap-input-sounds, using the real key-down strokes listed in
  samples.json (Cap input-sounds, CC0);
* classic (builtin:classic): 16 real down-stroke WAVs under
  third_party/clatterbox-classic (unicaegames, OpenGameArt, CC0);
* tactile (builtin:tactile): 12 single-key + 1 enter + 1 backspace MP3s under
  third_party/clatterbox-tactile (StavSounds / alpinemesh / yottasounds,
  Freesound, CC0).

Only a modest number of extra takes are generated: for each real base take we
write the unmodified-pitch original, and for about half of the bases (see
VARIANT_TARGETS) one very close +0.25 % varispeed take. This keeps the total
generated variants close to 50 % of the real base recordings while retaining
the actual recorded material for every key type the preset provides.

Space / enter / backspace get a low-shelf EQ boost and 1.5 dB more RMS; all
takes are peak + RMS mastered into a loud, bounded window (peak <= 0.98).

Usage:
    python tools/import_real_samples.py --ffmpeg "C:/path/to/ffmpeg.exe"

Key-up recordings are produced separately by tools/import_release_samples.py.

Result: 16-bit mono 48 kHz down-stroke WAVs under Resources/Sounds/<pack>/ plus
docs/audio_manifest.json. Derived from CC0 1.0 recordings; see
Resources/Sounds/LICENSE.txt and the third_party READMEs.
"""

from __future__ import annotations

import argparse
import hashlib
import json
import math
import subprocess
import wave
from pathlib import Path

import numpy as np


SAMPLE_RATE = 48000
CATEGORIES = ("letter", "space", "enter", "backspace", "modifier")
BIG_KEYS = {"space", "enter", "backspace"}
MAX_SAMPLES_PER_POOL = 128

PRESET_INFO = {
    "mechanical": {
        "preset_id": "builtin:blue",
        "display_name": "樱桃茶轴 · 温润",
        "description": "Cherry MX Brown 音源采样与少量变体：柔和的段落手感、温润的 clack；宽键音源采样统一用于空格/回车/退格。",
        "credit": "majod — Mechanical Keyboard Cherry MX Brown (Freesound 400167); CC0 cuts from Keyslam's mx-brown pack",
    },
    "deep": {
        "preset_id": "builtin:red",
        "display_name": "K10 机械键盘 · 深润",
        "description": "Keychron K10 音源采样与轻微变体：深润的 thock；空格、回车、退格、修饰键加重低频。",
        "credit": "Sadiquecat — Keychron k10 A to + individual keys / Keychron k10 space_bar (Freesound 789628, 789630)",
    },
    "laptop": {
        "preset_id": "builtin:laptop",
        "display_name": "苹果笔记本 · 轻敲",
        "description": "MacBook Pro 2018 音源采样与轻微变体：轻而清晰；空格、回车、退格加重低频。",
        "credit": "khenshom — Computer keyboard typing and keystrokes - Apple MacBook Pro 2018 (Freesound 565645)",
    },
    "typewriter": {
        "preset_id": "builtin:typewriter",
        "display_name": "复古打字机 · 敲击",
        "description": "Nox Sound 复古打字机音源采样与轻微变体：金属敲击感；空格、回车、退格更厚重。",
        "credit": "Nox_Sound — Foley_Object_Typewriter_Keys_&_Return_Mono_NTG4.wav (Freesound 550340)",
    },
    "classic": {
        "preset_id": "builtin:classic",
        "display_name": "经典办公 · 利落",
        "description": "Cherry KC 1000 办公键盘音源采样与少量变体：轻快、干脆；只提供单键音源采样，空格、回车、退格与修饰键回退到字母池。",
        "credit": "unicaegames — Keyboard Soundpack 1 (OpenGameArt, CC0); 16 single-key cuts via Clatterbox 'Classic Office' pack (CC0)",
    },
    "tactile": {
        "preset_id": "builtin:tactile",
        "display_name": "触感键盘 · 厚实",
        "description": "触感机械键盘音源采样与少量变体：单键、回车、退格为真实采样；空格与修饰键回退到字母池。",
        "credit": "StavSounds (Freesound 766628-766635, 766637-766640), alpinemesh (627647, enter), yottasounds (380141, backspace); cuts via Clatterbox 'Tactile' pack (CC0)",
    },
}

# Very loud at 100% master volume, still peak-bounded. Space/enter/backspace get
# +1.5 dB more RMS plus a low-shelf lift so they read as heavier keys.
NOMINAL_PEAK = 0.95
MAX_PEAK = 0.98
VARIATION_DB = 0.6
RMS_FLOOR_DB = -12.5
RMS_CEILING_DB = -10.5
RMS_JITTER_DB = 0.35
BIG_KEY_RMS_BONUS_DB = 1.5

TONE = {
    "mechanical": {"shelf_gain_db": 3.0, "shelf_corner_hz": 200.0},
    "deep": {"shelf_gain_db": 3.0, "shelf_corner_hz": 180.0},
    "laptop": {"shelf_gain_db": 4.5, "shelf_corner_hz": 230.0},
    "typewriter": {"shelf_gain_db": 3.5, "shelf_corner_hz": 200.0},
    "classic": {"shelf_gain_db": 3.0, "shelf_corner_hz": 200.0},
    "tactile": {"shelf_gain_db": 3.0, "shelf_corner_hz": 200.0},
}

# How many generated pitch variants each pool should contain. About half of
# each preset's real base takes get one extra +0.25% take. Keeping the other
# bases exact avoids building a library that is mostly pitch-shifted copies.
VARIANT_SHIFT_PERCENT = 0.25
VARIANT_TARGETS = {
    "mechanical": {"letter": 12, "space": 7, "enter": 0, "backspace": 0, "modifier": 0},
    "deep": {"letter": 3, "space": 1, "enter": 1, "backspace": 1, "modifier": 1},
    "laptop": {"letter": 2, "space": 1, "enter": 1, "backspace": 1, "modifier": 1},
    "typewriter": {"letter": 2, "space": 0, "enter": 1, "backspace": 0, "modifier": 0},
    "classic": {"letter": 8, "space": 0, "enter": 0, "backspace": 0, "modifier": 0},
    "tactile": {"letter": 6, "space": 0, "enter": 1, "backspace": 0, "modifier": 0},
}


def decode_opus(ffmpeg: str, path: Path) -> np.ndarray:
    process = subprocess.run(
        [ffmpeg, "-v", "error", "-i", str(path), "-f", "f32le", "-ac", "1", "-ar", str(SAMPLE_RATE), "-"],
        stdout=subprocess.PIPE,
        stderr=subprocess.PIPE,
        check=False,
    )
    if process.returncode != 0:
        raise RuntimeError(f"ffmpeg failed for {path}: {process.stderr.decode('utf-8', 'replace').strip()}")
    return np.frombuffer(process.stdout, dtype="<f4").astype(np.float64)


def trim_leading_silence(samples: np.ndarray, threshold: float = 0.004, pre_roll_ms: float = 1.0) -> np.ndarray:
    """Trim pre-attack padding from a real take so the key sound starts immediately.

    The Clatterbox single-key files contain up to ~66 ms of pre-attack silence.
    A 1 ms pre-roll keeps the natural attack edge while avoiding perceptible
    input latency; the Cap and Keyslam sources are already tightly trimmed.
    """
    audible = np.flatnonzero(np.abs(samples) > threshold)
    if audible.size == 0:
        return samples
    pre_roll = int(round(pre_roll_ms * SAMPLE_RATE / 1000.0))
    return samples[max(0, int(audible[0]) - pre_roll) :]


KEYS_STRENGTHS = ("soft", "medium", "hard", "slam")


def load_keyslam_board(ffmpeg: str, directory: Path, prefix: str) -> tuple[dict[str, list[tuple[str, np.ndarray]]], dict[str, list[tuple[str, np.ndarray]]]]:
    """Decode a full Keyslam board (FLAC + JSON) into down groups and up takes.

    Keyslam stores all takes of one board in a single lossless FLAC and gives
    seconds/length slices in the JSON. For the down side only the alpha (single
    key) and wide (space/enter/backspace shared) sets are needed. The generic
    up takes are returned separately; callers can use them for release sounds.
    """
    metadata = json.loads((directory / (prefix + ".json")).read_text(encoding="utf-8"))
    pcm = decode_opus(ffmpeg, directory / (prefix + ".flac"))
    rate = int(metadata.get("rate", SAMPLE_RATE))
    if rate != SAMPLE_RATE:
        raise RuntimeError(f"Keyslam {prefix}: expected {SAMPLE_RATE} Hz, got {rate}")

    def takes(specs: list) -> list[tuple[int, np.ndarray]]:
        result: list[tuple[int, np.ndarray]] = []
        for start, length in specs:
            first = int(round(float(start) * SAMPLE_RATE))
            count = int(round(float(length) * SAMPLE_RATE))
            if first < 0 or count < 256 or first + count > len(pcm):
                raise RuntimeError(f"Keyslam {prefix}: invalid slice {(start, length)}")
            result.append((first, pcm[first : first + count]))
        return result

    def down_set(group_name: str) -> list[tuple[str, np.ndarray]]:
        result: list[tuple[str, np.ndarray]] = []
        for strength in KEYS_STRENGTHS:
            for index, (_, samples) in enumerate(takes(metadata["groups"][group_name]["down"][strength]), start=1):
                result.append((f"{group_name}-{strength}-{index}", samples))
        return result

    groups: dict[str, list[tuple[str, np.ndarray]]] = {category: [] for category in CATEGORIES}
    groups["letter"] = down_set("alpha")
    groups["space"] = down_set("space")
    # Keyslam gives space/enter/backspace the same wide-key recordings. The
    # mod shares the space pool for enter/backspace when those pools are empty,
    # so no duplicate wide files are emitted.
    up_takes = metadata["groups"]["alpha"].get("up", [])
    up: dict[str, list[tuple[str, np.ndarray]]] = {category: [] for category in CATEGORIES}
    for index, (_, samples) in enumerate(takes(up_takes), start=1):
        up["letter"].append((f"up-{index:02d}", samples))
    return groups, up


# Release transient split points (ms from the start of the trimmed 250 ms
# OpenGameArt/Clatterbox single-key file). These are the energy minima between
# the press burst and the release burst in the fixed 16-file source set.
CLASSIC_SPLIT_MS = {
    "down-01": 115, "down-02": 90, "down-03": 50, "down-04": 95,
    "down-05": 100, "down-06": 75, "down-07": 55, "down-08": 110,
    "down-09": 135, "down-10": 125, "down-11": 120, "down-12": 110,
    "down-13": 100, "down-14": 70, "down-15": 105, "down-16": 185,
}


def split_classic_press_release(samples: np.ndarray, stem: str) -> tuple[np.ndarray, np.ndarray]:
    if stem not in CLASSIC_SPLIT_MS:
        raise RuntimeError(f"Clatterbox Classic: no split point for {stem}")
    split = int(round(CLASSIC_SPLIT_MS[stem] * SAMPLE_RATE / 1000.0))
    if split < 256 or split >= len(samples) - 256:
        raise RuntimeError(f"Clatterbox Classic: bad press/release split for {stem}")
    return samples[:split], samples[split:]


def load_clatterbox_classic(ffmpeg: str, directory: Path) -> dict[str, list[tuple[str, np.ndarray]]]:
    """Classic Office pack: 16 real single-key WAVs; their press halves only.

    The 250 ms files contain both press and release bursts. The down bank uses
    only the press part; tools/import_release_samples.py uses the release part
    for real key-up recordings.
    """
    paths = sorted(directory.glob("down-*.wav"))
    if len(paths) != 16:
        raise RuntimeError(f"Clatterbox Classic: expected 16 down-*.wav, found {len(paths)}")
    groups: dict[str, list[tuple[str, np.ndarray]]] = {category: [] for category in CATEGORIES}
    for path in paths:
        samples = trim_leading_silence(decode_opus(ffmpeg, path))
        if len(samples) < 256:
            raise RuntimeError(f"Clatterbox Classic source is unexpectedly short: {path}")
        press, _ = split_classic_press_release(samples, path.stem)
        groups["letter"].append((path.stem, press))
    return groups


def load_clatterbox_tactile(ffmpeg: str, directory: Path) -> dict[str, list[tuple[str, np.ndarray]]]:
    """Tactile pack: 12 single-key takes plus one real Enter and one Backspace."""
    single_paths = sorted(directory.glob("down-*.mp3"))
    if len(single_paths) != 12:
        raise RuntimeError(f"Clatterbox Tactile: expected 12 down-*.mp3, found {len(single_paths)}")
    groups: dict[str, list[tuple[str, np.ndarray]]] = {category: [] for category in CATEGORIES}
    for path in single_paths:
        groups["letter"].append((path.stem, trim_leading_silence(decode_opus(ffmpeg, path))))

    for category, file_name in (("enter", "enter-down-01.mp3"), ("backspace", "backspace-down-01.mp3")):
        path = directory / file_name
        if not path.exists():
            raise RuntimeError(f"Clatterbox Tactile: missing {file_name}")
        groups[category].append((path.stem, trim_leading_silence(decode_opus(ffmpeg, path))))
    return groups


def limit_to_rms_floor(data: np.ndarray, ceiling: float, target_rms: float) -> np.ndarray:
    """Look-ahead peak limiter that raises RMS without waveshaping distortion."""
    lookahead = 36  # 0.75 ms at 48 kHz
    release_coefficient = 1.0 - math.exp(-1.0 / (0.018 * SAMPLE_RATE))

    def limit_once(pre_gain: float) -> np.ndarray:
        boosted = data * pre_gain
        required = np.minimum(1.0, ceiling / np.maximum(np.abs(boosted), 1e-12))
        padded = np.pad(required, (lookahead, lookahead), mode="constant", constant_values=1.0)
        smoothed = np.ones_like(required)
        for offset in range(2 * lookahead + 1):
            smoothed = np.minimum(smoothed, padded[offset : offset + len(required)])

        gains = np.empty_like(smoothed)
        gain = 1.0
        for index in range(len(smoothed)):
            target_gain = smoothed[index]
            if target_gain < gain:
                gain = target_gain
            else:
                gain += (1.0 - gain) * release_coefficient
                if gain > target_gain:
                    gain = target_gain
            gains[index] = gain
        return np.clip(boosted * gains, -ceiling, ceiling)

    def rms(values: np.ndarray) -> float:
        return float(np.sqrt(np.mean(values * values)))

    low = 1.0
    high = 1.5
    # Real recordings can have a large crest factor. Allow up to 30 dB of
    # pre-gain into the look-ahead limiter so quiet, high-crest thocks still
    # reach the requested RMS target without increasing their peak ceiling.
    while rms(limit_once(high)) < target_rms and high < 32.0:
        low = high
        high *= 2.0
    for _ in range(16):
        middle = 0.5 * (low + high)
        if rms(limit_once(middle)) < target_rms:
            low = middle
        else:
            high = middle
    result = limit_once(0.5 * (low + high))
    return result if rms(result) >= target_rms * 0.999 else limit_once(high)


def resample_pitch(data: np.ndarray, percent: float) -> np.ndarray:
    """Varispeed pitch variant using Catmull-Rom interpolation; <= 1 % shifts."""
    if abs(percent) < 1e-9:
        return data.copy()
    speed = 1.0 + percent / 100.0
    out_length = max(1, int(round(len(data) / speed)))
    positions = np.arange(out_length, dtype=np.float64) * speed
    base_index = np.floor(positions).astype(np.int64)
    fraction = positions - base_index
    last = len(data) - 1

    def at(offset: np.ndarray) -> np.ndarray:
        return data[np.clip(offset, 0, last)]

    p0 = at(base_index - 1)
    p1 = at(base_index)
    p2 = at(base_index + 1)
    p3 = at(base_index + 2)
    f = fraction
    return 0.5 * (
        2.0 * p1
        + (-p0 + p2) * f
        + (2.0 * p0 - 5.0 * p1 + 4.0 * p2 - p3) * f * f
        + (-p0 + 3.0 * p1 - 3.0 * p2 + p3) * f * f * f
    )


def low_shelf(data: np.ndarray, corner_hz: float, gain_db: float, slope: float = 0.9) -> np.ndarray:
    """RBJ low-shelf biquad, used only for the large-key pools."""
    if abs(gain_db) < 1e-9:
        return data.copy()
    a = 10.0 ** (gain_db / 40.0)
    w0 = 2.0 * math.pi * corner_hz / SAMPLE_RATE
    cos_w0 = math.cos(w0)
    sin_w0 = math.sin(w0)
    alpha = 0.5 * sin_w0 * math.sqrt((a + 1.0 / a) * (1.0 / slope - 1.0) + 2.0)
    sqrt_a = math.sqrt(a)

    b0 = a * ((a + 1.0) - (a - 1.0) * cos_w0 + 2.0 * sqrt_a * alpha)
    b1 = 2.0 * a * ((a - 1.0) - (a + 1.0) * cos_w0)
    b2 = a * ((a + 1.0) - (a - 1.0) * cos_w0 - 2.0 * sqrt_a * alpha)
    a0 = (a + 1.0) + (a - 1.0) * cos_w0 + 2.0 * sqrt_a * alpha
    a1 = -2.0 * ((a - 1.0) + (a + 1.0) * cos_w0)
    a2 = (a + 1.0) + (a - 1.0) * cos_w0 - 2.0 * sqrt_a * alpha
    b0, b1, b2, a1, a2 = b0 / a0, b1 / a0, b2 / a0, a1 / a0, a2 / a0

    output = np.empty_like(data)
    x1 = x2 = y1 = y2 = 0.0
    for index, sample in enumerate(data):
        value = b0 * sample + b1 * x1 + b2 * x2 - a1 * y1 - a2 * y2
        output[index] = value
        x2, x1 = x1, sample
        y2, y1 = y1, value
    return output


def variant_base_indices(base_count: int, target: int) -> set[int]:
    """Spread the requested number of variant bases evenly through the takes.

    Returns zero-based indices. For example 24 bases with target 12 selects
    every other take; target 3 from 7 bases selects indices 1, 3 and 5.
    """
    if target < 0 or target > base_count:
        raise RuntimeError(f"invalid variant target {target} for {base_count} bases")
    if target == 0:
        return set()
    if target == base_count:
        return set(range(base_count))
    indices = {min(base_count - 1, int((k + 0.5) * base_count / target)) for k in range(target)}
    if len(indices) != target:
        raise RuntimeError(f"variant selection collision for {base_count} bases and target {target}")
    return indices


def master_take(
    stroke: np.ndarray,
    seed: str,
    pitch_percent: float,
    is_big_key: bool,
    tone: dict,
) -> tuple[np.ndarray, float]:
    data = resample_pitch(stroke, pitch_percent)
    data -= float(np.mean(data))
    shelf_db = tone["shelf_gain_db"] if is_big_key else 0.0
    if is_big_key:
        data = low_shelf(data, tone["shelf_corner_hz"], shelf_db)
        data -= float(np.mean(data))

    n = len(data)
    fade_in = min(n // 8, int(round(0.0005 * SAMPLE_RATE)))
    fade_out = min(n // 3, int(round(0.006 * SAMPLE_RATE if not is_big_key else 0.010 * SAMPLE_RATE)))
    if fade_in > 0:
        data[:fade_in] *= np.sin(np.linspace(0.0, math.pi / 2.0, fade_in, dtype=np.float64)) ** 2
    if fade_out > 0:
        data[-fade_out:] *= np.cos(np.linspace(0.0, math.pi / 2.0, fade_out, dtype=np.float64)) ** 2
    data[0] = 0.0
    data[-1] = 0.0

    peak = float(np.max(np.abs(data)))
    if peak <= 1e-7:
        raise ValueError("Selected stroke is silent after pitch/EQ processing")
    digest = hashlib.sha256(seed.encode("utf-8")).digest()
    unit = int.from_bytes(digest[:4], "little") / 0xFFFFFFFF
    variation_db = (unit * 2.0 - 1.0) * VARIATION_DB
    target = min(MAX_PEAK, NOMINAL_PEAK * (10.0 ** (variation_db / 20.0)))
    data *= target / peak

    rms_digest = hashlib.sha256((seed + ":rms").encode("utf-8")).digest()
    rms_unit = int.from_bytes(rms_digest[:4], "little") / 0xFFFFFFFF
    rms_jitter_db = (rms_unit * 2.0 - 1.0) * RMS_JITTER_DB
    bonus = BIG_KEY_RMS_BONUS_DB if is_big_key else 0.0
    floor = 10.0 ** ((RMS_FLOOR_DB + bonus + rms_jitter_db) / 20.0)
    ceiling_rms = 10.0 ** ((RMS_CEILING_DB + bonus + rms_jitter_db) / 20.0)
    current_rms = float(np.sqrt(np.mean(data * data)))
    if current_rms > ceiling_rms:
        data *= ceiling_rms / current_rms
    elif current_rms < floor:
        data = limit_to_rms_floor(data, MAX_PEAK, floor)

    # Remove any residual DC introduced by the limiter/EQ, then re-zero the
    # boundary samples so decoding cannot create a start/end step.
    data -= float(np.mean(data))
    edge_in = min(n // 8, int(round(0.00025 * SAMPLE_RATE)))
    edge_out = min(n // 8, int(round(0.00025 * SAMPLE_RATE)))
    if edge_in > 0:
        data[:edge_in] *= np.sin(np.linspace(0.0, math.pi / 2.0, edge_in, dtype=np.float64)) ** 2
    if edge_out > 0:
        data[-edge_out:] *= np.cos(np.linspace(0.0, math.pi / 2.0, edge_out, dtype=np.float64)) ** 2
    data[0] = 0.0
    data[-1] = 0.0
    quantised = np.rint(np.clip(data, -MAX_PEAK, MAX_PEAK) * 32767.0).astype(np.int32)
    quantised = np.clip(quantised, -round(MAX_PEAK * 32767), round(MAX_PEAK * 32767)).astype(np.int16)
    return quantised, shelf_db


def rms_dbfs(samples: np.ndarray) -> float:
    values = samples.astype(np.float64) / 32768.0
    return 20.0 * math.log10(max(float(np.sqrt(np.mean(values * values))), 1e-12))


def write_pcm16(path: Path, samples: np.ndarray) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    with wave.open(str(path), "wb") as output:
        output.setnchannels(1)
        output.setsampwidth(2)
        output.setframerate(SAMPLE_RATE)
        output.writeframes(samples.astype("<i2").tobytes())


def main() -> None:
    here = Path(__file__).resolve().parent
    project_root = here.parent
    source_root = project_root / "third_party" / "cap-input-sounds"
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--ffmpeg", default="ffmpeg", help="ffmpeg executable (must decode Opus)")
    parser.add_argument("--out", type=Path, default=project_root / "Resources" / "Sounds")
    parser.add_argument("--manifest", type=Path, default=project_root / "docs" / "audio_manifest.json")
    args = parser.parse_args()

    metadata = json.loads((source_root / "samples.json").read_text(encoding="utf-8"))
    manifest = {
        "generated_by": "tools/import_real_samples.py",
        "source_repository": metadata["source_repository"],
        "source_commit": metadata["source_commit"],
        "source_audio_license": "CC0-1.0",
        "additional_sources": [
            {
                "pack": "mechanical",
                "name": "Keyslam full pack - mx-brown (Cherry MX Brown)",
                "repository": "https://keyslam.com/sounds/mx-brown/",
                "path": "sounds/mx-brown.flac + .json",
                "license": "Recordings: CC0-1.0 (majod, Freesound 400167); Keyslam slices/strength bands",
                "recording": "majod - Mechanical Keyboard Cherry MX Brown (Freesound 400167)",
            },
            {
                "pack": "classic",
                "name": "Clatterbox built-in pack - classic (Classic Office)",
                "repository": "https://github.com/zordhalo/clatterbox",
                "path": "src-tauri/resources/packs/classic",
                "license": "Pack audio: CC0-1.0; original recordings by unicaegames (OpenGameArt, CC0)",
                "recording": "unicaegames - Keyboard Soundpack 1 (Cherry KC 1000)",
            },
            {
                "pack": "tactile",
                "name": "Clatterbox built-in pack - tactile",
                "repository": "https://github.com/zordhalo/clatterbox",
                "path": "src-tauri/resources/packs/tactile",
                "license": "Pack audio: CC0-1.0; Freesound recordings by StavSounds, alpinemesh, yottasounds",
                "recording": "StavSounds 766628-766635, 766637-766640; alpinemesh 627647 (enter); yottasounds 380141 (backspace)",
            },
        ],
        "sample_rate": SAMPLE_RATE,
        "channels": 1,
        "bits_per_sample": 16,
        "expansion": {
            "method": "real key-down strokes; every base is written as an unshifted original, and the bases selected by variant_targets get one extra +0.25% Catmull-Rom varispeed take. No electronic synthesis. Mechanical (MX Brown) uses all 24 alpha takes and all 14 wide takes, with the wide files shared by space/enter/backspace via the mod's big-key fallback; modifier falls back to letter. Key-up recordings are produced by tools/import_release_samples.py.",
            "max_samples_per_pool": MAX_SAMPLES_PER_POOL,
            "large_key_pools": sorted(BIG_KEYS),
            "large_key_processing": "RBJ low-shelf EQ plus +1.5 dB RMS target",
            "tone_by_pack": TONE,
            "variant_shift_percent": VARIANT_SHIFT_PERCENT,
            "variant_targets": VARIANT_TARGETS,
            "expected_counts": {
                "mechanical": {"letter": 36, "space": 21, "enter": 0, "backspace": 0, "modifier": 0},
                "deep": {"letter": 10, "space": 3, "enter": 3, "backspace": 3, "modifier": 3},
                "laptop": {"letter": 7, "space": 3, "enter": 3, "backspace": 3, "modifier": 2},
                "typewriter": {"letter": 6, "space": 1, "enter": 2, "backspace": 1, "modifier": 0},
                "classic": {"letter": 24, "space": 0, "enter": 0, "backspace": 0, "modifier": 0},
                "tactile": {"letter": 18, "space": 0, "enter": 2, "backspace": 1, "modifier": 0},
            },
        },
        "leveling": {
            "nominal_peak": NOMINAL_PEAK,
            "variation_db": VARIATION_DB,
            "maximum_peak": MAX_PEAK,
            "rms_window_dbfs": [RMS_FLOOR_DB, RMS_CEILING_DB],
            "rms_jitter_db": RMS_JITTER_DB,
            "big_key_rms_bonus_db": BIG_KEY_RMS_BONUS_DB,
            "approach": "peak + loud RMS window; look-ahead peak limiter on quiet strokes; stronger low-end for large keys",
        },
        "packs": [],
    }

    all_hashes: set[str] = set()
    keyslam_root = project_root / "third_party" / "keyslam-mx-brown"
    classic_root = project_root / "third_party" / "clatterbox-classic"
    tactile_root = project_root / "third_party" / "clatterbox-tactile"
    expected_counts = manifest["expansion"]["expected_counts"]
    for pack_name, info in PRESET_INFO.items():
        tone = TONE[pack_name]

        if pack_name == "mechanical":
            groups, _up = load_keyslam_board(args.ffmpeg, keyslam_root, "mx-brown")
            source_file = "third_party/keyslam-mx-brown/mx-brown.flac"
            source_kind = "keyslam/mx-brown"
        elif pack_name == "classic":
            groups = load_clatterbox_classic(args.ffmpeg, classic_root)
            source_file = "third_party/clatterbox-classic"
            source_kind = "clatterbox/packs/classic"
        elif pack_name == "tactile":
            groups = load_clatterbox_tactile(args.ffmpeg, tactile_root)
            source_file = "third_party/clatterbox-tactile"
            source_kind = "clatterbox/packs/tactile"
        else:
            pack = metadata["packs"][pack_name]
            pcm = decode_opus(args.ffmpeg, source_root / pack["file"])
            if len(pcm) != pack["frames"]:
                raise RuntimeError(f"{pack_name}: decoded {len(pcm)} frames, expected {pack['frames']}")
            groups = {}
            for category in CATEGORIES:
                segments = []
                for stroke_index, stroke in enumerate(pack["groups"][category], start=1):
                    start, length = stroke[0], stroke[1]
                    if start + length > len(pcm):
                        raise RuntimeError(f"{pack_name}/{category}: truncated stroke")
                    segments.append((f"{category}-{stroke_index:02d}", pcm[start : start + length]))
                groups[category] = segments
            source_file = pack["file"]
            source_kind = "cap-input-sounds"

        pack_dir = args.out / pack_name
        for category in CATEGORIES:
            for stale in list(pack_dir.glob(f"{category}-*.wav")):
                stale.unlink()

        pack_manifest = {
            "pack": pack_name,
            "preset_id": info["preset_id"],
            "display_name": info["display_name"],
            "description": info["description"],
            "credit": info["credit"],
            "source_file": source_file,
            "source_kind": source_kind,
            "base_recording_count": sum(len(groups[category]) for category in CATEGORIES),
            "generated_variant_count": sum(VARIANT_TARGETS[pack_name].values()),
            "categories": {},
            "total_samples": 0,
        }

        for category in CATEGORIES:
            strokes = groups[category]
            is_big_key = category in BIG_KEYS
            variant_target = VARIANT_TARGETS[pack_name][category]
            variant_indices = variant_base_indices(len(strokes), variant_target)
            category_manifest = []
            output_index = 0

            for base_index, (base_label, segment) in enumerate(strokes, start=1):
                shifts = [0.0]
                if (base_index - 1) in variant_indices:
                    shifts.append(VARIANT_SHIFT_PERCENT)
                for variant_index, pitch_shift in enumerate(shifts):
                    if output_index >= MAX_SAMPLES_PER_POOL:
                        break
                    seed = f"{pack_name}:{category}:{base_index}:{variant_index}:{pitch_shift}"
                    samples, shelf_db = master_take(segment, seed, pitch_shift, is_big_key, tone)
                    output_index += 1
                    file_name = f"{category}-{output_index:02d}.wav"
                    path = pack_dir / file_name
                    write_pcm16(path, samples)
                    digest = hashlib.sha256(path.read_bytes()).hexdigest()
                    if digest in all_hashes:
                        raise RuntimeError(f"Duplicate sample detected: {path}")
                    all_hashes.add(digest)
                    float_samples = samples.astype(np.float64) / 32768.0
                    peak = float(np.max(np.abs(float_samples)))
                    category_manifest.append(
                        {
                            "file": file_name,
                            "frames": int(len(samples)),
                            "duration_ms": round(len(samples) * 1000.0 / SAMPLE_RATE, 2),
                            "peak_linear": round(peak, 6),
                            "peak_dbfs": round(20.0 * math.log10(max(peak, 1e-12)), 3),
                            "rms_dbfs": round(rms_dbfs(samples), 3),
                            "base_stroke": base_label,
                            "pitch_shift_percent": pitch_shift,
                            "low_shelf_db": shelf_db,
                            "sha256": digest,
                        }
                    )
                    pack_manifest["total_samples"] += 1

            pack_manifest["categories"][category] = {
                "count": len(category_manifest),
                "files": category_manifest,
            }
            if category_manifest:
                durations = [item["duration_ms"] for item in category_manifest]
                rms_values = [item["rms_dbfs"] for item in category_manifest]
                print(
                    f"{pack_name:10s} {category:9s} {len(category_manifest):2d} samples, "
                    f"{min(durations):5.1f}-{max(durations):5.1f} ms, RMS {min(rms_values):.1f}..{max(rms_values):.1f} dBFS"
                )

        actual_counts = {category: pack_manifest["categories"][category]["count"] for category in CATEGORIES}
        if actual_counts != expected_counts[pack_name]:
            raise RuntimeError(
                f"{pack_name}: sample counts {actual_counts} do not match expected {expected_counts[pack_name]}"
            )
        if pack_manifest["total_samples"] == 0:
            raise RuntimeError(f"{pack_name}: no samples were produced")
        manifest["packs"].append(pack_manifest)
        print(f"{pack_name:10s} total {pack_manifest['total_samples']} samples -> {pack_dir}")

    args.manifest.parent.mkdir(parents=True, exist_ok=True)
    args.manifest.write_text(json.dumps(manifest, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    print(f"Manifest written to {args.manifest}")


if __name__ == "__main__":
    main()
