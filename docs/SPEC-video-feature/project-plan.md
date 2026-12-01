# Rim Chronicles — Video Feature: Project Plan

**For:** Claude Code · **Owner:** John · **Date:** 2026-12-01 · **Status:** Draft plan, nothing built yet.
**Builds on:** `docs/SPEC-video-companion-app/SPEC-epilogue-video-companion.md` (rev. 7: Claude is the companion) and the
two demos, `demos/epilogue-video/` and `demos/rcn-intro/`. Where they disagree, this plan wins for the shipped feature.

## 1. What ships

The mod writes a **video package**: one folder per colony with everything needed to make a video of its story. The
package holds data, cards and instructions. It holds no voices and no voice model.

The player has three ways to use it:

| Path | Who does the work | What they need |
| --- | --- | --- |
| **A. Hand it to an AI** | Claude or ChatGPT reads `BRIEF.md` and the export, then writes the script and shot list. With Claude Code it can render too. | A Claude or ChatGPT plan |
| **B. Render it yourself** | Fork the repo, run `npm run make -- <package>` in `video/`. A starter shot list is in the package, so this works with no AI at all. | Node 22, the repo |
| **C. Submit to RCN** | The player zips the package with `submission.json` and emails it to the RCN submissions address. John voices and renders it for the Rim Chronicles News YouTube channel. | Nothing beyond the mod and email |

Only path C gets John's voice, which stays in his private setup (`training/voice/`, `public/voice/` git-ignored). Paths A
and B are captions over the music bed. A player can add their own TTS through `lines.json` (§6, V8), but the package and
repo never ship a voice.

**Branding follows the path (R1).** Self-made videos (paths A and B) use the in-game **Rim Dispatch** look, with the
correspondent presenting, and end on a card pointing to the RCN channel. Hosted videos (path C) use the **RCN** desk
with Johnny Morgan as the anchor and the correspondent as "our correspondent". RCN and Johnny never appear in a
self-made video.

## 2. Endings: one card for each

Every way a game can end gets its own ending card: title, subtitle, look, music cue and closing line. Losing gets cards
too, so a colony that dies still gets its video. The card id goes in `sealed.json` as `ending.id`.

### 2.1 Victories (the mod's endings)

| Card id | Title | When | Look |
| --- | --- | --- | --- |
| `imperial` | Imperial Victory | Governorship accepted, no War in Heaven | Night skyline, Imperial gold banners over the gate |
| `imperial-war` | Imperial Victory | On the Empire's side, the Choir destroyed | As above, plus Cathedral ruins on the horizon |
| `choral` | Choral Victory | The First Voice's offer accepted, no war | Mechs on the walls, a slow cyan hum pulse |
| `choral-war` | Choral Victory | On the Choir's side, the Empire destroyed | As above, plus Citadel ruins |
| `independence` | Independence | Treaty forced on a Broken Empire (Empire alone) | Framed treaty, lit common room |
| `independence-war` | Independence | One capital destroyed, the survivor's treaty signed (slot: which survivor) | Treaty, one ruin on the horizon |
| `independence-total` | Total Independence | Treaty refused, both powers destroyed | Two ruined capitals, the colony's walls alone |
| `resistance` | Resistance Victory | Imperial capital taken, the Empire alone | Banners coming down |
| `silenced` | The Choir Silenced | Cathedral taken, the Empire asleep | Quiet hills, no hum |

The title, meaning and closing lines come from `EpilogueTask.Headline`, `Meaning` and `Template`, so the card and
the in-game victory screen always say the same thing.

### 2.2 Vanilla endings

The mod's story may still be running when one of these ends the game. The card says so ("The Empire still stood when
they left"), using the power states at the time.

