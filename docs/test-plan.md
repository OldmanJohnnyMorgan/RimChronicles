# Test plan: everything left to run on the PC

Updated 2026-12-01. Every outstanding PC and in-game test, in the order to run them. Tick the boxes as you go. Each
part ends with what to send Claude Code. Finished work moves to the record at the end.

**Where things stand:**

| Track | State |
| --- | --- |
| Director model (D0–D11) | Done 2026-11-24 |
| Imperial crisis (C0–C14) | Done 2026-11-24, in `main` (#93) |
| War in Heaven (W0–W14) | Done 2026-11-28: all PC tests passed, in `main` (#181) |
| War in Heaven directors (W13) | E4B `e4b-war-v2` and E2B `e2b-war-v3` passed and are the presets (#158, #186). Both on the Ollama registry; loaded sizes checked 2026-12-01 (record) |
| Playtest round (#193–#199, reporter hosting) | In `main` since 2026-12-01 (#200). **Not yet tested on the PC: Part 1** |
| Video feature (V0–V9, V11, V12, V12b) | In `main` since 2026-12-01 (#201, through #200). **In game (V13) and the chat path (V10): Part 2** |

**Order:**

1. **Part 1: the playtest round**: sieges, crises piling on, liberation quests, faces in raids, pacing, the reporter's
   hosting quest, scouting, kill boxes.
2. **Part 2: the video feature**: endings, the chronicle, Export for video (V13), then the package in Claude (V10).
3. **Part 3: Stage 0 run for eulogy v1**: a harness run, no API spend.
5. **Later:** the release, and the topics on hold.

PowerShell for `dotnet`, `ollama` and `git`; WSL2 bash for Python. The repo is at
`C:\RimworldMods\RimChronicles\RimChronicles` (WSL2: `/mnt/c/RimworldMods/RimChronicles/RimChronicles`).

---

## Setup, before each session (`main`)

```powershell
cd C:\RimworldMods\RimChronicles\RimChronicles
git checkout main
git pull
dotnet build RimChronicles.slnx
```

- [ ] The build ends with `Build succeeded` and copies the DLL into `1.7\Assemblies`.
- [ ] RimWorld: **Royalty and Biotech** active, **Development mode** on (Options → General).
- [ ] Ollama is running, and **Test connection** in the mod settings answers for the main model and the director.
- [ ] Use **new colonies** for Parts 1 and 2. Older saves should load (check one once), but new colonies test the new
      timings from day 1.

Every Dev Mode tool below is in the Debug actions menu (the first button on the dev bar), under **Rim Chronicles**.
With Dev Mode on, Player.log is at
`%USERPROFILE%\AppData\LocalLow\Ludeon Studios\RimWorld by Ludeon Studios\Player.log`.

---

## Part 1: the playtest round (#193–#199 and reporter hosting)

The fixes from the 2026-11-30 playtest, now in `main`. The rules and numbers are in the Mod Manual
(`docs/Rim Chronicles — Mod Manual.md`). About 2 to 3 hours; much of 1a, 1b and 1e happens in one long game.

### 1a. Sieges stay on the map (#193)

- [ ] 1. In a game with the Empire awake and hostile, let an **Imperial siege** come on its own (not from Dev Mode):
      it walks to its spot, places stage 1 and stays. No one walks off the map.
- [ ] 2. The same for a **Choir cluster siege** (Choir awake and hostile).
- [ ] 3. With Dev Mode on, Player.log has a "Siege travel:" line if anyone couldn't reach the spot. Send it to Claude
      Code: it names the root cause.
- [ ] 4. A **probing raid** (Empire) or **swarm** (Choir) reaches the colony and fights before it leaves (they now stay
      6 in-game hours, not 2).

### 1b. Crises strike sooner and sometimes pile on (#195)

- [ ] 1. An **Independent** colony with both powers' crises running (**War in Heaven: set side** → Independent). When
      one power's operation ends, the other power's crisis decides the next day. While an operation runs,
      **Choir crisis: show state** says "Waiting on the Empire's crisis" (or the other way round).
- [ ] 2. Over a long game, about one operation in four gets the other power's raid on top of it: a three-way fight
      where the Empire and the Choir also shoot each other.
- [ ] 3. A vanilla raid, or a colony in a bad mood or a mental break, still holds a crisis back.
- [ ] 4. Save and reload during an operation: no errors.

### 1c. Conquest letters and liberation quests (#196)

- [ ] 1. Side with the Empire (**War in Heaven: set side**), then **Hollow Choir: expand now** until the Choir takes an
      Imperial town within 30 tiles.
- [ ] 2. The next day: one letter from the Empire about it, and a "Free <town>" quest.
      (**Liberations: tell and offer now** does it at once; **Liberations: show** lists the queue.)
- [ ] 3. Accept the quest and destroy the console: the town goes back to the Empire, and the Empire plot's wins go up
      by 1 (during the War in Heaven, the front moves instead).
      The next day a message "Freeing <town> counts as a job won for <Empire>" appears, and the news has the
      liberation.
- [ ] 4. Let a second offer time out without accepting it: nothing counts. At most 2 quests are open at once.
- [ ] 5. Repeat as **Independent** with a minor faction's town that a power took: the letter comes from a friendly or
      neutral faction, and the quest is offered.
- [ ] 6. Save and reload with a quest open: no errors.

### 1d. Faces in the storyteller's raids (#198, spec §10)

- [ ] 1. **Nemesis: force seed** and wait out the sighting. **Faces: show candidates**: the nemesis is ready once 5 days
      have passed since the sighting.
- [ ] 2. **Faces: next raid brings a face**, then *Execute incident → Raid (enemy)* for the nemesis's faction: the raid
      letter has an extra line, a plot letter follows, the nemesis arrives with the raid (try a drop-pod raid too),
      and **Show plots** has the Nemesis plot at Complication with source `Storyteller`.
- [ ] 3. A raid from another faction: no face. A siege, or a raid of 2 pawns, from the nemesis's faction: no face.
- [ ] 4. The plot's own raid (**Plot: advance beat**): no double face.
- [ ] 5. A raider maims a colonist and escapes; force a face and fire a raid by their faction: a new Nemesis plot starts
      at Complication.
- [ ] 6. Mod settings → turn off "Plot characters ride in the storyteller's raids": raids carry no faces.

### 1e. Pacing (#199)

- [ ] 1. New game with Royalty: on day 20 a stirring letter arrives, then a **narrated rumour letter the same day**, and
      more every 2–3 days.
- [ ] 2. The Empire awakens 6–10 days after it stirs, after the rumours.
- [ ] 3. **War in Heaven: show** says "certain on day 180", and once a power reaches Act 3, the reckoning date too.
- [ ] 4. A feel check over 60+ days: beats come every few days, new minor plots about every 10 days, and nothing feels
      too quiet or too relentless. Note any stretch that does.

### 1f. The reporter's hosting quest

- [ ] 1. **Reporter: offer hosting now**: a quest asks the colony to host the correspondent (a woman) for 2 days.
- [ ] 2. Accept: she walks in as a guest and stays. Let her leave safely: a glowing editorial letter and news item,
      goodwill +5.
- [ ] 3. Another offer: accept, then use her **Send away** button: a negative editorial, goodwill −5.
- [ ] 4. Another offer: refuse it (or let it lapse after 2 days): a hostile editorial, goodwill −10, and the next 3
      bulletins are cold.
- [ ] 5. **Reporter: show field reports**: each visit, with dates, outcome and moments.
- [ ] 6. No offers while the Silent Press plot runs. Save and reload with her on the map: no errors.

### 1g. Scouting: only what escaped scouts saw

A probing raid (Empire) or probing swarm (Choir) now reports only the doors its scouts saw, and only if they got away.

- [ ] 1. A colony with a few doors on different sides. **Crisis: fire operation** → ProbingRaid. While it runs,
      **Crisis: show scouting report**: the probe's scouts and how many doors each saw; "seen" marks only doors a scout
      came within about 20 cells of with a clear view (not doors on the far side of the base).
- [ ] 2. Let some of them leave. A letter "Scouts got away" says how many got away and how many doors they saw, and
      jumps to those doors. **Show scouting report**: the Empire's report has those doors and today's day.
      **Crisis: show siege scoring**: "door" marks the same doors.
- [ ] 3. Another probe: kill or capture every raider. Letter "No scouts got away"; the Empire's report is unchanged
      (still the day from step 2).
- [ ] 4. Down a scout that saw a door, and let a comrade carry it off: it counts as got away.
- [ ] 5. The same for the Choir (**Choir crisis: fire operation** → ProbingSwarm): letters say "the Hollow Choir", and
      the Choir's report is separate from the Empire's.
- [ ] 6. Save and reload mid-probe: the sightings survive (**show scouting report**), and the letter still comes.

### 1h. Kill boxes: known traps, breaching, sieges on the kill box

Build a kill box on a test colony: a wall all round, one opening, a snaking corridor with 4 or more spike traps,
turrets at the end. Dev Mode on.

- [ ] 1. **Crisis: fire operation** → ProbingRaid, and let some scouts walk the corridor and leave. Letter "They found
      the kill box": it counts the doors and traps they saw and warns that the Empire will come through the walls.
      **Crisis: show scouting report**: the traps ("trap"), "kill box: yes", and the wall to break ("BREACH") once a
      siege camp stands. Player.log has the "Scouting" line with the route length against the straight line.
- [ ] 2. A second probe: its raiders walk past the traps they know without setting them off (they step round where
      the corridor is wide enough). A trap you moved or added since still catches them.
- [ ] 3. **Crisis: fire operation** → Breach: its second wave (after the regroup) also breaches toward the colony's
      centre on the straight line. **Crisis: fire operation** → PsychicAssault: it does *not* breach; it walks in
      behind its Praetorians, around the traps it knows.
- [ ] 4. **Crisis: fire siege with goal** (any goal): while the camp stands, most mortar shells land on the
      corridor's traps and around the wall to break, not across the colony. When it assaults, it breaches.
- [ ] 5. With a Herald up and seeing the area: orbital strikes hit the wall to break first, then trap clusters.
- [ ] 6. The Choir (**Choir crisis: report a kill box**, then a cluster siege or any operation with a Cantor up):
      cluster drops land near the traps and the wall; Choir assaults don't breach.
- [ ] 7. Without a report (new colony, no probe): crisis raiders still avoid the turrets' field where they can and
      know some traps (about 3 in 10), as vanilla's smart raids do.
- [ ] 8. A turret-only kill box (no traps, a long snaking corridor): the probe's letter still says kill box.
      If it doesn't, send the "Scouting" log line: the route thresholds may need tuning.
- [ ] 9. Save and reload mid-siege and mid-breach: no errors; the assault still breaches.

**Send Claude Code:** each step's number with pass or fail, what happened, any "Siege travel:" lines, and any red error
in the log (copy the text).

### 1i. Playtest fixes, 2026-12-05: tunnel breach orders and scout routes

Your 2026-12-05 game: the Choir's tunnel breach logged "Mech_Tunneler… doing ThinkNode_Duty with no duty" and its
tunnelers wandered, then hit a wall; the Empire's probing raid scouts wandered and attacked the perimeter wall.

- [ ] 1. A walled colony. **Choir crisis: fire operation** → TunnelBreach. When the tunnelers break the surface: no
      red "no duty" error, and they go straight into the fight. With turrets they come up beside them; with only
      walls, they come up *inside* the walls (behind them from where the rest walk in) where there's room.
- [ ] 2. Same with no walls (an open colony): they come up beside the turrets or buildings, as before.
- [ ] 3. **Choir crisis: fire operation** → Burrowing and → Retrieval: no "no duty" error when the force surfaces.
- [ ] 4. **Crisis: fire operation** → ProbingRaid. The raiders walk round the colony about 10 cells outside its edge,
      some each way, and don't stand hammering a wall or dig. They shoot colonists who come close. After about 6
      hours they leave; the letter and the "Scouting" log line count the doors they saw (the ones on the outer walls
      should be seen now).
- [ ] 5. **Choir crisis: fire operation** → ProbingSwarm: the mechs circle the same way; the mechanitors follow
      behind them; downing a mechanitor still silences its mechs.
- [ ] 6. Save and reload mid-probe: the scouts carry on round the ring, no errors.

**Send Claude Code:** pass or fail for each, and any red error text.

### 1j. Retrieval and interrogation, 2026-12-05

Your 2026-12-05 game: a Choir retrieval for Rick (a chorister in pain shock) "succeeded" at once and left without breaking
in; interrogation was an Imperial-only checkbox and nothing happened for a Choir prisoner.

- [ ] 1. Capture a Choir mechanitor (**Choir crisis: spawn unit** → Chorister, down it, capture it) and keep it in a
      walled prison. While it's still downed, **Choir crisis: fire operation** → Retrieval. The force burrows up, breaks
      through the walls to the prisoner, frees them and leaves with them (carried if still downed). If it's walled in,
      the whole force (the freed prisoner too) digs toward the same edge, through the same walls, not each its own. Player.log:
      "Crisis Retrieval: succeeded" only after the prisoner is freed.
- [ ] 2. The same for the Empire (**Crisis: spawn captive**, then **Crisis: fire operation** → Retrieval).
- [ ] 3. The prisoner tab: **interrogate for intel** is a choice beside recruit and convert (not a checkbox), with no
      "Imperial" in its name. Choose it for the chorister: a warden visits when due, the social log reads "punched …
      and asked about …", and the chorister gets bruises. Resistance and will go down.
- [ ] 4. A *newly* captured chorister starts with about 35–50 resistance and 7–9 will (Rick, captured before this fix,
      keeps his 0/0). Sessions take resistance down first, then will, about 3 a session; no intel until both are 0, when
      a message says they're broken. Then a letter "Intel: the Choir's next operation" arrives, worded for the Choir,
      and does something (a forecast, not "knew of no operation"). Hurt the prisoner below about 60% health: wardens
      stop with "too badly hurt to question" until they heal. With nothing useful to tell, wardens stop with "knows
      nothing of use right now".
- [ ] 5. A cantor (**spawn unit** → Cantor): "signal codes" makes the next cluster drop fail with a message. A
      choirmaster: "resonator location" offers a quest "Destroy the resonator" (Quests tab), and the next Hum comes a
      resonator short. Accept it: the site appears on the world map; destroying the resonator ends the quest in
      success with silver dropped at home, and the next day a message "counts as a job won against" the Choir (with
      Dev Mode, the Choir plot's notes show the win). A chorister's "Choir garrison" with no Choir site known offers a quest for
      a Choir site instead of "knows of no Choir site".
- [ ] 6. An Imperial captive still works as before, with Imperial wording.
- [ ] 7. An old save with the old interrogate checkbox ticked on a prisoner: after loading, the prisoner is set to
      "interrogate for intel" (if they were only being held) and no error appears.

**Send Claude Code:** pass or fail for each, and any red error text.

### 1k. Sites as small Citadels, 2026-12-05

Your 2026-12-05 game: the Choir cluster outpost fell back to the fixed layout, and its command room had no comms
console, so the quest couldn't be won. Every site is now a compound with a keep inside.

- [ ] 1. **Crisis: batch sites**: every archetype reports "50/50 plan cleanly" and 0 fallbacks. If any doesn't, send
      the log lines it writes (they list the problems and the piece tags loaded). (First run, 2026-12-05: every site
      with a powered piece failed "has no power", because the game didn't count batteries or solar generators as power
      buildings; fixed.)
- [ ] 2. **Crisis: generate site** → Choir cluster outpost (the site's own seed): two rings of walls, the comms
      console in the keep, and a log line "… 1 objective(s)". No shield on an outpost.
- [ ] 3. Walk a colonist through a compound gate: a message "You're inside the compound: the …'s garrison is coming
      out to fight", and both garrisons leave their rings and attack.
- [ ] 4. **Crisis: generate site** → Resonator (or Psychic Relay): a shield resonator (relay) stands in the compound.
      Shoot the resonator in the keep: it barely takes damage. Destroy the shield piece's buildings: a message says
      the objective is no longer shielded, and it now takes full damage. Destroying it sends the usual letter.
- [ ] 5. An intel quest's site (1j.5) and a liberation (1c) generate the same way, and destroying the objective
      ends the quest in success.
- [ ] 6. Save on a site map and reload: the shield state and the keep's garrison carry over, with no errors.
- [ ] 7. (Second 2026-12-05 run: "no floor, living room or kitchen", no loot; the outpost's console still didn't spawn.)
      **Crisis: generate site** → Imperial forward outpost: the log line ends "1 objective(s), N stacks of loot" with
      no "placed one in the keep" warning and no "the game didn't spawn" warning. The command room's console faces the
      door. Rooms have tile floors and the keep's yard is paved. The compound has a mess hall (two tables, eight
      chairs) and a kitchen (stove, shelf of meals and rice); the keep has a storeroom with silver, gold, medicine,
      components, plasteel and survival packs on its shelves.
- [ ] 8. The same for a Choir site: sterile tile and metal floors; the storeroom holds steel, plasteel, components,
      chemfuel, medicine and subcores; the kitchen meals and potatoes.
- [ ] 9. (Third 2026-12-05 run: "walk ways between the buildings"; "destroying a wall doesn't trigger them to attack
      until you walk in".) Paved paths run from each compound gate to every room door and to the keep's gate, and on to
      the keep's rooms.
- [ ] 10. From outside the compound, shoot or mine one of its walls: a message "… is breaking into the site: the …'s
      garrison is coming out to fight", and both garrisons leave their rings and attack. On a fresh site, shooting one
      of the garrison from outside does the same.
- [ ] 11. ("turrets on the outside of the base, on all 4 corners, a mix of sandbags and turrets".) Every site has a
      sandbagged nest off each compound corner, the sandbags on the outward sides; the log line ends "4/4 corner
      nests". Imperial: two mini turrets and a battery (charged; the turrets are powered and fire). Choir: an auto
      charge blaster. Hitting a nest raises the alarm.

**Send Claude Code:** pass or fail for each, the Player.log, and screenshots of a site from above.

---

## Part 2: the video feature

### 2a. In game (V13)

In a throwaway save with Dev Mode on.

- [ ] 1. **Video: record an ending card** → each card in turn, with **Video: clear endings** between: the log shows
      `[Rim Chronicles] Ending card: <id> (dev)` once, and **Video: show endings** lists it.
- [ ] 2. **Video: make the colony fall** → each cause (reload between): the game over letter comes, then the log line shows
      the matching `fallen-*` card. Pick **create new wanderers**: the log says the story goes on as book 2.
- [ ] 3. **Empire: reach an ending** and **War in Heaven: reach an ending**: the victory card is recorded, marked (dev).
- [ ] 4. After each fall, a letter with the eulogy follows the game over letter (V3); **Video: show endings** keeps its
      text. **Video: write the eulogy again** sends it again.
- [ ] 5. **Video: write the chronicle now** (V4): the message gives the file's path and line count. Open it: one JSON
      object per line, the header first, then founding, colonists and looks, and every later loss and ending. Save,
      play a day, load the save: the lines after the save move to `abandoned/<time>.jsonl`. In a long game, check
      there is no hitch at midnight when the daily sync runs.
- [ ] 6. **Export for video** (V5), from the Chronicle tab's button: the message gives the folder. It holds
      `chronicle-export.json`, `README.txt`, `BRIEF.md`, `TERMS.txt`, `submission.json`, `manifest.schema.json`,
      `manifest.json` (V7) and `cards/` (V6), with the colony's name filled in. Open the cards in a browser: the title,
      the ending card with its scene, the memorial, portraits and the credits, in the RCN fonts. After a fall, `sealed.json` sits beside the chronicle with the eulogy in it.
- [ ] 7. **Send to RCN…** (V11; how submissions are sent is on hold, so check only the dialog and the zip): the terms show; "Export and zip" stays grey until all three ticks and a reply email are
      in. Then a zip appears beside the package folder, with `submission.json` filled in. On the codespace,
      `npm run check-submission -- <unzipped folder>` in `video-pack/` passes.
- [ ] 8. **The colony's map** (V12b): in a game with the Empire awake (and the Choir, if it can), **Video: write the
      chronicle now**. The chronicle has one `world` line (the home biome, hills, coast) and a `place` line for each
      power settlement, with `heading` and `distance`. Check one by eye: open the world map, and a settlement the line
      puts at heading ~90 lies east of the colony. Take a town or let a power take one, then sync again: a new `place`
      line gives the new owner. Export, then `npm run stills` in `video-pack/`: the map shot puts the colony in the
      middle under its own name, and each capital on the side the world map shows it.
- [ ] 9. A real fall, no Dev Mode: lose a colony to raiders. The card is `fallen-raid` (or `fallen-nemesis`/`fallen-empire`
      if they did it), not marked (dev).

**Send Claude Code:** pass or fail per step, the log lines, and the exported package folder from step 6 (copy it to
the codespace with `gh codespace cp -e -r`, or zip it).

### 2b. A real game's package in Claude (V10)

The real test of the whole feature: a package from a real game, handed to an AI as a player would (way 1 in
`Video/README.txt`).

- [ ] 1. Play a real game (or keep the Part 1 colony) far enough for a story: the powers awake, a few plot beats, a
      death or two. An ending or a fall makes the best package, but any point works (it exports "the story so far").
- [ ] 2. **Export for video** from the Chronicle tab. Zip the folder.
- [ ] 3. **claude.ai:** start a new chat, upload the zip, and ask: "Read BRIEF.md and make a 2-minute video of this
      colony. Keep it sombre." Note how far it gets: a script only, a shot list (`manifest.json`), a slideshow from the
      cards, or more. Does the story match what happened in the game? Does it invent anything?
- [ ] 4. **Claude Code** (way 2, the full render): copy the package folder to the codespace and ask Claude Code for a
      video of it. The `rim-chronicles-video` skill reads it, agrees length and mood, writes and checks the shot list,
      and renders it with `video-pack/`.
- [ ] 5. Optional: the same zip in ChatGPT, as in step 3.

**Send Claude Code:** the package, the claude.ai chat's output (paste or export it), and what worked or didn't.
Claude Code writes what each path really does into `Video/README.txt`.

---

## Part 3: Stage 0 run for eulogy v1

The fall eulogy (video V3) is a new prompt, so rule 8 needs a harness run. No API spend (no `--judge`, no
`claude-ref`).

```powershell
cd C:\RimworldMods\RimChronicles\RimChronicles
git checkout main
git pull
dotnet run --project harness/RimChronicles.Eval -- validate
dotnet run --project harness/RimChronicles.Eval -- run --tasks eulogy --models gemma4-e2b,gemma4-e4b,gemma4-12b
```

Three fall snapshots (snap-28 to snap-30). **Send Claude Code:** the run folder's `raw/` (push it through the
`rc-results` worktree, as before).

---

## Later

- **Release** (`docs/release.md`): a `Preview.png`, the Hugging Face upload
  if not finished, and the Workshop upload. Run the packaging check again on `main` first:
  `dotnet build src/RimChronicles.Game -c Release -t:PackageRelease`, then load `release\RimChronicles` in place of
  the repository folder: no red errors.
- **On hold, revisit after this round:**
  - **How RCN submissions are sent** (way 3 in `Video/README.txt`): email with a size limit for now; the method of
    sending needs rethinking as its own problem. The rest of the video feature stays as it is.
  - **Scouting options** from the 2026-11-27 code review: report only the doors a scout saw, only if a scout escapes,
    more uses for the report, a letter to the player. To review before choosing.

---

## Done: the record

### Director model (D0–D11): passed 2026-11-24

| Step | Result |
| --- | --- |
| E2B training (v1–v3) | v3, with 250 hand labels for the Empire (`hand-empire-v1`), passed all 13 ship bars: top-1 85.4% (`harness/reports/director-e2b-v3.md`) |
| Prompted baseline | `base-v1` |
| E2B blind review (D9) | Picked or tied 70% (bar 40%) |
| E4B training and review | `director-e4b-v1` passed all 13 bars (top-1 86.0%); review 93% |
| In game (A6, D7) | Both presets connect, decide with source `Model`, and read sensibly |
| 200-day check (D11) | Passed |

### Imperial crisis (C0–C14): passed 2026-11-24

Checkpoints 1–4 (`docs/SPEC-crisis-combat-and-locations/crisis-runbook-1.md` to `-4.md`) and C14, the balance pass and
proof run (stage 3 costs real losses but is winnable without save-scumming; stage 4 and the Citadel need preparation).
Merged into `main` on 2026-11-24 (#93). Its director wiring (C11) gave crisis decisions to a director trained on the
crisis; that is now the E4B preset.

### War in Heaven director retrain (W13): E4B passed 2026-11-26, E2B 2026-11-29

One retrain covered the crisis and the War in Heaven, on test version 3 (1040 cases: `test-v1`, `test-crisis-v1`,
`test-war-v1`; top-1 bar 80% from #156).

| Model | Result |
| --- | --- |
| `director-e4b-war-v2` | All 13 bars: top-1 83%, regret 0.29, orders 92%; blind review picked or tied 96% (#157). The E4B preset (#158) |
| `director-e2b-war-v2` | Failed: top-1 76%, regret 0.44, orders and ids. Weak on HollowChoir/Broken (25%) and the Empire's Broken beat |
| `director-e2b-war-v3` | With `hand-choir-v1` (#159): all 13 bars, top-1 82%, regret 0.31, orders 93%, ids 92%; blind review picked or tied 98%. The E2B preset (#186); published as `oldmanjohnnymorgan/rimchron-director-e2b` |

### War in Heaven (W0–W14): passed 2026-11-28

Checkpoints 1–3 (`docs/SPEC-war-in-heaven/war-runbook-1.md` to `-3.md`), the E4B director playtest, the code review
fixes (#176–#180), the crisis panic-flee fix (#153), release prep (Download model, packaging) and the W14 proof run: all
passed on the PC (reported 2026-11-28). Merged into `main` as #181. The full checklists are in this file's history
(before 2026-12-01).

### Playtest round and video feature: merged 2026-12-01

#193–#199 and the reporter's hosting quest, combined in #200, with the video feature (#201) merged into it. In `main`
at 93dbf51; 1,223 tests pass. PC tests: Parts 1 and 2 above.

### Director sizes on the PC: checked 2026-12-01

The registry downloads are bigger than the VRAM the models take once loaded.
Loaded with `ollama run`, at 8,192 context, 100% GPU:

| Model | Download (`ollama list`) | Loaded (`ollama ps`) | Label |
| --- | --- | --- | --- |
| `oldmanjohnnymorgan/rimchron-director-e2b` | 3.4 GB | 1.7 GB | "about 2 GB of VRAM": right |
| `oldmanjohnnymorgan/rimchron-director-e4b` (7.5B, Q4_K_M) | 5.3 GB | 3.3 GB | "about 4 GB of VRAM": right, with room to spare |

No change to the model card, the settings labels or `TierPresets`.
