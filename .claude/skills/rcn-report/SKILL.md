---
name: rcn-report
description: Turn a RimWorld stream transcript (from training/transcript/) into a new Rim Chronicle News report video in demos/rcn-intro: write src/report-<name>.json, check it, render stills, and hand the user the voice and render commands. Use when the user asks for an RCN report, a news video or a recap from a transcript or a YouTube stream.
---

# RCN report from a transcript

You are writing a Rim Chronicle News special report: Johnny Morgan, the user, anchors it in his cloned voice. The
report is one JSON file; the Remotion template in `demos/rcn-intro/` does the rest. The finished example is
`demos/rcn-intro/src/report-kotton-day1.json`: read it first and match its shape and voice.

## 1. Get the transcript

The argument is a transcript path, a video id or a YouTube link. Transcripts come from `training/transcript/` on the
user's PC (YouTube blocks the codespace, so don't try to download it here). If the file isn't in the codespace yet,
give the user both steps below, filled in, and wait. First, in WSL2 on the PC (one-time setup is in
`training/transcript/README.md`; Twitch VOD links work too):

```bash
deactivate 2>/dev/null
cd /mnt/c/RimworldMods/RimChronicles/RimChronicles/training/transcript
export UV_PROJECT_ENVIRONMENT=$HOME/.venvs/rimchron-transcript
uv run python -m rimchron_transcript "<link>" --out /mnt/c/RimworldMods/rc-transcripts --whisper
```

(If YouTube asks for a sign-in, add `--cookies /mnt/c/RimworldMods/rc-transcripts/cookies.txt`.) Then in
PowerShell, copy it over. Keep `-e`: without it, Windows `scp` gets the quoted remote path and fails with
"realpath … No such file".

```powershell
gh codespace cp -e -r -c <codespace-name> C:\RimworldMods\rc-transcripts\<video-id> "remote:/workspaces/RimChronicles/demos/rcn-intro/transcripts/"
```

(`echo $CODESPACE_NAME` gives the name.) `demos/rcn-intro/transcripts/` is git-ignored: transcripts are the
streamer's words, never commit them. Read `info.json` beside the transcript for the title, channel, date and link.

## 2. Read the whole stream and take notes

Read all of `transcript.md`; a long stream needs several reads with offsets. Keep notes in the scratchpad as you go:

- **Cast:** every colonist and recurring character, with role, age, relationships and what happened to them.
- **Timeline:** events with their timestamps: arrivals, raids, deaths, injuries, births, marriages, moves, builds.
- **Numbers the streamer states:** colonists, wealth, days, difficulty, storyteller, colony or ship name.
- **The end state** of the session, and the threats still coming.
- **Names you're unsure of.** Captions and Whisper mangle names ("Martha Stew" for Martha Stewart,
  "DickNBaws" for DickNBalls). Note every name whose spelling you guessed.

## 3. Write `demos/rcn-intro/src/report-<name>.json`

`<name>` is lower case, letters, digits and hyphens: the streamer, then the session (`kotton-day2`).

