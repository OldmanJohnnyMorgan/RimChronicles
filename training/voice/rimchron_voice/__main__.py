"""Voice tool CLI.

  check-ref  check a reference recording, and optionally write a trimmed, normalized copy
  say        clone the voice and generate takes for every line in lines.json
  pick       choose which take a line uses
  publish    rewrite the picked takes the video plays (faded edges, even level)
  status     list lines, takes and picks

Run with `uv run python -m rimchron_voice <command> --help`.
"""
from __future__ import annotations

import argparse
import shutil
import sys
import time
from pathlib import Path

from . import audio, takes


# ── helpers that need numpy / soundfile (installed with chatterbox) ──────────────────────────────

def _read_mono(path: Path):
    import soundfile as sf
    data, sr = sf.read(str(path), always_2d=True, dtype="float32")
    return data.mean(axis=1), sr


def _write_wav(path: Path, samples, sr: int) -> None:
    import numpy as np
    import soundfile as sf
    path.parent.mkdir(parents=True, exist_ok=True)
    sf.write(str(path), np.asarray(samples, dtype="float32"), sr, subtype="PCM_16")


def _kv(pairs: list[str] | None, cast=str) -> dict:
    out = {}
    for p in pairs or []:
        if "=" not in p:
            raise SystemExit(f"expected VOICE=VALUE, got {p!r}")
        k, v = p.split("=", 1)
        out[k.strip()] = cast(v.strip())
    return out


# ── check-ref ────────────────────────────────────────────────────────────────────────────────────

def cmd_check_ref(a) -> int:
    samples, sr = _read_mono(Path(a.input))
    r = audio.analyze(samples.tolist(), sr)
    print(f"{a.input}: {r['seconds']:.1f} s at {sr} Hz, {r['speech_seconds']:.1f} s of speech "
          f"(silence {r['lead_s']:.1f} s before, {r['tail_s']:.1f} s after)")
    print(f"  peak {r['peak_db']:.1f} dBFS, speech {r['speech_db']:.1f} dBFS, noise floor {r['noise_db']:.1f} dBFS "
          f"(speech {r['snr_db']:.0f} dB over the noise), clipped {r['clip_fraction'] * 100:.3f}%")
    print(f"  Chatterbox hears the first {audio.COND_SECONDS:.0f} s of speech; its speaker prompt is the first "
          f"{audio.PROMPT_SECONDS:.0f} s. Make those seconds your best read.")
    problems = audio.ref_problems(r)
    for level, msg in problems:
        print(f"  {level.upper():5} {msg}")
    if not problems:
        print("  OK    good reference clip")
    if a.out:
        start, end = audio.speech_bounds(samples.tolist(), sr)
        clip = audio.normalize_peak(samples[start:end].tolist(), -1.0)
        _write_wav(Path(a.out), clip, sr)
        print(f"  wrote {a.out}: trimmed to {(end - start) / sr:.1f} s, peak -1 dBFS")
    return 1 if any(l == "error" for l, _ in problems) else 0


# ── say ──────────────────────────────────────────────────────────────────────────────────────────

def _check_watermarker() -> None:
    """resemble-perth hides its import error and leaves PerthImplicitWatermarker as None; show the real one."""
    import perth
    if perth.PerthImplicitWatermarker is None:
        try:
            from perth.perth_net.perth_net_implicit.perth_watermarker import PerthImplicitWatermarker  # noqa: F401
        except ImportError as e:
            raise SystemExit(f"Chatterbox's watermarker (resemble-perth) can't load: {e}\n"
                             "Run `uv sync` again in training/voice (with UV_PROJECT_ENVIRONMENT set, see README).")


def _load_model(kind: str, device: str):
    _check_watermarker()
    if kind == "turbo":
        from chatterbox.tts_turbo import ChatterboxTurboTTS
        return ChatterboxTurboTTS.from_pretrained(device=device)
    from chatterbox.tts import ChatterboxTTS
    return ChatterboxTTS.from_pretrained(device=device)


