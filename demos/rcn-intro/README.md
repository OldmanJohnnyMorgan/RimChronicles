# RCN Intro — Rim Chronicles test video

A 16-second broadcast intro for **Rim Chronicle News**. This is the first test of the `news_bulletin` template from `SPEC-epilogue-video-companion.md`.

## Run it

```bash
npm install
npx remotion studio src/index.js                                   # live preview + scrub
npx remotion render src/index.js RcnIntro out/RCN-intro.mp4        # render MP4
```

## What drives it

Every text in the video comes from `src/bulletin.json`: reporter, dateline, headline, ticker and narration lines. Later the chronicle will fill this file instead of you. No code change needed.

## Timeline (30 fps, 480 frames)

| Time | Shot | Sound |
| --- | --- | --- |
| 0–2 s | Dark field, rim-world planet and orbit fade in, light sweep | Rising whoosh |
| 2–6 s | **RCN** slams in with white flash, red bar wipes, "RIM CHRONICLE NEWS" + tagline | Low hit at 2 s, 3-note chime at ~4.2 s |
| 5.5–6.5 s | Logo flies to the top-left corner bug | Drone bed starts |
| 6 s → end | Bug + LIVE badge, dateline top right, RIM WIRE ticker scrolls | Bed |
| 7–11 s | Reporter lower third: DESMOND VALE, Field Correspondent | |
| 11 s → end | "TONIGHT ON RCN" headline card + kicker | |
| 15.2–16 s | Fade to black | Bed fades |

## Narration script (news-agent voice)

| At | Line |
| --- | --- |
| 5.2 s | "This is Rim Chronicle News." |
| 7.4 s | "Every three days, from every corner of the rim. I'm Desmond Vale." |
| 11.0 s | "Tonight: whispers from the old Imperial holdings. Is the Empire waking up?" |

Delivery: brisk, confident broadcast read. Slight pause before "Is the Empire waking up?"

**No voice yet.** Couldn't download TTS voice models in the build environment, so the lines show as captions. To add the voice:

1. Generate one WAV of all three lines with Piper or Kokoro, timed to start at 5.2 s (or pad the start with silence).
2. Drop it in `public/` and set `"voiceSrc": "vale.wav"` in `bulletin.json`.
3. Optionally set `showCaptions: false` in `src/Root.jsx`.

## Files

- `src/RcnIntro.jsx` — the template (backdrop, logo slam, corner bug, ticker, lower third, headline, reporter, captions)
- `src/Pawn.jsx` — the reporter pawn (SVG, RimWorld-like style: no arms, floating mic). Props for skin, hair, jacket and tie colours; animates breathing, blinking, and talking while a narration line plays
- `src/bulletin.json` — the content
- `public/sting.wav` — synthesized news sting + bed (made with ffmpeg; replace with real music any time)

The reporter name "Desmond Vale" is a placeholder. Swap it for the mod's actual news agent.

---

# Kotton day 1 report (`RcnReportKottonDay1`)

A special report on Kotton's gravship colony, read by Johnny Morgan: eight story cards with their lines, the
reporter pawn on set, and the RIM WIRE ticker. All of it comes from `src/report-kotton-day1.json`. The report's
timing lives in `src/report-timeline.mjs`, which the scripts share.

Fonts now ship with the project (Fontsource, loaded in `src/fonts.js`), and the intro's caption label comes from
the reporter's name instead of a fixed `VALE:`.

## With your voice

The lines are voiced with the voice tool in `training/voice/` (see its README). `lines.json` holds the report's 16
lines with their ids; after editing a report, run `npm run lines` and commit it.

In WSL, with `UV_PROJECT_ENVIRONMENT` set as the voice README says:

```bash
cd /mnt/c/RimworldMods/RimChronicles/RimChronicles/training/voice
uv run python -m rimchron_voice say --lines ../../demos/rcn-intro/lines.json --out ../../demos/rcn-intro/public/voice \
  --ref news=/mnt/c/RimworldMods/rc-voice/anchor.wav --takes 3
```

**Pronunciation:** a report's `pronounce` list maps written text to how it's said, for example
`"3.0": "three point oh"`. Subtitles keep the written form; the voice reads the spoken one. After changing the list,
run `npm run lines` and `say` again: only the affected lines get new takes.

Pick takes from `public\voice\review.html`, as for the epilogue video. With `public/voice/` present, each line plays
at its time, the subtitle and the talking mouth last as long as the audio, the report's length follows the real
delivery, and the music bed drops under the voice. Without it, the report is subtitles only, timed at about 2.7
words a second. `public/voice/` is git-ignored: the repo is public.

## Render

```bash
npm install
npm run render:kotton     # checks lines.json, writes the placeholder bed, renders out/kotton-day1.mp4
npm run render:intro      # the 16 s intro
```

`public/report-bed.wav` is a synthesized placeholder (`npm run bed`), sized to the report: an original lofi loop (80 bpm, swung, electric-piano 9th chords), quiet, and dipping under each line inside the file. Put a real music file
there to replace it.
