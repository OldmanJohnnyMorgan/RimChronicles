"""Transcript tool: YouTube's own captions if the video has them, otherwise the audio through Whisper on the GPU.

  uv run python -m rimchron_transcript <youtube-url> --out /mnt/c/RimworldMods/rc-transcripts

Writes <out>/<video-id>/: transcript.md (timestamped paragraphs), transcript.srt, segments.json and info.json.
"""
from __future__ import annotations

import argparse
import json
import shutil
import sys
import time
from pathlib import Path

from . import text


def _ydl(opts: dict):
    from yt_dlp import YoutubeDL
    base = {"quiet": True, "no_warnings": False, "noprogress": True}
    return YoutubeDL({**base, **opts})


def fetch_info(url: str, cookies: str | None) -> dict:
    with _ydl({"skip_download": True, **({"cookiefile": cookies} if cookies else {})}) as y:
        return y.sanitize_info(y.extract_info(url, download=False))


def pick_captions(info: dict, lang: str) -> tuple[str, str] | None:
    """('manual' | 'auto', language code) for the best English-or-`lang` captions, or None.

    Creator-made captions win over YouTube's automatic ones; within each, the exact language wins over variants
    like en-GB.
    """
    for kind, table in (("manual", info.get("subtitles") or {}), ("auto", info.get("automatic_captions") or {})):
        # Auto-captions list `<lang>-orig` for the speech itself; plain `<lang>` may be a machine translation.
        first = [f"{lang}-orig", lang] if kind == "auto" else [lang]
        codes = [c for c in first if c in table] + sorted(c for c in table if c.startswith(lang + "-") and c not in first)
        if codes:
            return kind, codes[0]
    return None


def download_captions(url: str, kind: str, code: str, folder: Path, cookies: str | None) -> Path:
    opts = {
        "skip_download": True, "subtitlesformat": "vtt", "subtitleslangs": [code],
        "writesubtitles": kind == "manual", "writeautomaticsub": kind == "auto",
        "outtmpl": str(folder / "captions.%(ext)s"),
        **({"cookiefile": cookies} if cookies else {}),
    }
    with _ydl(opts) as y:
        y.download([url])
    found = sorted(folder.glob("captions*.vtt"))
    if not found:
        raise SystemExit("YouTube listed captions but none downloaded. Try again, or pass --whisper.")
    return found[0]


def download_audio(url: str, folder: Path, cookies: str | None) -> Path:
    existing = sorted(folder.glob("audio.*"))
    if existing:
        print(f"Audio already downloaded: {existing[0].name}")
        return existing[0]
    opts = {
        "format": "bestaudio[ext=m4a]/bestaudio", "outtmpl": str(folder / "audio.%(ext)s"),
        "noprogress": False, **({"cookiefile": cookies} if cookies else {}),
    }
    with _ydl(opts) as y:
        y.download([url])
    found = sorted(folder.glob("audio.*"))
    if not found:
        raise SystemExit("The audio didn't download.")
    return found[0]


def whisper_segments(audio: Path, model_name: str, lang: str, device: str) -> list[dict]:
    if not shutil.which("ffmpeg"):
        raise SystemExit("Whisper needs ffmpeg to read audio. In WSL: sudo apt install ffmpeg")
    import torch
    import whisper
    if device == "cuda" and not torch.cuda.is_available():
        raise SystemExit("CUDA isn't available. Check `nvidia-smi` in WSL, or pass --device cpu (much slower).")
    t0 = time.time()
    model = whisper.load_model(model_name, device=device)
    print(f"Whisper {model_name} loaded on {device} in {time.time() - t0:.0f} s; transcribing (long streams take a while)...")
    t0 = time.time()
    result = model.transcribe(
        str(audio), language=lang, fp16=device == "cuda", verbose=False,
        # Not feeding each window the previous text stops the repeat loops Whisper can fall into on long audio.
        condition_on_previous_text=False,
    )
    segs = [{"start": s["start"], "end": s["end"], "text": s["text"].strip()} for s in result["segments"]]
    dur = segs[-1]["end"] if segs else 0
    peak = f", peak VRAM {torch.cuda.max_memory_allocated() / 2**30:.1f} GB" if device == "cuda" else ""
    print(f"Transcribed {text.clock(dur)} of audio in {time.time() - t0:.0f} s{peak}.")
    return segs


def main(argv=None) -> int:
    p = argparse.ArgumentParser(prog="rimchron_transcript", description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    p.add_argument("url", help="a YouTube video or VOD link")
    p.add_argument("--out", required=True, help="folder for transcripts; each video gets <out>/<video-id>/")
    p.add_argument("--lang", default="en", help="language code (default en)")
    p.add_argument("--whisper", action="store_true", help="use Whisper even if YouTube has captions (better punctuation than auto-captions)")
    p.add_argument("--model", default="turbo", help="Whisper model: turbo (default, fast and accurate), large-v3, medium, small")
    p.add_argument("--device", default="cuda", choices=["cuda", "cpu"])
    p.add_argument("--cookies", help="a cookies.txt exported from your browser, if YouTube asks you to sign in")
    p.add_argument("--keep-audio", action="store_true", help="keep the downloaded audio (deleted after transcribing by default)")
    a = p.parse_args(argv)

    try:
        info = fetch_info(a.url, a.cookies)
    except Exception as e:  # yt_dlp.utils.DownloadError, without importing yt-dlp at module load
        msg = str(e)
        if "confirm you" in msg and "bot" in msg:
            raise SystemExit("YouTube wants a signed-in browser (its bot check). Export your YouTube cookies to a "
                             "cookies.txt and pass --cookies <file> (README: 'If YouTube asks you to sign in').")
        raise SystemExit(f"Couldn't read the video: {msg}")
    vid, title = info.get("id", "video"), info.get("title", "Untitled")
    folder = Path(a.out).expanduser() / vid
    folder.mkdir(parents=True, exist_ok=True)
    print(f"{title} ({text.clock(info.get('duration') or 0)}) -> {folder}")

    caps = None if a.whisper else pick_captions(info, a.lang)
    if caps:
        kind, code = caps
        vtt = download_captions(a.url, kind, code, folder, a.cookies)
        segs = text.parse_vtt(vtt.read_text(encoding="utf-8"))
        source = f"YouTube {'creator' if kind == 'manual' else 'auto-generated'} captions ({code})"
        if kind == "auto":
            print("Using YouTube's auto-generated captions (little punctuation). For a cleaner transcript, add --whisper.")
    else:
        if not a.whisper:
            print("No captions on this video: downloading the audio for Whisper.")
        audio = download_audio(a.url, folder, a.cookies)
        segs = whisper_segments(audio, a.model, a.lang, a.device)
        source = f"Whisper {a.model}"
        if not a.keep_audio:
            audio.unlink(missing_ok=True)

    (folder / "segments.json").write_text(json.dumps(segs, indent=1, ensure_ascii=False), encoding="utf-8")
    (folder / "transcript.srt").write_text(text.to_srt(segs), encoding="utf-8")
    (folder / "transcript.md").write_text(text.to_markdown(title, a.url, source, segs), encoding="utf-8")
    (folder / "info.json").write_text(json.dumps({
        "id": vid, "title": title, "channel": info.get("channel"), "upload_date": info.get("upload_date"),
        "duration": info.get("duration"), "url": a.url, "source": source,
    }, indent=1, ensure_ascii=False), encoding="utf-8")
    words = sum(len(s["text"].split()) for s in segs)
    print(f"Done: {len(segs)} segments, {words:,} words, from {source}. Read {folder / 'transcript.md'}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
