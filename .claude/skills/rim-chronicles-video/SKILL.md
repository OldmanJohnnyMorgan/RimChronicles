---
name: rim-chronicles-video
description: Make a video of a RimWorld colony from a Rim Chronicles video package (the folder the mod's Export for video button writes: chronicle-export.json, manifest.json, BRIEF.md, cards/). Reads the story, agrees length and mood with the player, writes the shot list, checks it and renders it with video-pack/. Also answers questions about the colony's history from the package. Use when the player asks for a video, a recap or a vertical clip of their colony, or points at a Rim Chronicles package folder.
---

# A colony video from a Rim Chronicles package

The player gives you a **video package**: a folder from the mod's Export for video button, usually
`<RimWorld save data>/RimChronicles/video/<colony>-day<N>/`. You turn it into a short video with the Remotion project
in `video-pack/`. The package's `BRIEF.md` holds the same rules for any AI; this skill adds how to run the tools.

## 1. Read the package

1. Read `BRIEF.md`, then `chronicle-export.json`: the header (colony, card, dates, reporter, `partial`, `dev`), the
   pawns, the entries in order, `sealed` (the ending, memorial and epilogue) and `afterword`.
2. Read the starter `manifest.json` the mod wrote. It renders as is; your job is to make it better.
3. Tell the player the colony's story in four or five lines: who founded it, what the powers did, who mattered, how it
   ended. Then agree:
   - **Length:** 60–180 seconds unless they ask otherwise.
   - **Mood:** the ending sets it (a fall is sombre; a victory can be warm or grim), but the player decides.
   - **Format:** 16:9, or 9:16 for vertical clips.
   - **Focus:** anyone or anything they want lingered on or cut.

## 2. Write the shot list

Edit the package's `manifest.json` (keep a copy of the starter as `manifest.starter.json`). The templates, their
slots and duration ranges are in the package's `manifest.schema.json`. A good order:

1. A cold open: one `news_bulletin` (variant `full` once, as the opener) or the `title_card`.
2. The founding (`colony_card`), the powers waking (`empire_map`).
3. The story's turning points: `event_timeline`, `battle_report`, `letter_card` for choices, `plot_handoff` when a
   story passed to an heir, `pawn_tribute` for the people who mattered, `field_report` when the correspondent stayed.
4. The ending: `ending_card` with `"card"` equal to `header.card` and `read_aloud: true` when there's an epilogue.
5. A fall: `memorial_roll` (the `sealed.memorial` ids, in order) and `last_bulletin`.
6. `credits`.

**Rules (the validator enforces most of them):**

- **Facts only from the export.** Names, numbers, events, causes and quotes must be in it; when unsure, leave it out.
  Write narration in plain, short sentences; tone is yours, facts are not.
- **Pronouns as the export gives them.** Never guess anyone's gender.
- **Voices:** `news_bulletin`, `field_report` and `last_bulletin` are the `news` voice (the correspondent). Everything
  else is `narrator`. The correspondent gets at most one other line.
- **Brand:** always `"brand": "dispatch"` (the in-game outlet). `rcn` is only for videos Rim Chronicles News hosts.
- **Dev Mode:** if `header.dev` is true, the ending was reached in Dev Mode; the card says "(dev)". Mention it only if
  the player asks.
- **Afterword** entries happened after the ending: leave them out unless the player wants them.
- **Partial chronicles** (`header.partial`) began part-way through the colony: normal, mention only if asked.

## 3. Check and render

The video pack needs Node 22. In `video-pack/` (from a clone or fork of the Rim Chronicles repository):

```bash
npm install                                   # once
npm run check -- "<package folder>"           # fix every FAIL; warnings are notes
npm run stills -- "<package folder>"          # a PNG per shot in <package>/stills/: look at them before rendering
npm run make -- "<package folder>"            # the MP4, into the package folder
```

Look at the stills yourself (read the PNGs) and fix what looks wrong: text running off a card, a shot too short for
its lines, a pawn with the wrong look. Then render. Show the player the stills or the MP4 and change it on their notes.

Creator extras on request:

- **Vertical:** set `"format": "9:16"` and render again (some templates are designed for 16:9 and may need a check of
  the stills).
- **Cards as pictures:** `npm run cards -- "<package folder>"` writes PNGs of the package's SVG cards for any editor.
- **Voices:** the video is captions only. `npm run lines` lists every line; the player can voice them with any
  text-to-speech they have the right to use (see `video-pack/README.md`). Never use anyone's voice without their
  permission, and never ask for or use the Rim Chronicles News voice: it isn't distributed.
- **Title, description and tags** for an upload, from the export's facts.

## 4. History questions

The export also answers questions about the colony: why the director chose something (`director` entries give the
choice and the reason), who carried a story after its protagonist died (`plot` entries), what the correspondent saw
(`field_report`). Answer from the entries only, and say when the export doesn't say.

## 5. Submitting to Rim Chronicles News

If the player wants their story on the Rim Chronicles News channel instead, point them to `TERMS.txt` and
`submission.json` in the package (and the address in its `README.txt`). Don't fill in their consent for them.
