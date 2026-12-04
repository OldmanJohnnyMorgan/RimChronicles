# Voice tool: your voice in the videos

Clones a voice from a short recording with [Chatterbox](https://github.com/resemble-ai/chatterbox) (MIT, Resemble AI)
and voices every line of a video's script, a few takes per line. You pick the best take of each line, and the video
plays it: each subtitle lasts as long as its audio, the reporter's mouth moves while it plays, and the music drops
under it. Lines without audio stay subtitles only.

It runs on the PC in WSL2, beside the director training, in its own environment. It's a creator tool: the mod never
uses it, and nothing here is shipped. Use it on your own voice, or on someone else's only with their permission. Every
Chatterbox output carries Resemble's inaudible Perth watermark.

## Before you start

- **Let the director training finish first.** E2B training peaks at about 10.4 GB of the card's 16 GB, and Chatterbox
  needs about 4–6 GB more. Check `nvidia-smi` in WSL.
- **Use the branch with the tool:** in PowerShell, `cd C:\RimworldMods\RimChronicles\RimChronicles`, then
  `git fetch`, `git checkout epilogue-video-demo` and `git pull`.
- **Keep recordings outside the repo**, for example in `C:\RimworldMods\rc-voice\`. The repo is public, and the
  video's `public/voice/` folder is git-ignored for the same reason.

## 1. Record a reference clip

Chatterbox copies the voice and the delivery it hears in the **first 10 seconds of speech** (its speaker prompt is
the first 6). So record 15–20 seconds and make the start your best read: steady pace, no long pauses, no music.

- Quiet room, no fan or echo; mic a hand's width away. Audacity, or Windows Sound Recorder exporting WAV, is fine.
- Keep peaks well below the top of the meter: clipped audio ruins a clone.
- Read it the way the lines should sound. For the news voice, read like an anchor, for example:

  > This is the Rim Dispatch, every three days from every corner of the rim. Tonight, a colony on the frontier has
  > refused two empires at once. Neither has taken it well. Caravans report the roads are open, for now. More on
  > that, and the weather, after this.

- A second clip in a calmer, documentary delivery can voice the narrator. Without one, narrator lines stay
  subtitles only.

Save it as, for example, `C:\RimworldMods\rc-voice\anchor-raw.wav`.

## 2. Set up (WSL2, once)

```bash
deactivate 2>/dev/null   # leave the audience-sim venv if it's active
cd /mnt/c/RimworldMods/RimChronicles/RimChronicles/training/voice
export UV_PROJECT_ENVIRONMENT=$HOME/.venvs/rimchron-voice
uv sync
```

**Run the `export` line first in every new terminal you use for the voice tool.** `~/.bashrc` points
`UV_PROJECT_ENVIRONMENT` at the director training's venv (`training/README.md`). Without the override, `uv` would
install Chatterbox there and replace the training's torch with an older one. The override lasts only for that
terminal.

This installs Chatterbox with a CUDA 12.8 build of torch, which the RTX 50-series needs, in its own venv on the WSL
disk. The first `say` also downloads the model weights (a few GB) from Hugging Face.

## 3. Check the clip

```bash
uv run python -m rimchron_voice check-ref /mnt/c/RimworldMods/rc-voice/anchor-raw.wav --out /mnt/c/RimworldMods/rc-voice/anchor.wav
```

This reports the length, peak, clipping, background noise and any long pause in the first 10 seconds, and writes a
trimmed, normalized copy to use as the reference. **ERROR** means record again; **WARN** means it'll work but could be
cleaner.

## 4. Voice the lines

Each line in a video's `lines.json` has a `speaker`, `male` or `female`. The reporter reads in the reporter's
voice, and the narrator in the other one: a male reporter has a female narrator, and the other way round. Give one
reference clip per speaker:

```bash
uv run python -m rimchron_voice say \
  --lines ../../demos/epilogue-video/lines.json \
  --out ../../demos/epilogue-video/public/voice \
  --ref male=/mnt/c/RimworldMods/rc-voice/anchor.wav \
  --ref female=/mnt/c/RimworldMods/rc-voice/anchor.wav \
  --takes 3
```

Until there's a second voice, give the same clip for both. When there is (record it the same way and run
`check-ref` on it), point `female=` at it and run `say` again: every take remembers which clip made it, so the
female lines are made again from the new clip and the male lines are kept. Speakers without a clip stay subtitles
only. A `lines.json` from before speakers existed uses the roles instead (`--ref news=... --ref narrator=...`).

It makes 3 takes of each line. It's safe to stop with Ctrl+C: run the same command again and it carries on, keeping
the takes it already has.

Settings worth trying:

| Option | Effect |
| --- | --- |
| `--exaggeration male=0.6` | More expressive (0.25 is flat, 1.0 is dramatic; default 0.5). Set it per speaker. |
| `--cfg 0.3` | Slower, more deliberate pacing (default 0.5). Lower it if lines come out rushed. |
| `--model turbo` | Chatterbox Turbo: faster; it ignores exaggeration and cfg. |
| `--only news-ce74719c --redo` | Regenerate just one line. |
| `--device cpu` | No GPU (slow). |

## 5. Listen and pick

In PowerShell:

```powershell
start C:\RimworldMods\RimChronicles\RimChronicles\demos\epilogue-video\public\voice\review.html
```

The page plays every take of every line, newest generation first (each line shows when its takes were made); the
highlighted one is in use. To use another take, copy the `pick` command
shown beside it:

```bash
uv run python -m rimchron_voice pick news-ce74719c 2 --dir ../../demos/epilogue-video/public/voice
uv run python -m rimchron_voice status --dir ../../demos/epilogue-video/public/voice
```

## 6. Render

Either send the voice folder to the codespace and ask Claude Code to render it there (PowerShell):

```powershell
gh codespace cp -r -c <codespace-name> C:\RimworldMods\RimChronicles\RimChronicles\demos\epilogue-video\public\voice "remote:/workspaces/RimChronicles/demos/epilogue-video/public/"
```

or render on the PC with Node 20 or later: in `demos/epilogue-video`, run `npm install`, then `npm run render`.

`npm run validate` fails if a line's audio no longer fits its shot. Make that shot longer in `manifest.json`, or pick
a shorter take.

## When the script changes

Each line's id is its voice plus a hash of its text. After an edit to the manifest or the chronicle, run
`npm run lines` in `demos/epilogue-video` and commit `lines.json`. `npm run validate` warns when it's stale. Then run
`say` again: changed lines get new takes, unchanged ones keep theirs, and lines no longer spoken drop out of
`voice.json`.

## Pronunciation

A line in `lines.json` may carry `speak`, how to say it, beside `text`, what the subtitle shows: for example
"three point oh" for "3.0". The voice tool reads `speak` when it's there. The RCN reports set it from their
`pronounce` list (`demos/rcn-intro/README.md`).

## Tests

`python3 -m unittest discover -s tests` from this folder. No GPU, torch or numpy needed.
