"""Pure-Python audio checks for the reference clip and the generated takes.

No numpy or torch here, so the tests run anywhere. Samples are floats in [-1, 1], mono.
"""
from __future__ import annotations

import math
import re

# Chatterbox conditions on the first 10 s of the reference (DEC_COND_LEN) and takes its speaker prompt
# from the first 6 s (ENC_COND_LEN), so those seconds are the ones that matter.
COND_SECONDS = 10.0
PROMPT_SECONDS = 6.0

WINDOW = 0.05  # seconds per RMS window
SILENCE_DB = -70.0  # nothing quieter than this counts as speech


def db(x: float) -> float:
    return 20 * math.log10(x) if x > 1e-9 else -180.0


def window_rms(samples, sr: int, win: float = WINDOW) -> list[float]:
    n = max(1, int(sr * win))
    out = []
    for i in range(0, len(samples), n):
        chunk = samples[i:i + n]
        out.append(math.sqrt(sum(s * s for s in chunk) / len(chunk)))
    return out


def _percentile(values: list[float], p: float) -> float:
    v = sorted(values)
    return v[min(len(v) - 1, max(0, int(p * (len(v) - 1))))]


def speech_gate_db(rms_db: list[float]) -> float:
    """Level above which a window counts as speech: 30 dB under the loud windows, and 8 dB over the floor.

    In a clip that is nearly all speech the "floor" percentile is speech too, so the gate never rises above 12 dB
    under the loud windows.
    """
    loud = _percentile(rms_db, 0.9)
    floor = _percentile(rms_db, 0.1)
    return max(loud - 30, min(floor + 8, loud - 12), SILENCE_DB)


def speech_bounds(samples, sr: int, pad: float = 0.12) -> tuple[int, int]:
    """Sample range from the first to the last speech window, padded a little. Empty clip: (0, 0)."""
    if not len(samples):
        return 0, 0
    rms_db = [db(r) for r in window_rms(samples, sr)]
    gate = speech_gate_db(rms_db)
    loud = [i for i, r in enumerate(rms_db) if r >= gate]
    if not loud:
        return 0, 0
    n = int(sr * WINDOW)
    start = max(0, loud[0] * n - int(pad * sr))
    end = min(len(samples), (loud[-1] + 1) * n + int(pad * sr))
    return start, end


def analyze(samples, sr: int) -> dict:
    """Facts about a clip: length, peak, clipping, speech level, noise floor and the longest pause early on."""
    if not len(samples):
        return {"seconds": 0.0, "peak_db": -180.0, "clip_fraction": 0.0, "speech_db": -180.0,
                "noise_db": -180.0, "snr_db": 0.0, "lead_s": 0.0, "tail_s": 0.0, "longest_pause_s": 0.0}
    peak = max(abs(s) for s in samples)
    clipped = sum(1 for s in samples if abs(s) >= 0.999)
    rms_db = [db(r) for r in window_rms(samples, sr)]
    gate = speech_gate_db(rms_db)
    speech = [r for r in rms_db if r >= gate]
    quiet = [r for r in rms_db if r < gate]
    speech_db = 10 * math.log10(sum(10 ** (r / 10) for r in speech) / len(speech)) if speech else -180.0
    noise_db = _percentile(quiet, 0.5) if quiet else _percentile(rms_db, 0.05)
    start, end = speech_bounds(samples, sr, pad=0.0)
    # Longest pause inside the speech that Chatterbox will hear (the first COND_SECONDS after trimming).
    first = int(start / (sr * WINDOW))
    last = min(len(rms_db), first + int(COND_SECONDS / WINDOW))
    longest = run = 0
    for r in rms_db[first:last]:
        run = run + 1 if r < gate else 0
        longest = max(longest, run)
    return {
        "seconds": len(samples) / sr,
        "speech_seconds": (end - start) / sr,
        "peak_db": db(peak),
        "clip_fraction": clipped / len(samples),
        "speech_db": speech_db,
        "noise_db": noise_db,
        "snr_db": speech_db - noise_db,
        "lead_s": start / sr,
        "tail_s": (len(samples) - end) / sr,
        "longest_pause_s": longest * WINDOW,
    }


def ref_problems(r: dict) -> list[tuple[str, str]]:
    """What's wrong with a reference clip, as (level, message); level is 'error' (re-record) or 'warn'."""
    out = []
    if r["speech_seconds"] < COND_SECONDS:
        out.append(("error", f"only {r['speech_seconds']:.1f} s of speech; Chatterbox uses the first {COND_SECONDS:.0f} s, "
                             "so record 12–20 s"))
    if r["clip_fraction"] > 0.0005:
        out.append(("error", f"{r['clip_fraction'] * 100:.2f}% of samples are clipped: turn the mic gain down and record again"))
    if r["snr_db"] < 20:
        out.append(("error", f"speech is only {r['snr_db']:.0f} dB over the background noise: record somewhere quieter"))
    elif r["snr_db"] < 35:
        out.append(("warn", f"speech is {r['snr_db']:.0f} dB over the background noise; the clone copies room noise, "
                            "so quieter is better (45 dB or more is clean)"))
    if r["peak_db"] < -20:
        out.append(("warn", f"quiet recording (peak {r['peak_db']:.0f} dBFS); `--out` normalizes it, but more gain is better"))
    if r["longest_pause_s"] > 0.9:
        out.append(("warn", f"a {r['longest_pause_s']:.1f} s pause in the first {COND_SECONDS:.0f} s; the clone copies the "
                            "pacing it hears there, so read those seconds without long stops"))
    return out


def normalize_peak(samples, target_db: float = -1.0) -> list[float]:
    peak = max((abs(s) for s in samples), default=0.0)
    if peak <= 1e-9:
        return list(samples)
    g = 10 ** (target_db / 20) / peak
    return [s * g for s in samples]


def fade_edges(samples, sr: int, ms: float = 10.0) -> list[float]:
    """Short linear fades at both ends, so a cut-out take doesn't click where it starts and stops."""
    out = list(samples)
    n = min(len(out) // 2, int(sr * ms / 1000))
    for i in range(n):
        g = i / n
        out[i] *= g
        out[-1 - i] *= g
    return out


# Every picked take is leveled to this peak, so lines sound equally loud and the mix keeps headroom.
TAKE_PEAK_DB = -3.0


_SENTENCE = re.compile(r"(?<=[.!?])\s+(?=[A-Z\"'(])")


def split_for_tts(text: str, max_words: int = 28) -> list[str]:
    """Split a long line at sentence ends into chunks of at most `max_words` words (a single long sentence stays whole).

    Chatterbox drifts on long inputs; short chunks joined with a pause sound steadier.
    """
    sentences = [s.strip() for s in _SENTENCE.split(text.strip()) if s.strip()]
    chunks, cur = [], []
    for s in sentences:
        if cur and len(" ".join(cur + [s]).split()) > max_words:
            chunks.append(" ".join(cur))
            cur = []
        cur.append(s)
    if cur:
        chunks.append(" ".join(cur))
    return chunks