| Card id | Title | Source (1.7) | Needs |
| --- | --- | --- | --- |
| `ship-launch` | They Left the Rim | `ShipCountdown` → `GameVictoryUtility.ShowCredits` | — |
| `royal-ascent` | The Royal Ascent | `QuestPart_EndGame` | Royalty |
| `archonexus` | The Archonexus | `ArchonexusCountdown` | Ideology |
| `void-embraced` | Embraced the Void | `VoidAwakeningUtility` | Anomaly |
| `void-disrupted` | The Link Broken | `VoidAwakeningUtility` | Anomaly |
| `cerebrex` | The Cerebrex Core | `CompCerebrexCore` (scavenged or destroyed: a slot) | Odyssey |

### 2.3 The colony falls (losing)

Vanilla ends the game when no free colonist is left (`GameEnder.CheckOrUpdateGameOver` sets `gameEnding`, and the
"everyone dead" letter follows 400 ticks later). The mod records the fall when `gameEnding` turns true and sorts the
cause from the last colonists' fates:

| Card id | Title | Cause | Look |
| --- | --- | --- | --- |
| `fallen-empire` | Fallen to the Empire | Last colonist killed or taken by Imperial forces (often the Final Assault) | Burning gate, Imperial banners raised over it |
| `fallen-choir` | Taken by the Choir | Killed by Choir mechs, or the last colonist converted (the Final Chorus) | Dark colony, every light replaced by the hum |
| `fallen-nemesis` | The Nemesis Won | Last colonist killed by the colony's nemesis (slot: the nemesis's name) | Lone figure at the gate |
| `fallen-raid` | Overrun | Any other faction's raid (slot: faction name and colours) | Smoke, the faction's colours |
| `fallen-captured` | Taken | No one dead at the end: the last colonists are prisoners or kidnapped | Empty colony, footprints leading away |
| `fallen-rim` | The Rim Took Them | Hunger, cold, heat, disease, animals, mental breaks, accidents, or unknown | Snow over dark buildings, no lights |

**How the cause is chosen** (`ColonyFall.Classify`, V1). The game passes the free colonists lost in the colony's last
days and the power whose final operation was on the colony, if any. The first rule that fits wins: a final operation
picks its power; anyone converted is the Choir; a power that killed or took any of them is that power (the one that took
the most); the nemesis; all taken and none dead is captured; a faction that killed any of them is a raid; otherwise the
rim, with the last death's cause.

Every fall video ends the same way: the memorial roll (everyone who died, in order), then the last bulletin from the
news desk: "We have lost contact with <colony>." In a self-made video the Rim Dispatch correspondent reads it; in a
hosted one Johnny Morgan reads it at the RCN desk. If the correspondent ever hosted a field report there, her last
report is quoted.

If the player then takes vanilla's offer of new wanderers, the chronicle carries on as **Book II**. The fall card
becomes a chapter break, and the next ending seals both books.

**Sealing (R3).** The chronicle seals when the ending's credits show. Many endings let play go on after the credits
(the mod's own endings and Odyssey's Cerebrex): anything played after that goes to an **afterword**, which the export
includes and the starter manifest leaves out.

### 2.4 Not an ending

| Card id | Title | When |
| --- | --- | --- |
| `story-so-far` | The Story So Far | An export from a game that hasn't ended: a "previously on" or mid-run recap |

**Total: 21 ending cards plus `story-so-far`.** Each needs a template fallback line, a test export and a rendered still
(V12).

## 3. The package

Written by **Export for video** to `Saves/RimChronicles/video/<colony>-<day>/` (the chronicle itself lives in
`Saves/RimChronicles/chronicle/<colony-id>/`, as rev. 7 §3.1):

```
<colony>-<day>/
  README.txt              # for the player: the three paths in plain words, with links
  BRIEF.md                # for the AI: the job, the rules, the templates, the schema (§5)
  chronicle-export.json   # the story: header, factions, pawns, appearance, events, bulletins,
                          #   field reports, director decisions, sealed ending and epilogue
  manifest.json           # a starter shot list the mod writes; renders as is (path B)
  manifest.schema.json    # the shot-list contract
  cards/                  # finished SVG cards, fonts embedded: title, ending, memorial,
                          #   one per protagonist, one per field report, credits
  submission.json         # path C only: credit name, channel handle, consent to host (filled in by the player)
```