def cmd_say(a) -> int:
    import json

    lines_path = Path(a.lines)
    doc = json.loads(lines_path.read_text(encoding="utf-8"))
    lines = doc["lines"]
    out = Path(a.out)
    refs = {k: Path(v) for k, v in _kv(a.ref).items()}
    for v, p in refs.items():
        if not p.exists():
            raise SystemExit(f"reference for {v} not found: {p}")
    exag_default = 0.5
    exag = _kv(a.exaggeration, float)
    only = set(a.only.split(",")) if a.only else None
    # A line is read by its `speaker` (male, female) when lines.json names one, else by its role (news, narrator).
    key = lambda l: l.get("speaker") or l["voice"]
    todo = [l for l in lines if key(l) in refs and (only is None or l["id"] in only)]
    skipped = sorted({key(l) for l in lines} - set(refs))
    if skipped:
        print(f"No reference for: {', '.join(skipped)}. Those lines stay subtitles only.")
    if not todo:
        print("Nothing to voice.")
        return 0

    out.mkdir(parents=True, exist_ok=True)
    if lines_path.resolve() != (out / "lines.json").resolve():
        shutil.copyfile(lines_path, out / "lines.json")  # so `pick` and `status` know the lines
    state_path = out / "voice.json"
    state = takes.load(state_path)
    dropped = takes.prune(state, {l["id"] for l in lines})
    if dropped:
        print(f"Dropped {len(dropped)} line(s) the manifest no longer speaks (their files stay in {out / 'takes'}).")
    # Each take remembers which reference clip made it, so a new clip (say, a new female voice) remakes its lines.
    ref_ids = {v: takes.ref_id(p.read_bytes()) for v, p in refs.items()}
    stale = {l["id"] for l in todo if takes.is_stale(state, l["id"], ref_ids[key(l)])}
    if stale and not a.redo:
        print(f"{len(stale)} line(s) were made from a different reference clip: making them again.")
    state["settings"] = {
        "model": a.model, "exaggeration": {v: exag.get(v, exag_default) for v in refs}, "cfg_weight": a.cfg,
        "temperature": a.temperature, "seed": a.seed, "refs": {v: p.name for v, p in refs.items()},
    }

    import torch
    if a.device == "cuda" and not torch.cuda.is_available():
        raise SystemExit("CUDA isn't available. Check `nvidia-smi` in WSL, or pass --device cpu (much slower).")
    t0 = time.time()
    model = _load_model(a.model, a.device)
    print(f"Loaded Chatterbox {a.model} on {a.device} in {time.time() - t0:.0f} s.")

    gap = None
    made = 0
    for voice in sorted({key(l) for l in todo}):
        e = exag.get(voice, exag_default)
        if a.model == "turbo":
            model.prepare_conditionals(str(refs[voice]))
        else:
            model.prepare_conditionals(str(refs[voice]), exaggeration=e)
        vlines = [l for l in todo if key(l) == voice]
        print(f"{voice}: {len(vlines)} line(s) from {refs[voice].name}, exaggeration {e}")
        for n, line in enumerate(vlines, 1):
            for k in range(1, a.takes + 1):
                path = out / takes.take_name(line["id"], k)
                if path.exists() and not a.redo and line["id"] not in stale:
                    samples, sr = _read_mono(path)
                    takes.register_take(state, line, k, len(samples) / sr, ref_ids[voice], path.stat().st_mtime)
                    continue
                # Same seed, same take: re-running reproduces it.
                torch.manual_seed(a.seed * 100003 + int(line["id"].rsplit("-", 1)[1], 16) % 100000 * 10 + k)
                parts = []
                sr = model.sr
                gap = gap or [0.0] * int(0.28 * sr)
                # `speak` is how to say the line (e.g. "three point oh" for "3.0"); `text` is what the subtitle shows.
                for chunk in audio.split_for_tts(line.get("speak") or line["text"]):
                    if a.model == "turbo":
                        wav = model.generate(chunk, temperature=a.temperature)
                    else:
                        wav = model.generate(chunk, exaggeration=e, cfg_weight=a.cfg, temperature=a.temperature)
                    s = wav.squeeze(0).cpu().numpy().tolist()
                    b0, b1 = audio.speech_bounds(s, sr, pad=0.08)
                    parts.append(audio.fade_edges(s[b0:b1] if b1 > b0 else s, sr, 8))
                joined = []
                for i, p in enumerate(parts):
                    if i:
                        joined += gap
                    joined += p
                _write_wav(path, joined, sr)
                takes.register_take(state, line, k, len(joined) / sr, ref_ids[voice], time.time())
                made += 1
                print(f"  [{n}/{len(vlines)}] {line['id']} take {k}: {len(joined) / sr:.1f} s")
            takes.save(state_path, state)

    _publish_picks(out, state)
    (out / "review.html").write_text(takes.review_html(state, lines, out), encoding="utf-8")
    peak = f", peak VRAM {torch.cuda.max_memory_allocated() / 2**30:.1f} GB" if a.device == "cuda" else ""
    print(f"Made {made} take(s) in {time.time() - t0:.0f} s{peak}. Listen in {out / 'review.html'}; "
          f"then `pick` the best take of any line.")
    return 0


