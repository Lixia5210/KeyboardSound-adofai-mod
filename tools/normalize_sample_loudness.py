#!/usr/bin/env python3
"""Final perceptual-loudness normalization for every shipped WAV.

The importer historically mastered key-down and key-up samples to separate
plain-RMS windows (and gave wide keys a +1.5 dB RMS bonus).  This final pass
does not change the source recording, category, pitch, EQ, or the runtime gain
logic.  It only applies a final gain (and, when needed, a look-ahead limiter)
so every WAV has the same K-weighted loudness.

Metric: BS.1770 K-weighting, ungated full-clip mean square.  Keyboard clicks
are much shorter than the 400 ms EBU gating block, so an ungated full-clip
measure is used as a stable relative loudness value.  All files target
-12.0 LUFS with peak <= 0.98.

Usage (from the project root):
    python tools/normalize_sample_loudness.py
    python tools/normalize_sample_loudness.py --dry-run
"""

from __future__ import annotations

import argparse
import hashlib
import json
import math
import wave
from pathlib import Path

import numpy as np

TARGET_LUFS = -12.0
MAX_PEAK = 0.98
LOOKAHEAD = 36  # 0.75 ms at 48 kHz
RELEASE_SECONDS = 0.018

# ITU-R BS.1770 K-weighting stages at 48 kHz (mono, channel weight 1.0).
B_SHELF = np.array([1.53512485958697, -2.69169618940638, 1.19839281085285], dtype=np.float64)
A_SHELF = np.array([1.0, -1.69065929318241, 0.73248077421585], dtype=np.float64)
B_HP = np.array([1.0, -2.0, 1.0], dtype=np.float64)
A_HP = np.array([1.0, -1.99004745483398, 0.99007225036621], dtype=np.float64)


def read_pcm16(path: Path) -> tuple[np.ndarray, int]:
    with wave.open(str(path), "rb") as source:
        channels = source.getnchannels()
        width = source.getsampwidth()
        rate = source.getframerate()
        frames = source.readframes(source.getnframes())
    if channels != 1 or width != 2:
        raise RuntimeError(f"{path}: expected mono 16-bit, got channels={channels}, width={width}")
    samples = np.frombuffer(frames, dtype="<i2").astype(np.float64) / 32768.0
    return samples, rate


def write_pcm16(path: Path, samples: np.ndarray, rate: int) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    quantized = np.rint(np.clip(samples, -MAX_PEAK, MAX_PEAK) * 32767.0).astype(np.int16)
    with wave.open(str(path), "wb") as output:
        output.setnchannels(1)
        output.setsampwidth(2)
        output.setframerate(rate)
        output.writeframes(quantized.tobytes())


def biquad(samples: np.ndarray, b: np.ndarray, a: np.ndarray) -> np.ndarray:
    result = np.empty_like(samples)
    z1 = 0.0
    z2 = 0.0
    for index in range(len(samples)):
        value = float(samples[index])
        out = b[0] * value + z1
        z1 = b[1] * value - a[1] * out + z2
        z2 = b[2] * value - a[2] * out
        result[index] = out
    return result


def k_weighted_lufs(samples: np.ndarray) -> float:
    filtered = biquad(biquad(samples, B_SHELF, A_SHELF), B_HP, A_HP)
    mean_square = float(np.mean(filtered * filtered))
    return -0.691 + 10.0 * math.log10(max(mean_square, 1e-20))