The cards are plain SVG, so they work in any video editor, and an AI without Node can still use them (ChatGPT can turn
them into a slideshow with ffmpeg, for example). The fonts are OFL (Anton, Fira Sans, Anonymous Pro), so they can be
embedded.

## 4. What the mod adds (C#)

- **Core:** `VideoEnding` (the card catalogue in §2, ids and slots), `FallCause` (sorting a fall from the last
  colonists' fates), the chronicle entry model and JSON writer, the export condenser, `CardWriter` (fills SVG card
  templates) and `StarterManifest` (a default shot list from the chronicle). All plain C# with unit tests.
- **Game:** the chronicle logger (built on the main thread, written by a background writer), Harmony hooks for the game
  over and the vanilla endings, the reload and abandoned-branch handling, the Export for video button in the Rim
  Chronicles tab, and Dev Mode actions to reach each ending and to export.
- **Prompts:** a new epilogue variant for a fall, a eulogy rather than a victory, under `prompts/epilogue/` with its
  Stage 0 snapshots. The existing template epilogue covers the victories; a new template fallback covers falls.
- **Card templates** ship as files in the mod folder (`Video/Cards/*.svg`, with `{{slot}}` fields), not as C# strings.

## 5. What the repo adds (video pack)

- `video/`: one Remotion project, merged from the two demos. It reads a package folder and renders its manifest.
  Templates: the 11 epilogue templates, the RCN intro and report cards, `quote_card`, and `ending_card` with a look for
  each card id in §2.
- `video/scripts/`: `validate` (rev. 7 §7 checks, plus that the ending card matches `sealed.json`), `audio` (the
  shared lofi bed and stings), `make` (validate, audio, render) and `stills` (one PNG per shot, for review).
- `skills/rim-chronicles-video/`: the Claude Code skill (workflow, rules, how to iterate). `BRIEF.md` in the package is
  the same rules written for any chat AI.
- Never in the repo or package: John's voice clips, voice takes or any voice model.

## 6. Build steps

Each step ends with the unit tests passing. The in-game test comes once, at the end (V13).