def _publish_picks(out: Path, state: dict) -> None:
    """Write each line's picked take to <id>.wav, the file the video plays: edges faded so it can't click, and
    leveled to the same peak as every other line. Takes keep their length, so voice.json stays right."""
    for line_id, entry in state["lines"].items():
        src = out / takes.take_name(line_id, int(entry["pick"]))
        if src.exists():
            samples, sr = _read_mono(src)
            clean = audio.normalize_peak(audio.fade_edges(samples.tolist(), sr, 10), audio.TAKE_PEAK_DB)
            _write_wav(out / takes.picked_name(line_id), clean, sr)


def cmd_publish(a) -> int:
    out = Path(a.dir)
    state = takes.load(out / "voice.json")
    _publish_picks(out, state)
    print(f"Rewrote {len(state['lines'])} picked take(s) in {out}: faded edges, peak {audio.TAKE_PEAK_DB:.0f} dBFS.")
    return 0


# ── pick / status ────────────────────────────────────────────────────────────────────────────────

def cmd_pick(a) -> int:
    import json
    out = Path(a.dir)
    state = takes.load(out / "voice.json")
    try:
        entry = takes.pick(state, a.id, a.take)
    except KeyError as e:
        raise SystemExit(str(e.args[0]))
    takes.save(out / "voice.json", state)
    _publish_picks(out, state)
    lines_path = out / "lines.json"
    if lines_path.exists():
        lines = json.loads(lines_path.read_text(encoding="utf-8"))["lines"]
        (out / "review.html").write_text(takes.review_html(state, lines, out), encoding="utf-8")
    print(f"{a.id}: take {a.take} ({entry['seconds']:.1f} s)")
    return 0


def cmd_status(a) -> int:
    import json
    out = Path(a.dir)
    state = takes.load(out / "voice.json")
    lines = json.loads((out / "lines.json").read_text(encoding="utf-8"))["lines"]
    voiced = 0
    for line in lines:
        e = state["lines"].get(line["id"])
        mark = f"take {e['pick']} of {len(e['takes'])}, {e['seconds']:.1f} s" if e else "no audio"
        voiced += bool(e)
        print(f"{line['id']:16} {mark:22} {line['text'][:70]}")
    print(f"{voiced} of {len(lines)} lines voiced.")
    return 0


def main(argv=None) -> int:
    p = argparse.ArgumentParser(prog="rimchron_voice", description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    sub = p.add_subparsers(dest="cmd", required=True)

    c = sub.add_parser("check-ref", help="check a reference recording")
    c.add_argument("input", help="the recording (WAV or FLAC; mono or stereo)")
    c.add_argument("--out", help="write a trimmed, peak-normalized WAV here to use as the reference")
    c.set_defaults(fn=cmd_check_ref)

    s = sub.add_parser("say", help="clone the voice and generate takes for each line")
    s.add_argument("--lines", required=True, help="the video's lines.json (demos/epilogue-video/lines.json)")
    s.add_argument("--ref", action="append", required=True, metavar="SPEAKER=WAV",
                   help="reference clip per speaker: male=johnny.wav, female=wife.wav (repeat). Lines without a "
                        "speaker use their role instead: news=..., narrator=...")
    s.add_argument("--out", required=True, help="where takes and voice.json go: the video's public/voice folder")
    s.add_argument("--takes", type=int, default=3, help="takes per line (default 3)")
    s.add_argument("--model", choices=["standard", "turbo"], default="standard",
                   help="standard has the exaggeration control; turbo is faster")
    s.add_argument("--exaggeration", action="append", metavar="VOICE=X",
                   help="expressiveness per speaker, 0.25 calm to 1.0 dramatic (default 0.5)")
    s.add_argument("--cfg", type=float, default=0.5, help="pacing guidance: lower is slower and more deliberate (default 0.5)")
    s.add_argument("--temperature", type=float, default=0.8)
    s.add_argument("--seed", type=int, default=1)
    s.add_argument("--only", help="comma-separated line ids to (re)do")
    s.add_argument("--redo", action="store_true", help="regenerate takes that already exist")
    s.add_argument("--device", default="cuda", choices=["cuda", "cpu"])
    s.set_defaults(fn=cmd_say)

    k = sub.add_parser("pick", help="choose a line's take")
    k.add_argument("id")
    k.add_argument("take", type=int)
    k.add_argument("--dir", required=True, help="the folder with voice.json")
    k.set_defaults(fn=cmd_pick)

    u = sub.add_parser("publish", help="rewrite every picked take (fades, level); `say` and `pick` already do this")
    u.add_argument("--dir", required=True, help="the folder with voice.json")
    u.set_defaults(fn=cmd_publish)

    t = sub.add_parser("status", help="list lines, takes and picks")
    t.add_argument("--dir", required=True, help="the folder with voice.json and lines.json")
    t.set_defaults(fn=cmd_status)

    a = p.parse_args(argv)
    return a.fn(a)


if __name__ == "__main__":
    sys.exit(main())
