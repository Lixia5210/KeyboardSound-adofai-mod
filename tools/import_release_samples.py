#!/usr/bin/env python3
"""Build key-up (release) banks from real CC0 release recordings.

Down-stroke banks are produced by tools/import_real_samples.py. This script
adds Resources/Sounds/<pack>/release/<category>-NN.wav files, consumed by the
mod only when a physical key is released.

Sources:
* mechanical: Keyslam mx-brown full pack (real MX Brown up takes);
* deep (K10): Keyslam keychron full pack up takes, used as a close Keychron
  approximation because the Cap K10 excerpt has no release recordings;
* laptop/typewriter: real release slices from the Cap input-sounds packs;
* classic: the release half of the 16 single-key OpenGameArt/Clatterbox files;
* tactile: the one real release take from Clatterbox's tactile pack.

Where a board provides only generic (not type-specific) release takes, one
category-adapted take is derived for space/enter/backspace by a small pitch and
low-shelf change. This is disclosed in the manifest and credits.
"""

from __future__ import annotations

import argparse
import hashlib
import json
import math
import wave
from pathlib import Path

import numpy as np

from import_real_samples import (
    CLASSIC_SPLIT_MS,
    SAMPLE_RATE,
    CATEGORIES,
    BIG_KEYS,
    decode_opus,
    limit_to_rms_floor,
    low_shelf,
    resample_pitch,
    rms_dbfs,
    trim_leading_silence,
    write_pcm16,
)


UP_NOMINAL_PEAK = 0.90
UP_MAX_PEAK = 0.98
UP_VARIATION_DB = 0.4
UP_RMS_FLOOR_DB = -19.5
UP_RMS_CEILING_DB = -15.5
UP_RMS_JITTER_DB = 0.3
UP_BIG_KEY_RMS_BONUS_DB = 1.5
UP_SAMPLE_RATE = SAMPLE_RATE

# Category adaptations for boards that only provide a generic release take.
# (pitch shift %, low-shelf dB @ shelf corner)
WIDE_UP_ADAPT = {
    "space": (-1.0, 2.5, 190.0),
    "enter": (-0.6, 1.5, 200.0),
    "backspace": (-1.5, 3.0, 180.0),
}

EXPECTED_RELEASE_COUNTS = {
    "mechanical": {"letter": 4, "space": 1, "enter": 1, "backspace": 1, "modifier": 0},
    "deep": {"letter": 6, "space": 1, "enter": 1, "backspace": 1, "modifier": 0},
    "laptop": {"letter": 5, "space": 2, "enter": 2, "backspace": 2, "modifier": 1},
    "typewriter": {"letter": 4, "space": 1, "enter": 1, "backspace": 1, "modifier": 0},
    "classic": {"letter": 16, "space": 1, "enter": 1, "backspace": 1, "modifier": 0},
    "tactile": {"letter": 1, "space": 1, "enter": 1, "backspace": 1, "modifier": 0},
}