Shape (copy the example's keys):

- `speakerLabel` `"MORGAN"`, `reporter` `{ "name": "Johnny Morgan", "pronoun": "he", "title": "Rim Correspondent" }`.
  `reporter.outfit` dresses Johnny for the video: `"suit"` (the default) or `"commissar"` (peaked cap, grey
  greatcoat with red lapels, for Warhammer 40k videos; see `report-ratknight-guardsman.json`). Match the title to
  it if you like (`"War Correspondent"`).
  The reporter's pronoun picks the voice (he: the male clip, she: the female one; `"voice"` overrides it).
- `dateline`: e.g. `"Special Report · Stream Day 2"`. `location`: colony or ship · storyteller and difficulty.
  Each at most 44 characters.
- `pronounce`: written text → how to say it, for anything the voice might misread: version numbers
  (`"3.0": "three point oh"`), percentages, symbols, abbreviations, odd names. Only the voice uses it; subtitles keep
  the written form.
- `ticker`: 4–6 short headlines for the scrolling wire, each under 80 characters.
- `segments`: 6–9 stories, each a `card` and 2 `lines` (1–3). A card has a `kicker` (upper case, at most 24
  characters), a `title` (at most 54: two lines on screen), and one body:
  - `bullets`: at most 5, each at most 52 characters. The default.
  - `stats`: exactly 4 `["number", "label"]`, number at most 5 characters. Use it for the closing status card.
  - `quote`: `{ "text": "…", "by": "Commissar Corvin" }`, the creator's own words, at most 150 characters, word for
    word from the transcript (cut with "…"; the checker warns when it isn't verbatim). The title may be left out.
    Good for a cold open, or a line the creator will be remembered for. Johnny's lines still carry the facts.
  - `orders`: a checklist, `[{ "text": "Hold off the Ork waves", "done": true }]`, 1–5 items of at most 46
    characters. For a challenge, a mission or a run's goals; ticks show what's done so far.
  - `table`: a scoreboard, 2–5 `["left", "right"]` rows (at most 16 and 40 characters), with optional
    `columns: ["Ork wave", "The Imperium sent"]`. For waves and rewards, raids and losses, before and after.
  - `compare`: two runs head to head, `{ "columns": ["DickNBalls 3.0", "Boob Ship"], "rows": [["Storyteller",
    "Randy 500%", "Cassandra 500%"]] }`: 2–5 rows of label (at most 16 characters) and two cells (at most 18 each),
    column names at most 16. For a new colony or ship against the last one, usually the last story. Facts about
    the earlier run come from its own report (`src/report-*.json`), not memory.

A vertical short (optional; when the user asks for a TikTok, a Short or a trailer): `"short": { "segments": [...] }`,
5–6 stories with one line each, about 30 s, as breaking news. It opens "Breaking news: …" and ends on a pointer to
the full report ("The full report is on the channel. I'm Johnny Morgan, Rim Chronicle News."). Cards may repeat the
report's. Same facts rule. Render it with `npm run report -- <name> --short` (composition `short-<name>`).

Colonists (optional, drawn by `src/Colonist.jsx`):

- `cast`: what each colonist looks like, keyed by name: `skin`, `hair`, `hair_style` (short, crop, long, bun,
  parted, bald), `beard` (colour), `headgear` (cowboy, combat-helmet, peaked-cap) and `headgear_colour`, `apparel` (duster,
  armor, coat, tunic, suit, greatcoat) and `apparel_colour`, `shirt`, `accent` (tie, cap band, greatcoat lapels), `body` (normal, fat, thin), `fur` (a furry: muzzle,
  ears, fangs, tail), `gear` (rifle, charge-rifle, spear, sword, pistol, smg). Colours are `#rrggbb`. See
  `report-kotton-day2.json`.
- **Only draw what you're told.** Transcripts say little about looks. Ask the user for the colonist bar (a
  description or a screenshot) and draw only colonists with a description; leave out anything not described (hair
  under a hat: `"hair_style": "bald"` hides it). Reuse the previous report's cast for colonists who haven't changed.
- A segment's `pawns`: `[{ "name": "House", "dead": true, "note": "doctor · priest" }]` puts portraits under its
  card (at most 7; notes about 16 characters). Good places: the crew at the start, deaths (`dead: true`, greyed
  with a †), arrivals, a story about one colonist. When a colonist looks different in another part of the report (a new run, new gear), add a second cast
  entry such as `"House (4.0)"` and point the pawn at it: `{ "name": "House", "look": "House (4.0)" }`. A card with portraits needs a one-line title (about 27
  characters) and few bullets; the checker says when they won't fit.

The lines are what Johnny reads:

- The first line opens the broadcast: "Good evening. I'm Johnny Morgan, and this is Rim Chronicle News." The last signs
  off: "For Rim Chronicle News, I'm Johnny Morgan. Stay safe out there on the Rim."
- At most about 110 characters each, so a subtitle fits in two lines. Spoken English: short sentences, words a
  newsreader says aloud. Spell out small numbers ("seventeen-man raid").
- The voice is a dry, warm news anchor who knows RimWorld: deadpan about disasters, fond of the colonists.
- Write "the Rim", capital R.

Facts:

- Every event, name, number and outcome must come from the transcript. Colour and tone are fine; new events,
  quotes, causes or numbers are not. If the streamer says it, it can go in; if you're inferring it, leave it out.
- Pawns are often named after real people. Report what the pawn did in the colony; say nothing about the real person.
- Choose the stories a viewer would retell: the launch or premise, the turning points, deaths and losses, the
  absurd, the good news, then the status and what's coming.
- Aim for 80–140 seconds; the checker estimates it.

## 4. Check it

From `demos/rcn-intro/`:

```bash
npm run check -- <name> --transcript transcripts/<video-id>/transcript.md
```

Fix every FAIL. Read every WARN: "names not in the transcript" means a spelling to confirm (or your own invention:
remove it), and "the voice may misread" means a `pronounce` entry is missing. Run it until it passes. Then:

```bash
npm run lines
npx remotion bundle src/index.js --out-dir out/bundle --log=error
npx remotion still out/bundle report-<name> out/<name>-a.png --frame=<frame> --scale=0.5
```

Render 2–3 stills (the longest title, the fullest bullet card, the stats card, any card with portraits) and look at
them. A segment starts
5 s in, plus about 6–9 s per story before it. Fix anything clipped or crowded.

## 5. Hand it over

Commit the report and `lines.json` on a branch, push, and open a pull request (never commit transcripts or voice
files). Then tell the user, in a few lines:

1. A one-paragraph outline of the stories.
2. **Every name and number you weren't sure of**, with what the transcript said, so they can correct it before
   recording (corrections change the lines, and so the takes).
3. The commands to run on the PC:

```powershell
cd C:\RimworldMods\RimChronicles\RimChronicles
git fetch
git checkout <branch>
git pull
```

```bash
cd /mnt/c/RimworldMods/RimChronicles/RimChronicles/training/voice
export UV_PROJECT_ENVIRONMENT=$HOME/.venvs/rimchron-voice
uv run python -m rimchron_voice say --lines ../../demos/rcn-intro/lines.json --out ../../demos/rcn-intro/public/voice --ref male=/mnt/c/RimworldMods/rc-voice/anchor.wav --ref female=/mnt/c/RimworldMods/rc-voice/anchor.wav --takes 3
```

Then they listen in `public\voice\review.html`, `pick` takes, and render:

```powershell
cd C:\RimworldMods\RimChronicles\RimChronicles\demos\rcn-intro
npm run report -- <name>
start out\<name>.mp4
```

When they report a misread word, add it to `pronounce`; a misspelt name, fix it in the report. Either way, run
`npm run check` and `npm run lines` again, commit, and tell them to pull and run `say` again (only changed lines get new takes).
