"""voice.json: which takes exist for each line, which one is picked, and how long it is.

The video reads it from public/voice/voice.json: a picked line plays `file` (relative to public/) and its subtitle
lasts `seconds`. Pure Python, no audio libraries.
"""
from __future__ import annotations

import hashlib
import html
import json
import time
from pathlib import Path

VERSION = 1


def empty(settings: dict | None = None) -> dict:
    return {"version": VERSION, "settings": settings or {}, "lines": {}}


def load(path: Path) -> dict:
    if not path.exists():
        return empty()
    state = json.loads(path.read_text(encoding="utf-8"))
    state.setdefault("lines", {})
    state.setdefault("settings", {})
    return state


def save(path: Path, state: dict) -> None:
    tmp = path.with_suffix(".tmp")
    tmp.write_text(json.dumps(state, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")
    tmp.replace(path)


def take_name(line_id: str, take: int) -> str:
    return f"takes/{line_id}-{take}.wav"


def picked_name(line_id: str) -> str:
    return f"{line_id}.wav"


def ref_id(clip: bytes) -> str:
    """A short fingerprint of a reference clip, to tell when a speaker's voice has changed."""
    return hashlib.sha256(clip).hexdigest()[:12]


def is_stale(state: dict, line_id: str, ref: str) -> bool:
    """True when a line has takes made from a different reference clip (takes from before fingerprints count as current)."""
    entry = state["lines"].get(line_id)
    return bool(entry and entry.get("ref") and entry["ref"] != ref)


def register_take(state: dict, line: dict, take: int, seconds: float, ref: str | None = None, made: float | None = None) -> dict:
    """Record a take. The first take of a line is picked until `pick` says otherwise.

    `made` is when the take was generated (Unix seconds; a re-registered file passes its mtime). The line keeps its
    newest, so the review page can list the latest generation first."""
    entry = state["lines"].setdefault(line["id"], {"voice": line["voice"], "text": line["text"], "takes": {}, "pick": take})
    if line.get("speaker"):
        entry["speaker"] = line["speaker"]
    if ref:
        if entry.get("ref") and entry["ref"] != ref:
            entry["takes"] = {}  # made from another clip: forget the old takes' lengths
        entry["ref"] = ref
    entry["takes"][str(take)] = round(seconds, 3)
    if made is not None:
        entry["made"] = round(max(entry.get("made", 0), made), 1)
    if str(entry["pick"]) not in entry["takes"]:
        entry["pick"] = take
    _refresh(line["id"], entry)
    return entry


def pick(state: dict, line_id: str, take: int) -> dict:
    entry = state["lines"].get(line_id)
    if entry is None:
        raise KeyError(f"no line {line_id} in voice.json")
    if str(take) not in entry["takes"]:
        raise KeyError(f"{line_id} has no take {take} (it has {', '.join(sorted(entry['takes']))})")
    entry["pick"] = take
    _refresh(line_id, entry)
    return entry


def _refresh(line_id: str, entry: dict) -> None:
    entry["seconds"] = entry["takes"][str(entry["pick"])]
    entry["file"] = f"voice/{picked_name(line_id)}"


def prune(state: dict, keep_ids: set[str]) -> list[str]:
    """Drop lines the manifest no longer speaks (their files stay on disk). Returns the dropped ids."""
    gone = [i for i in state["lines"] if i not in keep_ids]
    for i in gone:
        del state["lines"][i]
    return gone


def _made(entry: dict, line_id: str, out: Path | None) -> float:
    """When a line's takes were last made: voice.json's `made`, else (older voice.json) the newest take file's mtime."""
    if entry.get("made"):
        return entry["made"]
    if out is not None:
        times = [(out / take_name(line_id, int(t))).stat().st_mtime for t in entry["takes"] if (out / take_name(line_id, int(t))).exists()]
        if times:
            return max(times)
    return 0.0


def review_html(state: dict, lines: list[dict], out: Path | None = None) -> str:
    """A page to listen to every take side by side, with the command that picks each one.

    Newest generation first: lines are sorted by when their takes were made (ties keep the manifest's order), so a
    fresh `say` run sits at the top. `out` is the voice folder, used to date takes from before voice.json kept `made`."""
    rows = []
    found = [(n, line, state["lines"][line["id"]]) for n, line in enumerate(lines, 1) if line["id"] in state["lines"]]
    dated = [(n, line, entry, _made(entry, line["id"], out)) for n, line, entry in found]
    # Takes made in one run land within minutes of each other: round to the minute so a run keeps the manifest order.
    dated.sort(key=lambda d: (-int(d[3] // 60), d[0]))
    for n, line, entry, made in dated:
        when = time.strftime("%Y-%m-%d %H:%M", time.localtime(made)) if made else ""
        takes = []
        for t, secs in sorted(entry["takes"].items(), key=lambda kv: int(kv[0])):
            chosen = int(t) == int(entry["pick"])
            takes.append(
                f'<div class="take{" chosen" if chosen else ""}"><b>Take {t}</b> <span>{secs:.1f} s</span>'
                f'<audio controls preload="none" src="{html.escape(take_name(line["id"], int(t)))}"></audio>'
                f'<code>pick {html.escape(line["id"])} {t}</code></div>'
            )
        rows.append(
            f'<section><h2>{n}. <span class="when">{when}</span> <span class="v">{html.escape(line["voice"])}'
            f'{" · " + html.escape(line["speaker"]) if line.get("speaker") else ""}</span> {html.escape(line["id"])}</h2>'
            f'<p>{html.escape(line["text"])}</p>'
            + (f'<p class="say">Said as: {html.escape(line["speak"])}</p>' if line.get("speak") else "")
            + f'{"".join(takes)}</section>'
        )
    return (
        "<!doctype html><meta charset=utf-8><title>Voice takes</title>"
        "<style>body{font:15px system-ui,sans-serif;background:#111418;color:#eee;max-width:980px;margin:24px auto;padding:0 16px}"
        "section{border-top:1px solid #333;padding:12px 0}h2{font-size:14px;color:#9aa;margin:0}.v{color:#e3b04b}"
        "p{font-size:17px;margin:6px 0 10px}.say{font-size:14px;color:#9aa}.take{display:flex;gap:12px;align-items:center;padding:4px 8px}"
        ".when{color:#7fb069;margin-right:6px}.take.chosen{background:#1f2b1c;outline:1px solid #7fb069}code{color:#9aa;font-size:13px}span{color:#9aa}</style>"
        "<h1>Voice takes</h1><p>The highlighted take is the one the video uses. To use another, run the "
        "<code>pick</code> command shown beside it (see training/voice/README.md). Newest takes first.</p>" + "".join(rows)
    )
