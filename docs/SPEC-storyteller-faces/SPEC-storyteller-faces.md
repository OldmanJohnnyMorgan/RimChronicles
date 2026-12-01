# Faces in the storyteller's raids: spec

**Date:** 2026-12-01. **Status:** draft 2: open questions answered 2026-12-01 (§11). **Branch:** milestone PRs off `main` (small track, no
integration branch).

## 1. Why

RimWorld's storyteller (Cassandra, Randy, Phoebe) keeps sending its own raids under Rim Chronicles. Today those raids
have nothing to do with the story: the mod's plots only show up in raids the mod fires itself. In playtest, the
nemesis Moppogg was promoted to Imperial officer and then led an Imperial raid. That raid felt right because it was a
real RimWorld raid, with vanilla's strategies, arrivals and AI, carrying a face from the story.

This track lets **the storyteller's own raids carry the story's faces**. When the storyteller rolls a raid from a
faction a plot cares about, a plot character can ride in it, and the plot moves on as if it had chosen that beat. The
storyteller keeps its rhythm, its difficulty and its raid styles. The mod adds who is in the raid and why it matters.

**Rule 1 still holds: code owns the story.** Whether a face joins is decided by rules in Core, never by the model. The
storyteller decides when a raid comes and what it looks like; the plot decides who is in it.

## 2. What the player sees

1. The storyteller sends a raid from the Empire. The raid's usual letter has one extra line: *"Moppogg rides with
   them: the raider who cost Harrison an arm."*
2. A second letter follows, the nemesis plot's own beat (*"Nemesis: Moppogg leads the raid"*), written by the model
   or from the template, exactly as when the plot fires the raid itself.
3. Moppogg arrives the way the raid arrives (walking in, drop pods, tunnels), fights under the raid's lord, and can
   be killed, captured or escape as before. The plot carries on from there.
4. An escaped raider with an open grudge who isn't anyone's nemesis yet can also turn up in a raid by their faction.
   That raid starts their Nemesis plot: *"Nemesis: Dakka leads the raid"*. The raid is the plot's hook.

## 3. Faces (v1)

| Face | Joins a storyteller raid when | What it does to the plot |
| --- | --- | --- |
| **Nemesis** | Its Nemesis plot is ready for a raid beat (§4), the nemesis is alive, off every map and free, and the raid's faction is the nemesis's faction (an Imperial officer counts as the Empire) | Fires the plot's `Raid` step (Hook → Complication) or `SecondRaid` step (in the Choice beat), with its letter, news and facts, as if the plot had chosen it |
| **Returning raider** | An escaped grudge with no plot yet (any, strongest first, as `GrudgeLedger.Strongest` ranks them), the raider alive, off every map and free, the raid's faction is the raider's, the Nemesis arc is on, and a new Nemesis plot may start today (`PlotBook.CannotStart` is null) | Seeds the Nemesis plot (as `NemesisTracker.TrySeed`), then fires its `Raid` step at once: the raid is the hook, and the plot moves straight to Complication |

At most **one face per raid**. A nemesis comes before a returning raider; among several, the oldest plot or the
strongest grudge goes first.

**Later faces (not in v1, listed so the design leaves room):** a released Imperial or Choir captive back in a raid
("the one you let go"), an Imperial officer made by a promotion from another plot, a Choir mechanitor the colony
fought before, or a Lost Family relative who joined a hostile faction.

## 4. Rules

### Which raids

A raid can carry a face only if all of these hold:

- It is vanilla's `RaidEnemy` incident on a player home map, from a non-player faction hostile to the colony.
- **The storyteller sent it.** It wasn't fired by Rim Chronicles (the nemesis raid, the ship-launch raid, crisis
  operations) and it isn't part of a quest (`parms.quest` is null).
- It arrives through a `PawnsArrivalModeWorker` (walk-in, drop pods, tunnels and the rest). Raids that make their own
  threats without an arrival, such as mech clusters, never carry a face.
- **It attacks right away.** Its raid strategy is one of `ImmediateAttack`, `ImmediateAttackSmart`,
  `ImmediateAttackSappers`, `ImmediateAttackBreaching`, `ImmediateAttackBreachingSmart` or Odyssey's
  `EmergeFromWater`, by def name. Sieges, `StageThenAttack`, friendly raids and any strategy from another mod are left
  alone. Vanilla's strategy classes share no common base, so a name list is the only reliable test.