def master_release_take(
    stroke: np.ndarray,
    seed: str,
    pitch_percent: float,
    shelf_db: float,
    shelf_corner_hz: float,
    is_big_key: bool,
) -> tuple[np.ndarray, float]:
    data = resample_pitch(stroke, pitch_percent)
    data -= float(np.mean(data))
    if abs(shelf_db) > 1e-9:
        data = low_shelf(data, shelf_corner_hz, shelf_db)
        data -= float(np.mean(data))

    n = len(data)
    fade_in = min(n // 8, int(round(0.0005 * UP_SAMPLE_RATE)))
    fade_out = min(n // 3, int(round(0.006 * UP_SAMPLE_RATE)))
    if fade_in > 0:
        data[:fade_in] *= np.sin(np.linspace(0.0, math.pi / 2.0, fade_in, dtype=np.float64)) ** 2
    if fade_out > 0:
        data[-fade_out:] *= np.cos(np.linspace(0.0, math.pi / 2.0, fade_out, dtype=np.float64)) ** 2
    data[0] = 0.0
    data[-1] = 0.0

    peak = float(np.max(np.abs(data)))
    if peak <= 1e-7:
        raise ValueError(f"Release take is silent after processing: {seed}")
    digest = hashlib.sha256(seed.encode("utf-8")).digest()
    unit = int.from_bytes(digest[:4], "little") / 0xFFFFFFFF
    variation_db = (unit * 2.0 - 1.0) * UP_VARIATION_DB
    target_peak = min(UP_MAX_PEAK, UP_NOMINAL_PEAK * (10.0 ** (variation_db / 20.0)))
    data *= target_peak / peak

    rms_digest = hashlib.sha256((seed + ":rms").encode("utf-8")).digest()
    rms_unit = int.from_bytes(rms_digest[:4], "little") / 0xFFFFFFFF
    rms_jitter = (rms_unit * 2.0 - 1.0) * UP_RMS_JITTER_DB
    bonus = UP_BIG_KEY_RMS_BONUS_DB if is_big_key else 0.0
    floor = 10.0 ** ((UP_RMS_FLOOR_DB + bonus + rms_jitter) / 20.0)
    ceiling = 10.0 ** ((UP_RMS_CEILING_DB + bonus + rms_jitter) / 20.0)
    current_rms = float(np.sqrt(np.mean(data * data)))
    if current_rms > ceiling:
        data *= ceiling / current_rms
    elif current_rms < floor:
        data = limit_to_rms_floor(data, UP_MAX_PEAK, floor)

    data -= float(np.mean(data))
    edge = min(n // 8, int(round(0.00025 * UP_SAMPLE_RATE)))
    if edge > 0:
        data[:edge] *= np.sin(np.linspace(0.0, math.pi / 2.0, edge, dtype=np.float64)) ** 2
        data[-edge:] *= np.cos(np.linspace(0.0, math.pi / 2.0, edge, dtype=np.float64)) ** 2
    data[0] = 0.0
    data[-1] = 0.0
    quantised = np.rint(np.clip(data, -UP_MAX_PEAK, UP_MAX_PEAK) * 32767.0).astype(np.int32)
    quantised = np.clip(quantised, -round(UP_MAX_PEAK * 32767), round(UP_MAX_PEAK * 32767)).astype(np.int16)
    return quantised, shelf_db


def load_keyslam_up(ffmpeg: str, directory: Path, prefix: str) -> list[tuple[str, np.ndarray]]:
    metadata = json.loads((directory / (prefix + ".json")).read_text(encoding="utf-8"))
    pcm = decode_opus(ffmpeg, directory / (prefix + ".flac"))
    if int(metadata.get("rate", SAMPLE_RATE)) != SAMPLE_RATE:
        raise RuntimeError(f"Keyslam {prefix}: unexpected sample rate")
    result: list[tuple[str, np.ndarray]] = []
    for index, (start, length) in enumerate(metadata["groups"]["alpha"].get("up", []), start=1):
        first = int(round(float(start) * SAMPLE_RATE))
        count = int(round(float(length) * SAMPLE_RATE))
        if first < 0 or count < 128 or first + count > len(pcm):
            raise RuntimeError(f"Keyslam {prefix}: invalid up slice {(start, length)}")
        result.append((f"up-{index:02d}", pcm[first : first + count]))
    return result


def load_cap_up(ffmpeg: str, source_root: Path, releases: dict, pack_name: str) -> dict[str, list[tuple[str, np.ndarray]]]:
    metadata = json.loads((source_root / "samples.json").read_text(encoding="utf-8"))
    pack = metadata["packs"][pack_name]
    pcm = decode_opus(ffmpeg, source_root / pack["file"])
    if len(pcm) != pack["frames"]:
        raise RuntimeError(f"{pack_name}: decoded {len(pcm)} frames, expected {pack['frames']}")
    groups: dict[str, list[tuple[str, np.ndarray]]] = {category: [] for category in CATEGORIES}
    for category in CATEGORIES:
        for index, (start, length) in enumerate(releases.get(pack_name, {}).get(category, []), start=1):
            if start + length > len(pcm):
                raise RuntimeError(f"{pack_name}/{category}: truncated release stroke")
            groups[category].append((f"up-{category}-{index:02d}", pcm[start : start + length]))
    return groups


def load_classic_up(ffmpeg: str, directory: Path) -> dict[str, list[tuple[str, np.ndarray]]]:
    groups: dict[str, list[tuple[str, np.ndarray]]] = {category: [] for category in CATEGORIES}
    paths = sorted(directory.glob("down-*.wav"))
    if len(paths) != 16:
        raise RuntimeError(f"Clatterbox Classic: expected 16 down-*.wav, found {len(paths)}")
    for path in paths:
        trimmed = trim_leading_silence(decode_opus(ffmpeg, path))
        split_ms = CLASSIC_SPLIT_MS.get(path.stem)
        if split_ms is None:
            raise RuntimeError(f"Clatterbox Classic: no release split for {path.stem}")
        split = int(round(split_ms * SAMPLE_RATE / 1000.0))
        groups["letter"].append((f"up-{path.stem}", trimmed[split:]))
    return groups


def load_tactile_up(ffmpeg: str, directory: Path) -> dict[str, list[tuple[str, np.ndarray]]]:
    path = directory / "up-01.mp3"
    if not path.exists():
        raise RuntimeError("Clatterbox Tactile: missing up-01.mp3")
    groups: dict[str, list[tuple[str, np.ndarray]]] = {category: [] for category in CATEGORIES}
    groups["letter"].append(("up-01", trim_leading_silence(decode_opus(ffmpeg, path))))
    return groups


def add_derived_wide_up(groups: dict[str, list[tuple[str, np.ndarray]]]) -> None:
    """Add one category-adapted up take for big keys from the board's own up set."""
    letter = groups.get("letter", [])
    if not letter:
        raise RuntimeError("cannot derive wide up takes without a generic up take")
    base_label, base_samples = max(letter, key=lambda item: len(item[1]))
    for category in ("space", "enter", "backspace"):
        if groups[category]:
            continue
        pitch, shelf, corner = WIDE_UP_ADAPT[category]
        # Mark the adaptation in the label; the actual pitch/EQ is applied later.
        groups[category].append((f"adapted-{category}-from-{base_label}", base_samples))


def main() -> None:
    here = Path(__file__).resolve().parent
    project_root = here.parent
    third_party = project_root / "third_party"
    cap_root = third_party / "cap-input-sounds"
    releases = json.loads((cap_root / "releases.json").read_text(encoding="utf-8"))
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--ffmpeg", default="ffmpeg")
    parser.add_argument("--out", type=Path, default=project_root / "Resources" / "Sounds")
    parser.add_argument("--manifest", type=Path, default=project_root / "docs" / "release_manifest.json")
    args = parser.parse_args()

    packed_sources: dict[str, dict] = {}
    up_groups: dict[str, dict[str, list[tuple[str, np.ndarray]]]] = {}

    # mechanical: real MX Brown release takes; no per-category release data.
    groups = {category: [] for category in CATEGORIES}
    groups["letter"] = load_keyslam_up(args.ffmpeg, third_party / "keyslam-mx-brown", "mx-brown")
    add_derived_wide_up(groups)
    up_groups["mechanical"] = groups
    packed_sources["mechanical"] = {
        "type": "real_same_board_generic",
        "source": "Keyslam mx-brown up takes (real release recordings from the same Cherry MX Brown board)",
        "recording": "majod - Mechanical Keyboard Cherry MX Brown (Freesound 400167)",
    }

    # deep: Cap K10 has no release recordings; use the real release takes from
    # Keyslam's Keychron pack (same brand, different recording) as approximation.
    groups = {category: [] for category in CATEGORIES}
    groups["letter"] = load_keyslam_up(args.ffmpeg, third_party / "keyslam-keychron", "keychron")
    add_derived_wide_up(groups)
    up_groups["deep"] = groups
    packed_sources["deep"] = {
        "type": "approximation_other_keyslam_keychron",
        "source": "Keyslam keychron up takes; the Keychron K10 source excerpt has no release recordings",
        "recording": "uncouthtangents - Keyboard Typing 80 WPM (Freesound 721247)",
    }

    # laptop/typewriter: real, per-category release takes from Cap's recordings.
    up_groups["laptop"] = load_cap_up(args.ffmpeg, cap_root, releases, "laptop")
    packed_sources["laptop"] = {
        "type": "real_same_recording_per_category",
        "source": "Cap input-sounds release slices (same khenshom MacBook Pro recording)",
    }
    up_groups["typewriter"] = load_cap_up(args.ffmpeg, cap_root, releases, "typewriter")
    packed_sources["typewriter"] = {
        "type": "real_same_recording_per_category",
        "source": "Cap input-sounds release slices (same Nox_Sound typewriter recording)",
    }

    # classic: release half of the original single-key files; single-key type only.
    groups = load_classic_up(args.ffmpeg, third_party / "clatterbox-classic")
    add_derived_wide_up(groups)
    up_groups["classic"] = groups
    packed_sources["classic"] = {
        "type": "real_single_key_release_plus_adapted_wide",
        "source": "release halves of the 16 unicaegames/OpenGameArt single-key files (Clatterbox classic pack)",
    }

    # tactile: one generic real release take from the same Clatterbox pack.
    groups = load_tactile_up(args.ffmpeg, third_party / "clatterbox-tactile")
    add_derived_wide_up(groups)
    up_groups["tactile"] = groups
    packed_sources["tactile"] = {
        "type": "real_same_pack_generic_plus_adapted_wide",
        "source": "Clatterbox tactile up-01 (Foxfire-, Freesound 570755)",
    }

    manifest = {
        "generated_by": "tools/import_release_samples.py",
        "sample_rate": SAMPLE_RATE,
        "channels": 1,
        "bits_per_sample": 16,
        "leveling": {
            "nominal_peak": UP_NOMINAL_PEAK,
            "maximum_peak": UP_MAX_PEAK,
            "rms_window_dbfs": [UP_RMS_FLOOR_DB, UP_RMS_CEILING_DB],
            "rms_jitter_db": UP_RMS_JITTER_DB,
            "big_key_rms_bonus_db": UP_BIG_KEY_RMS_BONUS_DB,
            "approach": "release takes are mastered quieter than press takes; look-ahead limiter raises only quiet takes, peaks bounded",
        },
        "wide_up_adaptation": {
            "method": "for space/enter/backspace pools without real category-specific up recordings, one real up take from the same board/pack (longest) is adapted with a small pitch shift and low-shelf EQ",
            "parameters": {category: {"pitch_shift_percent": values[0], "low_shelf_db": values[1], "low_shelf_hz": values[2]} for category, values in WIDE_UP_ADAPT.items()},
        },
        "expected_counts": EXPECTED_RELEASE_COUNTS,
        "packs": [],
    }

    all_hashes: set[str] = set()
    for pack_name, groups in up_groups.items():
        pack_dir = args.out / pack_name / "release"
        if pack_dir.exists():
            for stale in list(pack_dir.glob("*.wav")):
                stale.unlink()
        pack_manifest = {
            "pack": pack_name,
            "source": packed_sources[pack_name],
            "categories": {},
            "total_samples": 0,
        }
        for category in CATEGORIES:
            expected = EXPECTED_RELEASE_COUNTS[pack_name][category]
            items = groups[category]
            if len(items) != expected:
                raise RuntimeError(f"{pack_name}/up-{category}: expected {expected} takes, found {len(items)}")
            is_big = category in BIG_KEYS
            category_manifest = []
            for index, (label, samples) in enumerate(items, start=1):
                if label.startswith("adapted-"):
                    pitch, shelf, corner = WIDE_UP_ADAPT[category]
                    source_label = label
                else:
                    pitch, shelf, corner = 0.0, 0.0, 200.0
                    source_label = label
                seed = f"up:{pack_name}:{category}:{label}"
                mastered, applied_shelf = master_release_take(samples, seed, pitch, shelf, corner, is_big)
                file_name = f"{category}-{index:02d}.wav"
                path = pack_dir / file_name
                write_pcm16(path, mastered)
                digest = hashlib.sha256(path.read_bytes()).hexdigest()
                if digest in all_hashes:
                    raise RuntimeError(f"Duplicate release sample detected: {path}")
                all_hashes.add(digest)
                float_samples = mastered.astype(np.float64) / 32768.0
                peak = float(np.max(np.abs(float_samples)))
                category_manifest.append(
                    {
                        "file": file_name,
                        "frames": int(len(mastered)),
                        "duration_ms": round(len(mastered) * 1000.0 / SAMPLE_RATE, 2),
                        "peak_linear": round(peak, 6),
                        "rms_dbfs": round(rms_dbfs(mastered), 3),
                        "source_take": source_label,
                        "adapted": label.startswith("adapted-"),
                        "pitch_shift_percent": pitch,
                        "low_shelf_db": applied_shelf,
                        "sha256": digest,
                    }
                )
                pack_manifest["total_samples"] += 1
            pack_manifest["categories"][category] = {
                "count": len(category_manifest),
                "files": category_manifest,
            }
        manifest["packs"].append(pack_manifest)
        print(f"{pack_name:10s} release {pack_manifest['total_samples']} samples -> {pack_dir}")

    args.manifest.parent.mkdir(parents=True, exist_ok=True)
    args.manifest.write_text(json.dumps(manifest, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    print(f"Release manifest written to {args.manifest}")


if __name__ == "__main__":
    main()
