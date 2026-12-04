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

# RCN reports

A report is one file, `src/report-<name>.json`: the anchor (Johnny Morgan), dateline, ticker, and a run of stories,
each a card (kicker, title, and bullets, stats, a quote, orders, a table or a comparison) and the lines he reads. Every report file becomes a composition called
`report-<name>`; the first is `report-kotton-day1`. Report timing lives in `src/report-timeline.mjs`, which the
scripts share. Fonts ship with the project (Fontsource, `src/fonts.js`).

## A new report from a stream

1. **Transcript (PC):** `training/transcript/` turns the YouTube VOD into `transcript.md` (see its README).
2. **Report (Claude Code):** copy the transcript folder into `demos/rcn-intro/transcripts/` (git-ignored) and run
   `/rcn-report <path>`. Claude reads the whole stream, writes `src/report-<name>.json`, checks it, renders stills,
   pushes a branch, and lists the names it wasn't sure of. The skill is `.claude/skills/rcn-report/SKILL.md`.
3. **Voice and render (PC):** the commands below.

## Colonists

A report may describe its colonists in `cast` (hair, hat, clothes, build, fur, weapon; see `src/Colonist.jsx` for
every option) and put portraits on any story with `pawns`: `[{ "name": "House", "dead": true, "note": "doctor ·
priest" }]`. The dead are drawn greyed with crossed-out eyes and a †. Portraits sit under the card's text, so a card
with them needs a one-line title and few bullets; `npm run check` fails a card where they'd hit the subtitles.

## The vertical short

A report may add a `short`: a ~30 s breaking-news trailer at 1080×1920 for TikTok and YouTube Shorts. It is
`{ "segments": [...] }`, the same card-and-lines stories as the report (usually 5–6 stories, one line each, ending on
a pointer to the full report), and shares the report's cast, `pronounce` and ticker. Its composition is
`short-<name>` (`src/RcnShort.jsx`): a BREAKING NEWS slam, the cards scaled with bigger type, Johnny bottom right and
the ticker lifted clear of the apps' buttons. Its lines go into `lines.json` with the rest; a line used word for word
in both shares one take. `npm run check` checks it too and wants it under 60 s.

## Check

```bash
npm run check -- <name>                                         # fields, card sizes, line lengths, pronunciation
npm run check -- <name> --transcript transcripts/<id>/transcript.md   # also: names the transcript never mentions
```

Card limits come from the template: titles about 54 characters (two lines), at most 5 bullets of about 52, exactly 4
stats, lines up to about 130 characters (two subtitle lines). The other card bodies: a `quote` (`{ text, by }`, at most
150 characters, word for word from the transcript), `orders` (a checklist of up to 5 `{ text, done }`) and a `table`
(2–5 `[left, right]` rows, optional `columns`), or a `compare` card for two runs side by side
(`{ columns: [first, second], rows: [[label, first, second], …] }`, 2–5 rows; labels up to 16 characters, cells up to 18). `reporter.outfit` dresses Johnny: `suit` (default) or `commissar`. The name check lists capitalised names that aren't in
the transcript, with the transcript's nearest word ("Stewart (transcript: "stew")"), because captions mangle names.

## Voice

The lines are voiced with the voice tool in `training/voice/` (see its README). `lines.json` holds every report's
lines with their ids; after editing a report, run `npm run lines` and commit it. In WSL, with `UV_PROJECT_ENVIRONMENT`
set as the voice README says:

```bash
cd /mnt/c/RimworldMods/RimChronicles/RimChronicles/training/voice
uv run python -m rimchron_voice say --lines ../../demos/rcn-intro/lines.json --out ../../demos/rcn-intro/public/voice \
  --ref male=/mnt/c/RimworldMods/rc-voice/anchor.wav --ref female=/mnt/c/RimworldMods/rc-voice/anchor.wav --takes 3
```

Pick takes from `public\voice\review.html`. With `public/voice/` present, each line plays at its time, the subtitle
and the talking mouth last as long as the audio, and the report's length follows the real delivery. Without it, a
report is subtitles only, timed at about 2.7 words a second. `public/voice/` is git-ignored: the repo is public.

**Pronunciation:** a report's `pronounce` list maps written text to how it's said, for example
`"3.0": "three point oh"`. Subtitles keep the written form; the voice reads the spoken one. After changing the list,
run `npm run lines` and `say` again: only the affected lines get new takes.

## Render

```bash
npm install
npm run report -- <name>    # checks the report and lines.json, makes its bed, renders out/<name>.mp4
npm run report -- <name> --short   # the vertical short: out/<name>-short.mp4
npm run render:intro        # the 16 s intro
```

`public/beds/<name>.wav` is a synthesized placeholder bed (`npm run bed -- <name>`), sized to the report: an original
lofi loop (80 bpm, swung, electric-piano 9th chords), quiet, and dipping under each line inside the file. Put a real
music file there to replace it (it's rebuilt on each render, so change `scripts/make-report-bed.mjs` or the render
step to keep your own).