def limited_once(samples: np.ndarray, pre_gain: float) -> np.ndarray:
    """Boost then apply the same look-ahead peak limiter used by the importer."""
    boosted = samples * pre_gain
    required = np.minimum(1.0, MAX_PEAK / np.maximum(np.abs(boosted), 1e-12))
    padded = np.pad(required, (LOOKAHEAD, LOOKAHEAD), mode="constant", constant_values=1.0)
    smoothed = np.ones_like(required)
    for offset in range(2 * LOOKAHEAD + 1):
        smoothed = np.minimum(smoothed, padded[offset : offset + len(required)])

    release_coefficient = 1.0 - math.exp(-1.0 / (RELEASE_SECONDS * 48000.0))
    gains = np.empty_like(smoothed)
    gain = 1.0
    for index in range(len(smoothed)):
        target = smoothed[index]
        if target < gain:
            gain = target
        else:
            gain += (1.0 - gain) * release_coefficient
            if gain > target:
                gain = target
        gains[index] = gain
    limited = np.clip(boosted * gains, -MAX_PEAK, MAX_PEAK)
    # WavDecoder removes DC before the mod ever plays a clip.  Do the same
    # here and guard the peak again so the decoded peak stays within 0.98.
    limited = limited - float(np.mean(limited))
    peak = float(np.max(np.abs(limited)))
    if peak > MAX_PEAK:
        limited *= MAX_PEAK / peak
    # Keep the first/last sample at zero after a heavy boost/limiter pass.
    fade = min(24, len(limited) // 2)
    if fade > 0:
        ramp = np.linspace(0.0, 1.0, fade)
        limited[:fade] *= ramp
        limited[-fade:] *= ramp[::-1]
    return limited


def normalize(samples: np.ndarray) -> tuple[np.ndarray, str, float, float]:
    samples = samples - float(np.mean(samples))
    before = k_weighted_lufs(samples)
    def loudness_at(pre_gain: float) -> float:
        return k_weighted_lufs(limited_once(samples, pre_gain))

    low = 1.0 / 16.0
    high = 1.0
    while loudness_at(high) < TARGET_LUFS and high < 64.0:
        low = high
        high *= 2.0
    while loudness_at(low) > TARGET_LUFS and low > 1.0 / 256.0:
        low *= 0.5

    for _ in range(18):
        middle = 0.5 * (low + high)
        if loudness_at(middle) < TARGET_LUFS:
            low = middle
        else:
            high = middle

    chosen = 0.5 * (low + high)
    result = limited_once(samples, chosen)
    method = "gain" if chosen <= 1.0 else "limiter"
    return result, method, before, k_weighted_lufs(result)


def update_manifest(path: Path, root: Path, release: bool, stats: list[dict], results: dict) -> None:
    document = json.loads(path.read_text(encoding="utf-8-sig"))
    for pack in document.get("packs", []):
        pack_name = pack["pack"]
        for category in pack.get("categories", {}).values():
            for item in category.get("files", []):
                relative = Path(pack_name) / ("release" if release else "") / item["file"]
                file_path = root / relative
                samples, rate = read_pcm16(file_path)
                peak = float(np.max(np.abs(samples)))
                rms = float(np.sqrt(np.mean(samples * samples)))
                loudness = k_weighted_lufs(samples)
                item["peak_linear"] = round(peak, 6)
                item["peak_dbfs"] = round(20.0 * math.log10(max(peak, 1e-12)), 3)
                item["rms_dbfs"] = round(20.0 * math.log10(max(rms, 1e-12)), 3)
                item["lufs_kweighted"] = round(loudness, 3)
                item["sha256"] = hashlib.sha256(file_path.read_bytes()).hexdigest()
                if "frames" in item:
                    item["frames"] = len(samples)
                if "duration_ms" in item:
                    item["duration_ms"] = round(len(samples) * 1000.0 / rate, 2)
    document["final_loudness_normalization"] = {
        "generated_by": "tools/normalize_sample_loudness.py",
        "target_lufs_kweighted": TARGET_LUFS,
        "metric": "BS.1770 K-weighted, ungated full-clip mean square at 48 kHz",
        "sample_rate": 48000,
        "peak_ceiling_linear": MAX_PEAK,
        "scope": "all 152 down + 58 release WAVs" if not release else "all 58 release WAVs",
        "method": "per-file gain; look-ahead limiter when the target requires a boost at the peak ceiling",
        "runtime_gain_logic_changed": False,
        "note": "The importer's EQ, source selection and pitch variants are unchanged; this is a final loudness-only pass. Runtime master/KPS/release/spatial/concurrency gains are unchanged.",
        "result": {
            "files": len(stats),
            "max_abs_deviation_lu": round(max(abs(s["after"] - TARGET_LUFS) for s in stats), 3),
            "pre_norm_lufs_min": round(min(s["before"] for s in stats), 3),
            "pre_norm_lufs_max": round(max(s["before"] for s in stats), 3),
            "post_norm_lufs_min": round(min(s["after"] for s in stats), 3),
            "post_norm_lufs_max": round(max(s["after"] for s in stats), 3),
        },
    }
    path.write_text(json.dumps(document, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--dry-run", action="store_true", help="measure only; do not rewrite WAVs or manifests")
    args = parser.parse_args()

    project_root = Path(__file__).resolve().parent.parent
    sounds_root = project_root / "Resources" / "Sounds"
    down_files = sorted(sounds_root.glob("*/*.wav"))
    release_files = sorted(sounds_root.glob("*/release/*.wav"))
    all_files = down_files + release_files
    if len(down_files) != 152 or len(release_files) != 58:
        raise RuntimeError(f"expected 152 down + 58 release WAVs, got {len(down_files)} + {len(release_files)}")

    stats: list[dict] = []
    methods = {"gain": 0, "limiter": 0}
    for path in all_files:
        samples, rate = read_pcm16(path)
        if rate != 48000:
            raise RuntimeError(f"{path}: expected 48 kHz, got {rate}")
        result, method, before, after = normalize(samples)
        if not args.dry_run:
            write_pcm16(path, result, rate)
            final_samples, _ = read_pcm16(path)
            after = k_weighted_lufs(final_samples)
        stats.append({"path": str(path), "before": before, "after": after, "method": method})
        methods[method] += 1

    if not args.dry_run:
        down_stats = [s for s in stats if "release" not in Path(s["path"]).parts]
        release_stats = [s for s in stats if "release" in Path(s["path"]).parts]
        update_manifest(project_root / "docs" / "audio_manifest.json", sounds_root, False, down_stats, {})
        update_manifest(project_root / "docs" / "release_manifest.json", sounds_root, True, release_stats, {})

    print(f"files={len(stats)} target={TARGET_LUFS:.1f} LUFS mode={'dry-run' if args.dry_run else 'applied'}")
    print(f"methods={methods}")
    print(f"before LUFS {min(s['before'] for s in stats):.3f}..{max(s['before'] for s in stats):.3f}")
    print(f"after  LUFS {min(s['after'] for s in stats):.3f}..{max(s['after'] for s in stats):.3f}")
    worst = sorted(stats, key=lambda s: abs(s["after"] - TARGET_LUFS), reverse=True)[:8]
    for item in worst:
        print("  worst", item["path"], f"{item['after']:.3f}", item["method"])


if __name__ == "__main__":
    main()