| Step | What | Done when |
| --- | --- | --- |
| **V0** (done 2026-12-01: `schemas/`; only the submissions address is open) | Decide the open questions (§7). Fix the schemas: chronicle entries, `sealed.json` (with `ending.id`, slots and fall cause), package layout, `manifest.schema.json` v1 taken from the demo's `manifest.json`. | Schemas committed under `docs/SPEC-video-feature/` |
| **V1** (done 2026-12-01: `Core/Video/`) | `VideoEnding` catalogue and `FallCause` in Core, with tests for every ending in §2: each mod ending and War in Heaven variant, each vanilla ending, each fall cause. | Every card id is reachable from a test case |
| **V2** (done 2026-12-01: `Game/Video/`, `Patches/VideoPatches.cs`; in-game check at V13) | Game hooks: patch `GameEnder.CheckOrUpdateGameOver` (the moment `gameEnding` turns true) and the vanilla credit callers; the mod's own endings already go through `EmpireEndings`. Dev Mode: "Reach an ending" gets every card id, falls included. Check every API against `reference/src`. | Each ending fires once in Dev Mode and logs its card id |
| **V3** (built 2026-12-01: `eulogy/v1`, `Core/Video/EulogyTask.cs`, `Game/Video/Eulogy.cs`; Stage 0 run on the PC pending) | Fall epilogue: new prompt version, template fallback, `snap-28-fallen-empire`, `snap-29-fallen-rim` and `snap-30-fallen-captured`. Stage 0 run on the PC. | Passes the epilogue bars |
| **V4** (built 2026-12-01: `Core/Video/Chronicle.cs`, `Game/Video/ChronicleDriver.cs`, `ChronicleFiles.cs`; no colours yet, §7 open 2) | Chronicle writer: append-only `chronicle.jsonl` entries (event, plot, director, power, bulletin, field report, appearance, faction), background writer, reloads move later entries to `abandoned/`, Book II after new wanderers. | Under 1 ms per tick on the Stage 4 save |
| **V5** (built 2026-12-01: `Core/Video/Export.cs`, `Game/Video/VideoExport.cs`, `Video/` README, BRIEF and TERMS; the button is in the Chronicle tab) | Sealing and export: `sealed.json` when the credits show, at every ending including falls; later play goes to the afterword (R3); the Export for video button; `story-so-far` exports mid-game; a long colony condenses by quadrum. | Export from a test save matches the schema |
| **V6** (built 2026-12-01: `Video/Cards/` templates, layers, scenes.json and pawn parts, OFL fonts; `Core/Video/Cards.cs`; not yet looked at as images, see V8) | Cards: SVG templates with embedded fonts; `CardWriter` fills title, ending (all 22), memorial, pawn, field report and credits cards. Golden-file tests. | Every card renders in a browser with no missing font or slot |
| **V7** (built 2026-12-01: `Core/Video/StarterManifest.cs`) | Starter manifest: a default 90–150 s shot list from the chronicle (title, founding, protagonists, big events, bulletins, field reports, ending card, memorial, credits). For a fall: the ending card, memorial roll, last bulletin. | `validate` passes on every test export |
| **V8** (built 2026-12-01: `video-pack/`, renamed from `video/` so it can't clash with the mod's `Video/` on Windows; renders checked on the sample package) | `video/` pack: merge the demos, read a package folder, `ending_card` looks for all card ids, the fall sequence, `npm run make` and `npm run stills`. `lines.json` accepts any TTS the player brings. | One-command render from a package, captions only |
| **V9** (built 2026-12-01: the skill is `.claude/skills/rim-chronicles-video/`, so it loads in any clone of the repo; `Video/BRIEF.md` and `README.txt` since V5) | `BRIEF.md` and `README.txt` written by the mod; `skills/rim-chronicles-video/` for Claude Code. | Claude Code makes a video from a package following the skill alone |
| **V10** (needs a person at claude.ai and ChatGPT) | Test the chat paths: upload a package to claude.ai and to ChatGPT, see how far each gets (script only, cards to slideshow, full render), and write down what works in `README.txt`. | Each path documented as it really behaves |
| **V11** (built 2026-12-01, the player's side and the consent check: `Game/Video/Dialog_SendToRcn.cs`, `video-pack/scripts/check-submission.mjs`, `rcn-hosting.md`; John's voiced RCN render from a package is left for later) | Submission by email (R2): `submission.json` (credit name, handle, consent, reply-to email), and **Zip for RCN** next to the export button; `README.txt` gives the address and a size limit. John's private side: a script that takes a submission and runs the voice tool and render. | One test submission goes end to end on the PC |
| **V12** (built 2026-12-01: `rimchron-eval video-gen` writes a package per card id through `VideoPackage`, the same builder as Export for video; all 22 pass `check`; stills of every shot checked; fixed on the way: `stills` ignored its package argument, the memorial roll's letters covered the fourth grave, endings opened in lower case for names starting with "the"; the four renders are in `results/video/seed-1/`, waiting on John) | Test set: a synthetic export per card id (from snapgen and the harness), stills of every ending card, one full render per group (victory, vanilla, fall, story so far). | John reviews the stills and the four renders |
| **V12b** (built 2026-12-01: `world` and `place` chronicle entries, `ChronicleDriver.HomeOf`/`PlacesOf`, `video-pack/src/worldmap.js`; in-game check at V13) | The colony's own map, without Unity types (rule 3): the chronicle logs the home tile (biome, hills, coast, feature, temperature) and each power's capital and towns by heading and distance from the colony (`WorldGrid.GetHeadingFromTo`, `ApproxDistanceInTiles`), with changes of owner and places gone. The export folds them into `world`. The map is drawn at render time, seeded by the colony id and centred on it under its real name; only the powers in the story show, each at its real bearing, spreading from its own event; the war lights the front and sends both capitals' raids. An older export without `world` follows the direction its news names. | The map shot agrees with the news on every test package; places clear of the overlays |
| **V13** | In-game test on the PC: play to a victory and to a fall, export both, render both. Manual chapter, release zip with the skill, Workshop text. | Runbook passed; manual updated |

## 7. Questions

### Resolved

| # | Question | Decision (2026-12-01) |
| --- | --- | --- |
| R1 | Branding for videos players render themselves | Rim Dispatch and the correspondent for self-made videos, with an end card pointing to the RCN channel; RCN and Johnny Morgan only for hosted videos (§1) |
| R2 | How submissions reach John | Email, for now. A dedicated submissions address goes in `README.txt`, never John's personal address (the repo is public) |
| R3 | When to seal, for endings that let play go on | Seal when the credits show; later play goes to an afterword (§2.3) |
| R4 | Dev Mode endings | Flag them: entries carry `dev`, and the ending card reads "(dev)" (rev. 7 open question 1) |
| R5 | Hosting terms | §8 as written: monetised with no pay, a 14-day takedown, packages deleted once used |

### Open

1. **How submissions reach John** (on hold, 2026-12-01). The rest of the feature stays as built; the method of
   sending (address, size limit, or something other than email) is its own problem, revisited after the playtest
   round's tests. Until then `README.txt` describes email with a 20 MB zip.
2. **Colours in the chronicle (rule 3).** Decided 2026-12-01: rule 3 stays as it is (no third exception), so the
   chronicle keeps no colours. The text below is kept as the record.
   Skin, hair, clothing and faction colours are Unity `Color` values in 1.7.
   Rule 3 allows Unity stub types only in UI code and Dev Mode drawing, so V4 writes looks without colours (hair style,
   beard, outfit, weapon, build) and the templates use their default palettes. Allowing the chronicle's look reader
   to read a `Color` (its r, g, b, as a hex string; no Unity calls) would need a third exception in
   `docs/ENGINE_NOTES.md`. Recommendation: allow it for that one reader, so videos show colonists in their own
   colours.

## 8. Hosting terms (consent version 1, agreed 2026-12-01)

What a player agrees to when they tick the box in **Zip for RCN** (`submission.json` → `consent.agree_terms`). Plain
words, short enough to read in the dialog. It isn't legal advice: it's worth a second look from someone who knows
YouTube's terms before the first hosted video goes up.

> **Sending your story to Rim Chronicles News**
>
> By sending this package to RCN, you agree that:
>
> 1. RCN may make a video from it and post it on the Rim Chronicles News YouTube channel, and may post clips of it
>    (Shorts, trailers) on RCN's other channels.
> 2. RCN may edit and shorten the story, voice it, and add its own commentary, as long as the facts stay those of your
>    game. RCN may also decide not to use it.
> 3. The videos may earn money from ads. You won't be paid for them.
> 4. RCN credits you by the name you give (or "Anonymous") and links your channel if you give one.
> 5. Your game stays yours. You can still make your own videos from it, and your permission to RCN isn't exclusive.
> 6. You can ask by email for a video to be taken down at any time, and RCN will take it down within 14 days. Copies
>    other people made can't be recalled.
> 7. RCN uses your email only to reply about this submission, and deletes your package once the video is up or turned
>    down.
>
> You confirm that the package comes from your own game, and that you're 13 or older and old enough to agree to this
> where you live, or a parent or guardian agreed for you.

The last sentence is the `own_game` and `age_ok` boxes. John agreed the choices (R5): monetised with no pay (3), a
14-day takedown (6), and deleting packages once used (7). Changing the wording later bumps `consent_version`, and RCN
only uses packages whose version it recognises.