- **It has at least 3 raiders** before the face joins, so a nemesis never arrives almost alone.
- No face has joined a raid today.

### When a plot is ready

A nemesis plot is ready for a raid beat when:

- its next step is `Raid` or `SecondRaid` (`NemesisArc.NextStep`), and that step is among the plot's options now
  (so not while a hunt quest is under way, nor while the bounty letter waits for an answer); and
- at least the template's minimum gap has passed since its last beat (5 days for Nemesis, divided by story intensity).
  This is earlier than the plot's own rolled next-beat day: a storyteller raid may bring the beat forward, but never
  closer than the plot could ever take it.

### The chance

| Face | Chance per eligible raid |
| --- | --- |
| Nemesis | 50% |
| Returning raider | 35% |

Both are constants in Core, tuned in the balance pass. Dev Mode can force the next raid to carry a face (§7).

### Pacing

- A face joining **is** the plot's beat. It sets the plot's beat day and next-beat day as any beat does, and counts
  for the 2-day spacing between story beats (`PlotBook.LastBeatDay`).
- It ignores the pacing gate's "under attack" rule, since the raid is the attack, and the one-decision-a-day rule. It
  doesn't ask the director.
- A returning raider still respects the plot cap (3) and the 15-day gap between new plots.
- The director's own `Complication:<Name>LeadsARaid` option stays. If the storyteller gets there first, the plot has
  simply moved on.

### What the colony sees and keeps

- **The raid letter:** vanilla's letter gets one line naming the face and the deed: *"{Nemesis} rides with them: the
  raider who {deed}."* It's a template line in C#, as vanilla letters are.
- **The plot letter:** the beat's own letter (`NemesisLetters.Raid` or `SecondRaid`) follows, narrated by the model
  with the template fallback. Prompts don't change.
- **The log:** the plot's log and the decision log record the beat with source `Storyteller` (*"Day 52:
  Complication: Moppogg rode with a storyteller raid"*).
- **The news:** as for a raid the plot fires itself.

## 5. Director and training

- **No retrain.** The director's options and prompt don't change. It sees the result (the beat moved on) in the
  snapshot like any other beat.
- The new decision source, `Storyteller`, is recorded but never becomes a training case (like `Only`).

## 6. Settings

| Setting | Default | What it does |
| --- | --- | --- |
| Faces in the storyteller's raids | On | Off: storyteller raids are left alone, and the plots fire their own raids as today |

## 7. Dev Mode

| Action | What it does |
| --- | --- |
| Faces: show candidates | Lists every nemesis and returning raider, their faction, whether they're ready and why not |
| Faces: next raid brings a face | The next eligible storyteller raid carries a face at 100%, ignoring the chance and "one a day" (not the other rules) |

Trigger a raid with vanilla's Dev Mode incident tools (*Execute incident → Raid (enemy)*, choosing the faction).

## 8. Technical design

### Hook points (checked against the 1.7 source)

`IncidentWorker_Raid.TryExecuteWorker` (overridden by `IncidentWorker_RaidEnemy`, which calls `base`) runs:
`TryGenerateRaidInfo` → resolve points, faction, strategy and arrival → generate pawns → **`raidArrivalMode.Worker
.Arrive(pawns, parms)`** → `GetLetterLabel` / `GetLetterText(parms, pawns)` → `SendStandardLetter` →
`raidStrategy.Worker.MakeLords(parms, pawns)`.

| Patch | On | Does |
| --- | --- | --- |
| Prefix + finalizer | `IncidentWorker_RaidEnemy.TryExecuteWorker` | Opens a "storyteller raid" scope for these `parms` unless Rim Chronicles is firing it (a `[ThreadStatic]` flag set around `NemesisBeats.TryRaid` and `EmpireDriver.ImperialRaid`) or `parms.quest` is set. The finalizer always closes it |
| Prefix | Every concrete `PawnsArrivalModeWorker.Arrive(List<Pawn>, IncidentParms)` override (13 in 1.7; found with `TargetMethods()`, since the base method is abstract) | Inside an open scope, with the faction now resolved: asks Core for a face (§4). If one joins, inserts that pawn into `pawns` **before** arrival, so it arrives the same way, gets grouped by vanilla's group arrivals (`parms.pawnGroups` is built inside `Arrive`), is listed in the letter's targets, and is given to the lord by `MakeLords` |
| Postfix | `IncidentWorker_RaidEnemy.GetLetterText` | Appends the face's line to vanilla's text |
| Postfix | `IncidentWorker_RaidEnemy.TryExecuteWorker` (when it returned true) | Fires the plot beat on the main thread: `NemesisBeats.RaidJoined(plot, step)` (letter, news, facts, `Advance`), or seeds the plot first for a returning raider |

