"""Pure-Python transcript handling: YouTube caption files (WebVTT) in, readable transcripts out.

No yt-dlp or Whisper here, so the tests run anywhere. A segment is {"start": s, "end": s, "text": str}.
"""
from __future__ import annotations

import re

_TIME = re.compile(r"(?:(\d+):)?(\d{1,2}):(\d{2})[.,](\d{3})")
_CUE = re.compile(r"^\s*(\S+)\s+-->\s+(\S+)")
_TAG = re.compile(r"<[^>]+>")


def parse_time(s: str) -> float:
    m = _TIME.fullmatch(s.strip())
    if not m:
        raise ValueError(f"bad timestamp {s!r}")
    h, mnt, sec, ms = m.groups()
    return int(h or 0) * 3600 + int(mnt) * 60 + int(sec) + int(ms) / 1000


def clock(seconds: float) -> str:
    """1:02:03 or 2:03, for transcript paragraphs."""
    s = int(seconds)
    h, m, sec = s // 3600, s % 3600 // 60, s % 60
    return f"{h}:{m:02}:{sec:02}" if h else f"{m}:{sec:02}"


def parse_vtt(text: str) -> list[dict]:
    """Cues from a WebVTT file, inline tags removed, with YouTube's rolling repeats dropped.

    YouTube's auto-captions show each line twice: once as it is typed (with word timings) and again as the top line
    of the next cue. Keeping only lines not seen in the previous cue removes the repeats.
    """
    # Read line by line: a timing line opens a cue, and its text runs to the next timing line. (Cues can't be split
    # on blank lines: YouTube puts one between a cue's timing and its text.) A line just before a timing line is the
    # next cue's identifier, not text.
    rows = text.replace("\r\n", "\n").split("\n")
    cues: list[tuple[float, float, list[str]]] = []
    for i, row in enumerate(rows):
        m = _CUE.match(row)
        if m:
            cues.append((parse_time(m.group(1)), parse_time(m.group(2)), []))
            continue
        if not cues:
            continue  # the WEBVTT header and its metadata
        if i + 1 < len(rows) and _CUE.match(rows[i + 1]):
            continue  # the next cue's identifier
        line =re.sub(r"\s+", " ", _TAG.sub("", row)).strip()
        if line:
            cues[-1][2].append(line)

    segments = []
    previous: list[str] = []
    for start, end, lines in cues:
        new = [l for l in lines if l not in previous]
        previous = lines
        if new:
            segments.append({"start": start, "end": end, "text": " ".join(new)})
    return segments


def merge_paragraphs(segments: list[dict], every: float = 30.0) -> list[dict]:
    """Join segments into paragraphs of about `every` seconds, breaking after a sentence end when one is near."""
    paras, cur = [], None
    for s in segments:
        text = s["text"].strip()
        if not text:
            continue
        if cur is None:
            cur = {"start": s["start"], "end": s["end"], "text": text}
            continue
        long = s["start"] - cur["start"] >= every
        sentence_done = cur["text"].rstrip().endswith((".", "!", "?"))
        if long and (sentence_done or s["start"] - cur["start"] >= every * 1.5):
            paras.append(cur)
            cur = {"start": s["start"], "end": s["end"], "text": text}
        else:
            cur["text"] += " " + text
            cur["end"] = s["end"]
    if cur:
        paras.append(cur)
    return paras


def to_markdown(title: str, url: str, source: str, segments: list[dict]) -> str:
    """The readable transcript: a header, then one timestamped paragraph per ~30 s."""
    head = [f"# {title}", "", f"- Video: {url}", f"- Transcript: {source}", ""]
    body = [f"**[{clock(p['start'])}]** {p['text']}" for p in merge_paragraphs(segments)]
    return "\n".join(head) + "\n\n".join(body) + "\n"


def to_srt(segments: list[dict]) -> str:
    def t(x: float) -> str:
        ms = int(round(x * 1000))
        return f"{ms // 3600000:02}:{ms // 60000 % 60:02}:{ms // 1000 % 60:02},{ms % 1000:03}"
    return "\n".join(f"{i}\n{t(s['start'])} --> {t(s['end'])}\n{s['text'].strip()}\n" for i, s in enumerate(segments, 1))