The pawn is spawned by vanilla's arrival code from the world, as `NemesisBeats.TryRaid` does today with
`GenSpawn.Spawn`. Tracked pawns are already kept as world pawns (`PinKeptWorldPawns`).

### Core (`src/RimChronicles.Core/Plots/Faces/`)

- `FaceCandidate` (plain data): kind (Nemesis, ReturningRaider), pawn id, faction name, plot id or grudge, ready or
  not, and why.
- `FaceRules.Pick(candidates, raidFaction, roll, today, force)`: the eligibility, priority, chance and "one a day"
  rules of §4, on plain data. `FaceRules.Ready(plot, template, today, intensity)` is the readiness rule.
- Unit tests for each rule: faction match, the strategy list, the 3-raider minimum, readiness (including the hunt and the open bounty letter), chance edges,
  priority, one a day, the plot cap for returning raiders, and the forced next raid.

### Game

- `Plots/StorytellerFaces.cs`: builds the candidates from the plot book, grudge ledger and tracked pawns (alive, not
  spawned, not in a caravan, not kidnapped, not a prisoner), holds the scope and the pending face, and implements the
  Dev Mode actions.
- `Patches/StorytellerFacesPatches.cs`: the four patches above.
- `NemesisBeats`: split the `Raid` / `SecondRaid` case so the letter, news, facts and `Advance` can run for a raid
  someone else started (`RaidJoined`); `TryRaid` sets the "ours" flag.
- `NemesisTracker`: a `SeedFor(grudge)` overload, so a returning raider seeds the plot for that grudge, not the
  strongest one.
- `PlotDriver.Record` (or the decision log) gains the `Storyteller` source.

### Saves

Nothing new is saved: the scope and pending face live only during one raid's execution. The beat is saved through the
plot as usual. Removing the mod mid-raid leaves an ordinary raid.

## 9. Milestones

| # | Milestone | Done when |
| --- | --- | --- |
| F1 | Core `FaceRules` and candidates, with tests | Tests pass |
| F2 | Patches and nemesis faces: scope, arrival insert, letter line, plot beat, "ours" flag, setting, Dev Mode | PC: a nemesis joins a storyteller raid, arrives with it, and the plot moves to Complication with both letters |
| F3 | Returning raiders: seeding from a raid | PC: an escaped grudge raider turns up in a raid and a Nemesis plot starts at Complication |
| F4 | Manual (§4 Nemesis, settings, Dev Mode) and a short runbook | Reviewed |

F2–F3 are tested together in one PC session.

## 10. PC test (outline)

1. Use **Nemesis: force seed** and wait out the sighting. Run **Faces: show candidates**: the nemesis should be
   ready once 5 days have passed since the sighting.
2. Run **Faces: next raid brings a face**, then *Execute incident → Raid (enemy)* for the nemesis's faction. Check the
   raid letter's extra line, the plot letter, the nemesis arriving with the raid (try a drop-pod arrival too), and
   **Show plots** at Complication with source `Storyteller`.
3. Fire a raid from another faction: no face. Fire a siege, and a raid of 2 pawns, from the nemesis's faction: no
   face.
4. Fire the plot's own raid (**Plot: advance beat**): no double face.
5. Get a raider to maim a colonist and escape, then fire a raid by their faction with the face forced: a new
   Nemesis plot starts at Complication.
6. Turn the setting off: raids carry no faces.

## 11. Decisions (2026-12-01)

1. **Chances:** keep 50% for a nemesis and 35% for a returning raider for now, and judge them in play.
2. **Sieges:** a face only joins raids that attack right away (§4, "Which raids").
3. **Small raids:** a face skips raids of fewer than 3 raiders (§4).
