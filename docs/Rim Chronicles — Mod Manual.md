# Rim Chronicles — Mod Manual

Nov 27, 2026 · @Johnny · updated Dec 1, 2026

## 1. Overview

Rim Chronicles adds a story mode to RimWorld 1.7. Your colony gets plots with acts, stakes and endings, built from what actually happened to it, and a language model running on your own PC narrates them. If the model is switched off, everything still plays, using written templates instead.

Your storyteller (Randy, Cassandra, Phoebe) keeps running underneath. Rim Chronicles doesn't replace it. It adds a layer of story on top, and can put the story's faces into the storyteller's own raids.

### What the mod adds

| Layer | Needs | What it is |
| --- | --- | --- |
| The Rim Dispatch | Base game | A news reporter (a real pawn) sends a bulletin every 3 days (adjustable from 1 to 7) |
| Minor plots | Base game | Nemesis, Lost Family and Silent Press, grown from your colony's history |
| The plot director | Base game | A daily scheduler that decides which plot moves and to what |
| The Awakened Empire | Royalty | A game-long major plot: the Empire wakes, takes territory and builds to three endings |
| The Imperial crisis | Royalty | If you oppose the Empire, it hunts you in four escalating stages, with sites to raid and the Citadel |
| The Hollow Choir | Royalty + Biotech | A rival mechanite power with its own sides, ranks, crisis and capital (the Cathedral) |
| The War in Heaven | Royalty + Biotech | The Empire and the Choir fight each other; it ends with your side's victory |

### The six design rules

1. **Code owns the story; the model narrates.** Plot states, allowed transitions, quests and win conditions all live in C# and XML. The model only picks from the allowed options and writes the words, so a small model can't break a plot.
2. **The game never waits.** Every model call runs in the background, ahead of when it's needed.
3. **There's always a fallback.** Every generated text has a template version.
4. **Text is generated once and saved.** Generated text goes into your save file, so reloading never rewrites history.
5. **Any model works.** The mod talks to any OpenAI-compatible endpoint, and the prompts are written for the smallest supported tier.
6. **Every API is checked against the 1.7 source.** No API is taken from memory of older versions.

### The model's two jobs

- **The director** makes the decisions: which plot advances, which operation the Empire launches next, which war job you're offered. It answers in constrained JSON, `{"choice": "…", "reason": "…"}`, and may only name an option from the list it was given.
- **The narrator** writes the words: bulletins, plot letters, quest briefings, inheritance scenes and epilogues.

One model can do both jobs. You can also split them: one model for prose and another for decisions, such as the fine-tuned `rimchron-director-e4b`.

## 2. Installation and setup

Install Harmony, load Rim Chronicles after it, install Ollama, then pick a tier in the mod settings and press **Download model**. That covers most players.

### Requirements

- **RimWorld 1.7** (the Waylith engine, .NET 10). Version 1.6 and earlier aren't supported.
- **Harmony 3** from the Steam Workshop. The mod never bundles its own `0Harmony.dll`.
- **Royalty** (optional) for the Awakened Empire and the Imperial crisis.
- **Biotech** (optional, and needs Royalty too) for the Hollow Choir and the War in Heaven.
- **A model server** (optional): Ollama, or any server with an OpenAI-compatible API.

### Steps

1. Subscribe to Harmony. Put the mod in RimWorld's `Mods` folder, and in the mod list load Rim Chronicles after Harmony.
2. Install [Ollama](https://ollama.com/download). On Windows it runs in the background once installed.
3. In game, open **Options → Mod settings → Rim Chronicles**.
4. Pick a tier and check the server address (`http://localhost:11434/` by default).
5. Press **Download model** once to fetch the tier's model. It's a few GB.
6. Press **Test connection**.
7. Optional: under **Advanced: separate models**, pick the fine-tuned director `rimchron-director-e4b` and press **Download model** again.

### Model tiers

Every preset runs with thinking off at temperature 0.4. A separate director model runs at 0.2, because a decision should be the model's best pick, not a varied one.

| Tier | Ollama tag | VRAM | What you get |
| --- | --- | --- | --- |
| Off | none | none | Templates everywhere; the story still runs in full |
| Minimum | `gemma4:e2b` | about 2 GB | Director decisions and short bulletins |
| Recommended (default) | `gemma4:e4b` | about 4 GB | Full narration |
| High | `gemma4:12b` | about 9 GB | Richer prose and epilogues |

Leave room for RimWorld itself, which also wants a few GB of VRAM.

### Fine-tuned directors

A fine-tuned director only knows the options it was trained on. Any plot it doesn't know is decided by weighted chance instead. An ordinary prompted model, at any tier, reads each option's description, so it can decide every plot.

| Model | Base | Prompt tier | Plots it decides |
| --- | --- | --- | --- |
| `oldmanjohnnymorgan/rimchron-director-e4b` | Gemma 4 E4B | Recommended | Every plot, including the crises, the Choir and the War in Heaven |
| `oldmanjohnnymorgan/rimchron-director-e2b` | Gemma 4 E2B | Minimum | Every plot, including the crises, the Choir and the War in Heaven |

Any other model whose name starts with `rimchron-director` is treated as knowing the base plots only.

### Every setting

| Setting | Default | Range | What it does |
| --- | --- | --- | --- |
| Model tier | Recommended | Off / Minimum / Recommended / High | Picks the preset model and how much prose each feature asks for |
| Endpoint, model, API key | `http://localhost:11434/`, `gemma4:e4b`, none | Any OpenAI-compatible server | The main model |
| Separate prose model | Off | Endpoint + model + key | Writes bulletins, letters and epilogues; the main model keeps the decisions |
| Separate director model | Off | Endpoint + model + key + tier | Makes only the decisions; a preset always runs at the tier it was trained on |
| News cadence | 3 days | 1–7 days | Days between bulletins |
| Story intensity | 1.0 ("normal") | 0.5–2.0 | Divides every plot wait and multiplies the war's daily odds (see below) |
| Story arcs | All on | Nemesis, Lost Family, Silent Press | Turning one off stops new plots of that type; ones already running still finish |
| Major plot | On | On / Off | The Awakened Empire; off automatically without Royalty |
| Imperial crisis | On | On / Off | Empire operations against a colony that opposes it |
| Crisis difficulty | 1.0× | 0.5–2.0× | Multiplies the crisis's threat budget, on top of the storyteller's threat scale |
| Crisis gap | 8 days | 3–30 days | The fewest days between two crisis operations |
| Strike delay | 8 s | 6–10 s | Real seconds from an orbital strike being called to its landing |
| Citadel map size | 275 | 225–350 | Size of the capital's map; smaller runs faster on slow PCs |
| Citadel lazy rings | Off | On / Off | Spawns the inner defenders only when your colonists reach their ring |
| The Hollow Choir | On | On / Off | Off automatically without Biotech |
| The War in Heaven | On | On / Off | The powers' war against each other |
| War certain day | 180 | 120–600 | The game day the war starts for certain (it also starts for certain 30 days after either power's Act 3) |
| War odds steepness | 1.0 | 0–3.0 (0: only on the certain day) | At 1.0 the daily odds reach 5% after 70 days of the colony's war |
| War front factor | 0.8 | 0.5–1.0 | While the war is on, the share of each crisis's budget still sent at you; the rest goes to the front |
| Plot characters ride in the storyteller's raids | On | On / Off | A nemesis, or an escaped raider with a grudge, may turn up in the storyteller's own raids (see Nemesis) |
| Record director cases | Off | Dev Mode only | Saves every director decision as a training case |

**How story intensity works.** Every wait is divided by the intensity and rounded, with a minimum of 1 day. So 2.0 halves the waits and 0.5 doubles them. The settings page labels the value: below 0.75 is *quiet*, 0.75–0.9 *calm*, around 1 *normal*, above 1.15 *lively* and above 1.5 *busy*.

### Privacy

With a local model, nothing leaves your PC. If you use a remote or cloud endpoint, the mod sends it a summary of your colony: names, events, relationships and plot state. An API key is saved in plain text in RimWorld's `Config` folder.

## 3. How it works

Once per in-game day, the mod reads the world, lets the director move at most one plot, and queues any text it needs. The model works in the background, so the game never waits on it.

### The life of one beat

1. **Read.** The engine adapter reads the colony into a plain *world snapshot*: pawns, traits, backstories, relations, tales (deaths, maimings, escapes), factions, settlements, plot states and recent public events.
2. **Summarise.** The World Summarizer turns the snapshot into a compact digest, sized to the tier. Only `WorldSummarizer` renders prompts; the prompt text lives in versioned files under `prompts/`.
3. **Gate.** Before any beat fires, the pacing gate must be open (see below).
4. **List options.** The plot's state machine lists its allowed transitions, each with a weight and a plain description, such as `Complication:VexRaids` or `Wait`.
5. **Decide.** The director model gets the digest and the options. Its JSON schema lists the options as an enum, so it can't name anything else.
6. **Check.** The validator checks the answer: valid JSON, an allowed choice, no invented names, the right word count, no meta-text, no copying of earlier bulletins.
7. **Retry or fall back.** A failed check gets one retry. If that fails too, the director falls back to a weighted random pick, and prose falls back to a template.
8. **Queue.** The result goes onto the main-thread queue. Nothing touches game state off the main thread.
9. **Fire.** The beat's letter, quest, raid or choice fires on the main thread.
10. **Save.** The decision, its reason and any generated text go into the save, so a reload never asks the model again.

### The pacing gate

A plot beat never fires while any of these is true:

- Any player home map has an active hostile threat ("the colony is under attack").
- The colony has no free colonists.
- Average colonist mood is below 0.20 ("desperate"). Below 0.35 is "strained", which doesn't block anything.
- Half or more of the colonists are in a mental break.
- Another beat fired within the last **2 days**.

The crises are paced separately: a crisis plot skips the 2-day spacing, and an attack by the other power's crisis doesn't close the gate for it. Each day, one story plot and one crisis plot may decide.

Only one due story plot fires per day: the oldest due one.

### Minor plot limits

| Rule | Value |
| --- | --- |
| Active minor plots | At most 3 (Silent Press doesn't count) |
| New plot gap | 1 per 10 days, divided by story intensity |
| Beat spacing | At least 2 days between any two beats |
| Waiting | A plot may choose *Wait* at most once per beat |
| Quest checks | A plot with a quest or an unanswered letter is checked daily, so the result lands the next day |
| Kept history | The last 30 finished plots and 200 director decisions |

### Where decisions come from

Every decision is logged with its source:

| Source | Meaning |
| --- | --- |
| Model | The model answered correctly on the first try |
| ModelRetry | The model answered correctly on its second try |
| Random | No model, a model that doesn't know this plot, or two failed answers: a weighted random pick |
| Only | There was a single option, so there was nothing to decide |

If the model can't be reached at all, a one-time notice tells you, and the mod uses its written text until the model answers again. A model that answers but fails the checks doesn't trigger the notice. That's just the fallback doing its job.

### Current prompt versions

| Task | Version |
| --- | --- |
| Director decision | v2 |
| News bulletin | v10 |
| Plot letter | v3 |
| Inheritance handoff | v3 |
| Epilogue | v3 |

### The Rim Dispatch

- A reporter is recruited from a non-hostile faction. She's a real pawn, always a woman: the field correspondent. In the Rim Chronicle News videos, Johnny Morgan anchors and she reports from the field.
- **Hosting the reporter.** Every 15–30 days her outlet asks the colony to host her for **2 days**, as a quest. The offer stands for 2 days. There's none while Silent Press is running.

| What the colony does | Editorial | Next bulletins | Goodwill with her faction |
| --- | --- | --- | --- |
| Hosts her: she leaves safely (raids during the stay are fine unless she goes down) | A glowing review | 2 in a warmed voice | +5 |
| Accepts, then she's hurt by the colony, downed, arrested or carried off | Negative | 2 in a sour voice | −5 |
| Sends her away early (the **Send away** button on her while she's there) | Negative | 2 in a cutting voice | −5 |
| Refuses (lets the offer lapse) | Hostile | 3 in a hostile voice | −10 |

  Killing her starts Silent Press instead, as before. The editorial reaches you as a letter and leads the next bulletin. Each visit is kept as a **field report** (dates, outcome, and moments such as a raid during the stay), for the bulletins and for the video reports.
- A bulletin is written 2 days before it's due, then held until delivery. A delivered bulletin never changes.
- Each bulletin covers news from the last 15 days. The 60 most recent items already reported are remembered, so old news isn't repeated as new.
- Length scales with the news: 40–80 words on a quiet week (one new item or none), 50–100 with two new items, 70–130 with three or more.
- Items are chosen by priority: major plot news, then minor plot beats the reporter could know about, then faction relations, then world events, then rumours the director plants to foreshadow the next beat.
- The reporter never knows what's inside your colony unless it became public.
- If the reporter dies to anything other than your colony, a replacement arrives in 5–10 days and mentions the loss. If your colony kills them, the news simply stops, and Silent Press begins.
- Every bulletin is archived in the **Rim Dispatch** tab. Each plot's letters and your answers are kept in order in the **Chronicle** tab.

### Protagonists and inheritance

A plot belongs to a *protagonist slot*, not to a fixed pawn. When the protagonist dies, is taken, or leaves, the slot passes to the first match in this order:

1. Blood kin in the colony: parent, child, sibling, grandparent, grandchild, cousin, aunt or uncle.
2. A spouse, fiancé(e) or lover.
3. A bonded animal, which gets a narrated role, with a human co-lead chosen by the next rule.
4. The colonist with the highest opinion of the old protagonist.
5. The colony itself, as a collective grudge.

Ties go to the highest opinion, then the lowest pawn ID, so the result is stable. Inheriting changes the arc. If a nemesis kills the protagonist, for example, the fallen protagonist becomes the new victim, and the heir hunts the nemesis for revenge. The model writes the handoff scene, which is meant to be the arc's emotional peak.

## 4. The plots

There are three minor plots, which come from your colony's history, and one major plot, the Awakened Empire, which runs the whole game. Every minor plot follows four beats: **Hook → Complication → Choice → Resolution**.

### Plot templates at a glance

| Plot | Gap between beats | Counts toward the 3-plot cap | Needs |
| --- | --- | --- | --- |
| Nemesis | 3–8 days | Yes | Base game |
| Lost Family | 3–6 days | Yes | Base game |
| Silent Press | 3–5 days | No | Base game |
| Awakened Empire | 4–8 days | No | Royalty |
| Imperial crisis | 3–6 days (plus the crisis gap) | No | Royalty |
| Hollow Choir | 4–8 days | No | Royalty + Biotech |
| Choir crisis | 3–6 days (plus the crisis gap) | No | Royalty + Biotech |
| War in Heaven | 4–8 days | No | Royalty + Biotech |

Every gap is divided by story intensity.

### Nemesis

**Seed.** A raider kills or maims a colonist, then leaves the map alive and free. That records a *grudge*. A killing is worth 0.9 and a maiming 0.6, and each loses 0.005 per day. A grudge unused after 60 days expires. It's settled if the raider dies or is captured first. The director seeds the strongest escaped grudge against a raider who isn't already someone's nemesis.

| Beat | Option id | Weight | What happens |
| --- | --- | --- | --- |
| Hook | `Hook:<Name>Sighted` | Fires alone | A letter: the raider has been seen. The sighting becomes public news. |
| Hook (again) | `Hook:<Name>SightedAgain` | 1 | Seen again. At most 2 sightings in all. |
| Complication | `Complication:<Name>LeadsARaid` | 3 | The nemesis leads a raid on the colony. |
| Choice | `Choice:BountyOrWaitFor<Name>` | 3 | A choice letter: post a bounty, hunt them, or wait. |
| Promotion | `Promote:<Name>JoinsTheEmpire` | 2 | Only while the Empire is awake and at war with you, once, between the sighting and the choice. The nemesis becomes an Imperial officer, and later raids are Imperial. |
| Wait | `Wait` | 1 | Hold a few days, at most once per beat |

**The choice letter** stays open for 5 days. If you don't answer, you've chosen to wait.

- **Post a bounty.** It costs 1% of colony wealth, rounded to 50 silver, between 200 and 1,500. Hunters catch the nemesis 3–8 days later, and the plot ends.
- **Hunt.** A Hunt quest sends you to the nemesis's camp. The plot waits 20 days (the 15-day site plus 5). If the hunt fails or you ignore it, the nemesis returns.
- **Wait.** The nemesis comes back with a second raid, and they're guaranteed to be in it. If they survive that too, they vanish for good and the plot ends unresolved.

**Riding with the storyteller's raids.** Your storyteller keeps sending its own raids, and a nemesis can ride in one. If a raid from the nemesis's faction comes while the plot is ready for its raid beat, there's a **50%** chance the nemesis is in it. An Imperial officer counts as the Empire. The plot takes that raid as its "leads the raid" or "returns" beat. The raid letter gets a line naming them, and the plot's own narrated letter follows.

- **When the plot is ready:** the raid must be its next step, and at least the template's minimum gap (3 days) must have passed since its last beat. During the choice, the bounty letter must have been answered or have timed out. A raid never joins during a hunt.
- **An escaped raider** who killed or maimed a colonist, and has no plot yet, can turn up the same way (**35%**). That raid starts their Nemesis plot, with the raid as its hook. The 3-plot cap and the 10-day gap still apply.
- **Which raids:** only raids that attack right away (not sieges, and not raids that stage first), with 3 or more raiders. Never the mod's own raids or quest raids.
- **Limits:** at most one face per raid and one a day. A setting turns it off.

**Endings:** killed by the colony, killed by bounty hunters, killed otherwise, captured, vanished, or the feud faded. Killing the nemesis gives the protagonist a lasting good memory, and it makes the news. If the nemesis kills the protagonist, the hunt becomes revenge, carried by the heir.

### Lost Family

**Seed.** A colonist has a living relative in another faction. Parents, children and siblings are worth 0.8; more distant kin 0.5. No Lost Family plot starts before day 10.

| Beat | Option id | Weight | What happens |
| --- | --- | --- | --- |
| Hook | `Hook:LetterFrom<Kin>` | Fires alone | A letter from the relative, carried by a trader |
| Hook (again) | `Hook:AnotherLetterFrom<Kin>` | 1 | A second letter. At most 2 in all. |
| Complication | `Complication:<Kin>TakenCaptive` | 3 | A hostile faction takes the relative captive and holds them at a camp |
| Choice | `Choice:Rescue<Kin>` | 3 | A Rescue quest to the captors' camp |
| Resolution | `Resolution:<Kin>Reunited` / `Lost` | Fires alone | Freed: the relative joins the colony. Not freed: the trail goes cold. |
| Wait | `Wait` | 1 | Hold a few days, at most once per beat |

**Promotion.** If the Empire conquers the relative's settlement after the letters but before they're taken, the relative is caught in its fall. Lost Family then joins the Empire's story. If the protagonist is lost, the search passes to the heir.

### Silent Press

**Seed.** Your colony kills the reporter: by a colonist, a colony turret or trap, or by executing them as a prisoner. It never asks the director; each step follows from the last, or from your answer.

1. **Silence.** The next bulletin never arrives, and no letter explains why. You have to notice.
2. **The trader's clue.** A trader mentions the Dispatch isn't sending anyone your way anymore.
3. **The visitor's clue.** A visitor repeats a rumour that the colony murdered a journalist.
4. **The envoy.** The outlet demands reparations: 2% of colony wealth, rounded to 50 silver, between 300 and 3,000. You have 7 days to answer.

| Answer | Cost | Result |
| --- | --- | --- |
| Pay | The full price | A new reporter is assigned. Their first **2** bulletins are cold about the colony. |
| Haggle | 60% of the price, rounded to 10 | A new reporter, **3** cold bulletins, and −5 goodwill with the outlet's faction |
| Refuse (or no answer) | Nothing | A permanent blackout and −20 goodwill. A new offer to settle comes 30 days later. |

### The Awakened Empire (Royalty)

The Empire is the game-long major plot. Its acts map onto beats: Act 1 is the Hook, Act 2 the Complication and Act 3 the Choice.

**States.** Dormant → Stirring → Awakened → Ascendant or Broken.

- **Dormant** until **day 20**. That's the fixed opening hook. The awakening triggers only explain why it wakes.
- **Stirring** lasts **6–10 days**. The first rumour comes the day it starts, then one every **2–3 days**, about demands on nearby factions. Each rumour reaches you as a short letter, narrated by the model (or from a template), and in the next bulletin.
- **Awakened:** the first attack comes **7 days** after it wakes, then one every **15–30 days**.
- **Ascendant** (the reckoning score is above 0) or **Broken** (0 or below). A Broken power stops expanding.

**Awakening triggers**, weighted by how pointed the provocation is:

| Trigger | Weight | Condition |
| --- | --- | --- |
| SiteDestroyed | 4 | You destroyed an Imperial site |
| TitleRefused | 3 | A colonist renounced a Royalty title |
| ImperialColonist | 2 | A colonist has an Imperial backstory |
| Wealth | 1 | Colony wealth of 80,000 or more |
| Deadline | 1 | None of the above by the deadline (day 20) |
| ShipLaunch | Immediate | You started a ship reactor |
| Rival | Immediate | The Hollow Choir woke and attacked |

**Territory expansion** is pure rules, with no model involved:

- **Bases:** the Empire's settlements within 40 tiles of the colony, or its 3 nearest if none are that close.
- **Range:** targets within 30 tiles of a base. If none are in range, it attacks the nearest.
- **Target weight:** `1 / (1 + d/5)³ ÷ √(owner's settlements)`, times `1 + 2 / (1 + d′/5)` near its latest conquest, where d′ is the distance from that conquest. About three attacks in four land within 15 tiles, and the territory advances as a visible front.
- **Result:** repelled with a 15% chance plus 5% per settlement the owner holds (up to 6, so at most 45%), razed with a further 20% chance, and otherwise conquered.
- During the War in Heaven, the rival power's settlements weigh **3×**.

**Conquest news and liberation quests.** The day after a power takes or razes a town, you get a letter about it. It comes from your ally if you've sided with a power, or from a friendly or neutral faction if you're independent or undeclared (the town's former owner, if it isn't hostile to you). The reporter still covers it in the next bulletin too.

The same day, some conquered towns are offered back as **liberation quests**:

- **Sided with a power:** the towns your ally lost to the rival power.
- **Independent:** the towns either power took from a faction that isn't hostile to you.
- **Undeclared:** none; you only get the letters.

Each quest is a garrison site beside the town (a Reclaimed Holding, or a Choir-held town). Destroy its comms console and the town goes back to the faction it was taken from, with +15 goodwill. Only towns within **30 tiles** of the colony are offered, and at most **2** liberation quests are open at once; the rest wait their turn and lapse if the town changes hands first. An offer you don't accept expires after 4 days.

An accepted liberation counts for your side. A win counts +1 and a failure (or running out of time) counts −1:

- **Before the War in Heaven:** it counts as a job for the power plots. Sided with a power, it's a job for your ally's plot. Independent, it's a job against the plot of the power that held the town, which counts against that power's reckoning. Finished jobs count toward the 4 that end Act 2.
- **During the war:** it moves the front.

Ignoring an offer counts for nothing. Either way, a message says where it counted, and the result goes into the news.

**Act 1 — the envoy.** An envoy asks your stance: **ally**, **oppose** or **neutral**. If you don't answer within 5 days, you're neutral.

**Act 2 — expansion.** Your stance sets the jobs on offer:

| Stance | Jobs (weight) |
| --- | --- |
| Ally | Escort Imperial envoys (3); a conquest job that sabotages a target, which then falls to the Empire (2) |
| Oppose | Defend an ally by breaking an Imperial siege (3); sabotage an Imperial settlement (2) |
| Neutral | Tribute demand (2): pay, refuse (now you're opposed) or swear fealty (now you're allied) |

Act 2 ends after **5 expansions** or **4 finished jobs** (won or lost). The reckoning score is the Empire's conquests, minus its defeats, plus your wins if you're allied, or minus them if you're opposed.

**Act 3 — the reckoning.** Every letter job here has a 5-day deadline.

| Stance | Options (weight) | Outcome |
| --- | --- | --- |
| Ally | Governorship (4), only with a colonist of Knight title or higher; more escort and conquest jobs (2 each) | Accept the governorship: **Imperial victory** |
| Oppose | Storm the capital (3); force a treaty (2), only against a Broken Empire | Capital taken within 60 days: **Resistance victory**. Treaty signed: **Independence** |
| Neutral, Ascendant Empire | Final demand (3) | Submit and you're allied. Refuse or ignore it and you're at war. |
| Neutral, Broken Empire | Force a treaty (3) | Accept: **Independence**. Decline and you're at war. |

**The ship launch.** If you start a ship reactor without being allied, the Empire wakes at once and declares war. It sends a raid immediately, then another every **4 days** while the reactor runs.

### Quest templates

The model never writes quest logic or chooses its numbers.

| Template | Used by | Time limit |
| --- | --- | --- |
| Hunt target | Nemesis | The site lasts 15 days |
| Rescue | Lost Family | The site lasts 15 days |
| Deliver | Minor plots | 20 days once accepted |
| Escort | Empire / Choir (ally) | 20 days |
| Defend ally | Empire / Choir (oppose), war jobs | A siege map |
| Sabotage | Empire / Choir jobs, capital assaults | 20 days to destroy the objective (60 days to storm a capital) |
| Liberation | Conquered towns near the colony (see Territory expansion) | 4 days to accept, then 15 days to break the garrison |
| Choice letter | Every arc | Usually 5 days |

**Reward:** 60% of the storyteller's threat points, rounded to 10 silver, between 150 and 1,500. A quest's success, failure or expiry feeds back to its plot the next day. Ignoring a quest is allowed, and the plot goes on without you.

## 5. The Imperial crisis (Royalty)

If you oppose the Empire, or are neutral while it's hostile to you, it wages its own war on the colony: operations every 8 days or more, in four escalating stages. The director picks the strategy; code handles the units, tactics, placement and timing. Every threat has counterplay, and every raid except the final assault retreats after heavy losses.

### When the crisis runs

The crisis is off while any of these is true:

- The Empire is Dormant or Stirring.
- The Empire plot has ended, or reached an ending.
- The plot is still in Act 1 (the Empire hasn't marched).
- You're the Empire's ally.
- You're neutral and the Empire isn't hostile.

### The four stages

The stage is recalculated every day from the plot and is never stored, so it can't drift out of sync.

| Stage | Reached when | Base budget | New operations | Gear | Adept psylink |
| --- | --- | --- | --- | --- | --- |
| 1 Probing | Act 2 begins | 800 | ProbingRaid | Good | 3 |
| 2 Reclamation | 2 Imperial expansions, or 2 operations survived; or Act 3 against a Broken Empire | 1,800 | Breach, PsychicAssault, Retrieval | Excellent | 3–4 |
| 3 War | 4 expansions (one before the reckoning), or Act 3 against an Ascendant Empire | 3,500 | SiegeWithBombardment, Decapitation | Masterwork | 4–5 |
| 4 Finale | You're storming the capital, started a ship reactor, or refused the final demand | 6,000 | FinalAssault | Masterwork (adepts Legendary) | 5–6 |

**Two caps.** A **Broken** Empire never goes past Reclamation and fights with 60% of the budget. A neutral colony that has *only* refused tribute faces probing raids until it finishes a job against the Empire or Act 3 begins.

### The threat budget

```latex
\text{budget} = \text{base(stage)} \times \text{difficulty} \times \text{clamp}\left(\frac{\text{strength}}{1500},\ 0.3,\ 1.8\right) \times (0.6 \text{ if Broken})
```

*Difficulty* is the storyteller's threat scale times the crisis difficulty setting, clamped to 0.1–5. The crisis budget is separate from the storyteller's raid points.

**Colony strength** is calculated like this:

| Part | Points |
| --- | --- |
| Each fighter (free, able to fight, not downed) | 100 × (0.5 + gear), where gear runs 0–1 from armour ratings and weapon quality |
| Each turret or mortar, weighted by kind | 40 |
| Each colonist psylink level | 30 |
| Each 1,000 wealth | 1 |

A score of 1,500 is the reference, for example 8 fighters in fair gear with a few turrets. Wealth barely counts, so you can't dodge the crisis by staying poor.

### The operations

| Operation | Unlocks at | Weight | Cooldown | Shape |
| --- | --- | --- | --- | --- |
| ProbingRaid | Probing | 3 | none | A small force tests the defences for about 6 game hours (15,000 ticks), then pulls back. Its scouts circle the colony just outside its edge rather than assault it, and fight only what comes within about 22 cells; they note the doors they see; only what the ones who get away saw is reported (see *Scouting* below) |
| Breach | Reclamation | 2 | 10 days | Breachers use frag grenades on the walls and EMP on the turrets; the main force follows |
| PsychicAssault | Reclamation | 2 | 10 days | Psykers attack behind a Praetorian escort |
| Retrieval | Reclamation | 3 | 12 days | Only while you hold an Imperial captive or defector. A strike force drops in to free the captive, or to kill the defector. |
| SiegeWithBombardment | War | 2 | 20 days | Digs in a camp near the colony, builds it up in 5 stages and bombards |
| Decapitation | War | 1 | 20 days | Drop pods land near your leader. Never inside a fully roofed room under overhead mountain. |
| FinalAssault | Finale only | 4 | 15 days | The High Stellarch leads every arm of the Empire; it never retreats |

The director also gets one *Wait* option between operations. Captured intel can force the next operation (see Captives below).

**Two crises at once.** If you're fighting both the Empire and the Choir, they usually take turns: one waits while the other's operation is under way, and may strike the day after it ends (each still keeps its own gap and cooldowns). One operation in four lets the other power join in while it's still running, so both forces land and the colony is caught in a three-way fight. The two powers are at war with each other too, so their troops fight each other as well as you. Crisis operations skip the 2-day spacing between story beats, and the other power's raid on the map doesn't hold a crisis back. Any other attack on the colony still does.

### Siege camps

The siege planner samples spots around the colony. It scores them on staying out of your turret and mortar range while keeping you inside its own mortar range, on cover and terrain, on a line toward your known entrances, and on being hard to flank. The camp then builds in five stages. Each stage starts only once the stage before it is built, or wrecked by you:

| Camp stage | Builds | Unlocks |
| --- | --- | --- |
| 1 | Sandbag lines and tents | The camp exists |
| 2 | Mortar pits | Shelling starts |
| 3 | Herald uplink | Orbital strikes without a Herald |
| 4 | Shield emitter and psychic relay | Shells can't reach the camp; its psykers recover faster |
| 5 | Drop-pod beacon | Up to 3 reinforcement waves, a quarter day apart (15,000 ticks), splitting the reserve evenly |

- **Builders:** 35% of the force, at least 2, and at least one per mortar.
- **The camp falls apart** when fewer than half its starting builders can still work. If the force has lost less than 50%, it assaults. Otherwise it leaves.
- **Timers:** if the force hasn't all reached the camp spot after 5,000 ticks, the siege phase starts anyway, and the camp still goes up at the chosen spot. The siege attacks after 120,000 ticks (2 days) whatever state the camp is in.
- **Siege goal**, picked by the director when you have a target for it:

| Goal | Weight | Strike targeting |
| --- | --- | --- |
| `Goal:BreakWalls` | 2 | Walls and turrets ×2 |
| `Goal:Starve` | 1 | Fields, food stores and power ×3 |
| `Goal:KillLeader` | 1 | The leader in the open ×3 |

### Orbital strikes

- **A strike needs a source:** a living, conscious Herald who can see the target, or a standing uplink (in a siege camp, or an Orbital Uplink site), which can strike anywhere.
- **It's always telegraphed:** a targeting laser and a letter, then impact after the strike delay (default 8 s, 6–10 s in settings).
- **Cooldown:** 1,800 ticks (about 30 s) between strikes on a map.
- **Cap per raid:** the budget ÷ 1,200, rounded, between 1 and 6.
- **Never** within 4 cells of the last strike, under overhead mountain, or anywhere an Empire unit is in the blast.
- **Target scores:** turret 3 × value, a group of 2+ colonists 2 per colonist, power 2 × value, leader 2 × value, food 1 × value, wall 0.5 × value, plus 0.5 for each colonist nearby. With a kill box on the scouting report, also the wall to break 4 × value and known traps 1.5 × value (see *Scouting*). The siege goal multiplies these.
- **Strike type:** a single **shell** for precise targets (including the wall to break), a **salvo** for groups, walls and traps, and a **power beam** for fields and stores, but only when no ally is within its 15-cell fires.

### Captives, interrogation and intel

Imperial troops and Choir mechanitors you capture can be interrogated. **Interrogate for intel** is a prisoner mode like recruit or convert (choose one), and it's Warden work: a warden visits whenever the prisoner is due a visit, as for converting. Each session the warden lands **1–3 blows** with their fists (**2–4** blunt damage each, to the body and limbs, never the brain, eyes, ears or nose). Wardens won't question a prisoner below **60%** health ("too badly hurt to question"), so keep them fed and let the bruises heal. Mechanitors count as the Imperial rank whose secrets theirs mirror: a chorister as a Soldier, a cantor as a Herald, a choirmaster as a Psyker, the First Voice as an Officer. Every Choir mechanitor has something to tell.

| Rank (unit) | Resistance | Will | Intel items | Interrogation difficulty |
| --- | --- | --- | --- | --- |
| Soldier (Praetorian) | 35–50 | 7–9 | 1 | ×1.0 |
| Breacher | 30–45 | 6–8 | 1 | ×1.0 |
| Herald | 45–60 | 8–10 | 2 | ×0.8 |
| Psyker (Adept) | 60–80 | 11–14 | 2 | ×0.7 |
| Officer (High Stellarch) | 90–120 | 18–22 | 3 | ×0.5 |

**Break them first.** A captive only talks once broken. Each session first wears down their resistance by **3 × the warden's negotiation ability** (three times a recruiter's rate: the fists), then their will at the same rate. Once both are at 0, each session has a chance to make them talk: the warden's social impact × 0.35 × the rank's difficulty, clamped to 5–80%. A message tells you when a captive is broken. A broken captive is also ready to recruit (no resistance) or enslave (no will). Choir mechanitors resist as their Imperial rank: a chorister as a Soldier, and so on.

**Only useful intel.** A broken captive only gives up what would change something now: no forecast while one already stands or when no operation could come, no codes beyond the cap of 2, no relay or resonator while the next assault or Hum is already short, no plans once known, and no garrison unless the colony knows of one of that power's sites or the crisis stage allows one to be offered. With nothing of use to tell, wardens leave them be ("knows nothing of use right now") and they keep it for later.

| Intel | Told by | Lasts | Effect |
| --- | --- | --- | --- |
| Garrison | Soldier, Breacher | 15 days | Reveals the defender count of a known Imperial site; with none known, offers a quest to destroy a site the crisis stage allows |
| Next operation | Breacher, Soldier, Herald | 15 days (+5 days of slack) | Names the next operation and its earliest day; the crisis must use it |
| Uplink codes | Herald | 20 days | The next orbital strike fails (at most 2 stored) |
| Relay location | Psyker | Permanent | Offers a quest to destroy a Psychic Relay; the next psychic assault comes with half the adepts |
| Citadel plans | Officer | Permanent | Reveals the keep's side entrance |

The Choir's captives give the Choir's intel, one for one:

| Choir intel | Told by | Lasts | Effect |
| --- | --- | --- | --- |
| Choir garrison | Chorister, cantor, choirmaster | 15 days | Reveals the defender count of a known Choir site; with none known, offers a quest to destroy a Choir site |
| The Choir's next operation | Chorister, cantor | 15 days (+5 days of slack) | Names the Choir's next operation and its earliest day |
| Signal codes | Cantor | 20 days | The next cluster drop the Choir calls fails (at most 2 stored) |
| Resonator location | Choirmaster | Permanent | Offers a quest to destroy a Resonator; the next Hum drops one resonator fewer (at Reclamation, none: no hum, just the assault) |
| Cathedral plans | First Voice | Permanent | Reveals the side entrance into the Cathedral's heart |

**Intel quests.** A site that intel points at comes as a quest, the same one the sabotage job offers: it appears on the world map once accepted, pays the usual silver, and has 15 days to destroy its objective. The director doesn't decide it, but a won one counts as a job won against the site's power, as the sabotage job does: a win in that power's plot (toward its reckoning), a line in its history and the news; once the War in Heaven is on, it moves the front for the colony instead (if the colony has a side). A failed or ignored intel quest counts nothing. Destroying the site also counts toward the final fortress as any site does.

- **Imperial dispatches** found in a site's records room give one intel item when a colonist reads them.
- **Defectors:** a captive recruited after interrogation becomes a defector. They can star in a minor plot, and they unlock Retrieval for their power.
- **Releasing a captive** gives +5 goodwill with their power and makes its next operation 15% cheaper.
- Executing, harvesting or enslaving captives is written into the world summary, and the director may answer it harshly.

### Imperial sites

Sites are generated from hand-built rooms. Every site is seeded from its world-object ID, so the same site always generates the same map. Each one passes a reachability check from the map edge.

**Every site is a small Citadel** (Imperial and Choir alike): two rings of walls, each planned like a Citadel ring.

- **The compound** (the outer ring, 64–84 cells across: the site's grid below plus 20) holds the site's power, emplacements, optional pieces and a barracks, with the site's gates. It gets 60% of the budget and its own garrison, which holds the yard.
- **The keep** (32×32, in the middle, one gate) holds the objective room and a barracks, plus a power yard when the objective needs power. It gets 40% of the budget and its own garrison.
- **Corner nests.** Off each of the compound's four corners, two cells outside the wall, sits a 5×5 turret nest, sandbagged on its two outward sides and open towards the base: the Empire's has two mini turrets on a charged battery (no conduit runs outside the walls), the Choir's an auto charge blaster that needs no power. They belong to the garrison: shooting one raises the alarm.
- **The alarm.** Both garrisons hold their rings until the site is alarmed, then come out to fight: when a colonist steps inside the compound, or the colony damages any of the site's buildings (a wall, a door, a turret) or one of its garrison, from anywhere.
- **The shield.** A site that knocks something out (relay, uplink, resonator, spire) or holds a town has a shield piece in the compound: the Empire's shield relay, the Choir's shield resonator. While any of its buildings stands, the objective takes a tenth of the damage. The outposts have no shield.
- **Never unwinnable.** If the objective room's building didn't spawn, one is placed in the keep anyway, and the log says so.
- **Lived in.** The compound always has a **mess hall** (two tables with chairs, where the garrison eats and rests) and a **kitchen** (a fueled stove and a food shelf); the keep always has a **storeroom** (four shelves). Every room has a floor (Imperial granite tile, Choir sterile tile), and the keep's yard is paved (granite flagstone, Choir metal tile). **Walkways** (paved tile for the Empire, concrete for the Choir, up to three wide) run over open ground from the compound's gates to every room door and to the keep's gate, and on inside the keep.
- **Loot that fits.** The storeroom holds the power's stores: the Empire's silver, gold, medicine, components, plasteel and survival packs; the Choir's steel, plasteel, components (a spacer one or two), chemfuel, medicine and basic subcores. The kitchen holds simple meals and raw rice (Empire) or potatoes (Choir); an armory, if the site has one, a few of the power's guns. Bigger sites hold more (×0.5 to ×2 by budget).

| Site | Site grid | Gates | Budget | From stage | Objective | Destroying it |
| --- | --- | --- | --- | --- | --- | --- |
| Forward Outpost | 40×40 | 1 | 600–2,500 | Probing | Comms console | Cuts the Empire's eyes on the colony |
| Psychic Relay | 52×52 | 2 | 1,500–5,000 | Reclamation | Relay core | Weakens Imperial psykers for 15 days, and removes one Citadel relay |
| Orbital Uplink | 52×52 | 2 | 1,500–5,000 | Reclamation | Uplink | Stops orbital strikes for 15 days, and removes the Citadel uplink |
| Reclaimed Holding | 52×52 | 2 | 1,200–4,500 | Reclamation | Comms console | Only while the Empire holds a conquered settlement nearby. Hands it back to its people. |

Pieces' threat cost takes about 40% of a site's budget; the garrison takes the rest.

### The Citadel

Storming the capital means one large map (275×275 by default, 225–350 in settings) with three nested rings:

| Ring | Size | Budget share | Max defenders | Holds | Gate to the next ring |
| --- | --- | --- | --- | --- | --- |
| Outer works | Map size − 12 | 40% | 24 | Trench lines, up to 10 turret nests, 2–3 mortar pits, barracks; 3 gates | Breach the wall or the gatehouse |
| Courtyard | 112×112 | 35% | 22 | 2 barracks, an armory, a power yard, 2 psychic relays and 1 Herald uplink, plus turrets, mortar pits and sometimes a records room | Destroy every relay to drop the keep's shield |
| Inner keep | 46×46 | 25% | 16 | Throne room, records room, usually an archotech vault, High Stellarch and honour guard | The objective |

- **The keep's shield:** while any courtyard relay stands, keep walls and doors take only **10%** damage, and Imperial psykers inside regain psyfocus.
- **Earlier raids count:** each Psychic Relay or Orbital Uplink site you destroyed removes one relay or the uplink from the courtyard.
- **Defenders react:** when you enter a ring, defenders from the next ring inward move up to reinforce. The keep's honour guard never leaves the keep.
- **Lazy rings** (a setting) spawn a ring's defenders only when you reach it, for slower PCs.
- **The High Stellarch** escapes once by skip when badly hurt, below 40% health or downed. In the Citadel it skips to the cell in the keep farthest from your colonists; anywhere else it leaves the map and is met again later. Killing or capturing it ends the assault in your favour.

## 6. The Hollow Choir and the War in Heaven (Royalty + Biotech)

The Awakened Empire leads up to a bigger war. Its original enemy, the Hollow Choir, wakes too. Once the colony has been at war long enough, or by day 180 at the latest, the two powers turn on each other in full. Your side decides who you fight and how the game ends.

### The Hollow Choir

- An ancient mechanite power: a humanlike faction at Ultra tech, led by **mechanitors**, with mech armies. Outsiders call them the Hollow Choir; they call themselves **the Chorus**.
- It's hidden while dormant. When it wakes, its settlements appear on the world map, with relations, envoys and territory, just like the Empire.
- Its mechs hum in one voice. Colonists hear the hum before raids and while the Choir is stirring.
- The vanilla mechanoid hive is untouched and stays as wild mechs.

Its states mirror the Empire's: Dormant → Stirring (6–10 days, with rumour letters every 2–3 days) → Awakened → Ascendant or Broken. It expands by the same territory rules.

### Waking

| Power | Earliest | Deadline | Signs (weight) | Wakes at once on |
| --- | --- | --- | --- | --- |
| Empire | Day 20 (the opening hook) | Day 20 | Site destroyed (4), title refused (3), Imperial colonist (2), wealth ≥ 80,000 (1) | Ship reactor started; the Choir attacking |
| Hollow Choir | Day 30 | Day 75 | Site destroyed (4), mechanitor colonist (2), wealth ≥ 80,000 (1) | Royal Ascent accepted; the Empire attacking |

**The other power follows.** When one power wakes and starts attacking, the other wakes too, straight into Awakened with no second stirring.

### Sides

The Empire's stance becomes a colony-wide side:

| Side | Empire | Hollow Choir |
| --- | --- | --- |
| Undeclared | Neutral | Neutral |
| Empire | Ally | At war |
| Hollow Choir | At war | Ally |
| Independence | At war | At war |

If you already stand with one power, the other's envoy offers only two answers: **stay with** your ally, or **break with** it and join the envoy's power. If you don't answer, you stay. Answers apply in the order given, so the later one wins. A power that turns against you because you sided with its rival sends a letter saying so.

### One kind per side: the shuttle

- **On the Empire's side**, you can't keep **mechanitors**. An Imperial shuttle lands and asks for each one.
- **On the Choir's side**, you can't keep **psycasters**. A Choir shuttle comes for each of them.
- **If you agree,** the pawn is away for **5 days**, safe from harm, and comes back converted at the matching level. A converted mechanitor's mechs shut down where they stand, so you can dismantle them for parts.
- **If you refuse,** you become **Independent**, at war with both powers. Independents are the only colonies that can keep both kinds.
- **The demand repeats** for each new mechanitor or psycaster you gain while on that side, but never twice for the same pawn.

**Conversion levels:**

```latex
\text{psylink level} = \min\left(6,\ 1 + \left\lfloor \frac{\text{own bandwidth} - 6}{4} \right\rfloor\right) \qquad \text{bandwidth} = 6 + 4 \times (\text{level} - 1)
```

| Own bandwidth | Psylink level |
| --- | --- |
| 6–9 | 1 |
| 10–13 | 2 |
| 14–17 | 3 |
| 18–21 | 4 |
| 22–25 | 5 |
| 26+ | 6 |

*Own bandwidth* means total bandwidth minus what tuned band nodes add, since band nodes stay at the colony.

### Choir ranks

Choir ranks mirror Royal titles. Each job you finish for the Choir gives **4 favor** to the colonist who already has the most (ties go to the lowest ID), so service builds toward one person's rank.

| Rank | Favor needed |
| --- | --- |
| Listener | 0 |
| Chorister | 4 |
| Choirmaster | 12 |
| Cantor | 24 |
| Voice of the Choir | 40 |

A colonist at **Choirmaster** or above opens the First Voice's offer in Act 3: a place in the Chorus, which is **Choral victory**. That mirrors a Knight opening the Empire's governorship.

### The Choir crisis

Oppose the Choir and it comes for you exactly the way the Empire does: the same four stages, budget, gap, cooldowns and retreat rules, but with mechs and mechanitors.

| Choir operation | Mirrors | Unlocks at | Weight | Cooldown | What it does |
| --- | --- | --- | --- | --- | --- |
| ProbingSwarm | ProbingRaid | Probing | 3 | none | A light swarm tests your defences and reports back |
| TunnelBreach | Breach | Reclamation | 2 | 10 days | Tunnelers come up beside the turrets (else the walls), behind the walls where there's room inside; the line follows |
| TheHum | PsychicAssault | Reclamation | 2 | 10 days | Resonators drop 18–34 cells from the colony and hum while the mechanitors attack |
| Retrieval | Retrieval | Reclamation | 3 | 12 days | Burrows up beside a Choir captive or defector you hold |
| ClusterSiege | SiegeWithBombardment | War | 2 | 20 days | A mech cluster drops near the colony and grows into a siege |
| Burrowing | Decapitation | War | 1 | 20 days | Mechs burrow up beside your leader |
| FinalChorus | FinalAssault | Finale only | 4 | 15 days | The First Voice leads every mech of the Choir, with a boss mech, and never retreats |

**The Hum** affects every colonist within 70 cells of a standing resonator. It's refreshed every 250 ticks and lasts 600, so it fades about 10 seconds after the last resonator falls. A resonator hums for at most 2 days.

| Hum strength | Effect |
| --- | --- |
| Faint | −15% global work speed |
| Loud (severity 1.25+) | −30% global work speed, −5% consciousness |

**Burrowing** follows vanilla's tunnel: 26–30 seconds of rumble and dust before mechs break the surface, which is your warning. A constructed roof doesn't stop it.

**Cluster drops** are called by a Cantor, the Choir's Herald:

- **Cooldown:** 3,600 ticks (about a minute) between drops on a map.
- **Cap per raid:** the budget ÷ 1,800, between 1 and 4.
- **Size:** each drop is worth 35% of 1,800 points.
- **Range:** the Cantor sees 55 cells. Pods land 6–14 cells from the target, never on it, and only under open sky.

**The cluster siege** lays out the same five-stage camp as the Imperial siege. Its stages drop in by pod rather than being built, one every 18,000 ticks (all five in under 2 days), but only while a mechanitor stands within 20 cells of the camp. Kill the mechanitors and the camp stops growing.

| Cluster stage | Lands |
| --- | --- |
| 1 | Sandbag lines and shelters |
| 2 | Auto-mortars: the shelling starts |
| 3 | A signal spire: cluster drops no longer need a Cantor |
| 4 | A shield and a resonator: shells can't reach the camp, and the hum begins |
| 5 | A drop beacon: more mechs land there |

### Choir sites and the Cathedral

| Site | Site grid | Budget | From stage | Destroying it |
| --- | --- | --- | --- | --- |
| Cluster Outpost | 40×40 | 600–2,500 | Probing | Its comms console blinds the Choir to the colony |
| Resonator | 52×52 | 1,500–5,000 | Reclamation | Silences the hum for 15 days, and removes one Cathedral resonator |
| Signal Spire | 52×52 | 1,500–5,000 | Reclamation | Stops cluster drops for 15 days, and removes the Cathedral spire |
| Choir-held town | 52×52 | 1,200–4,500 | Reclamation | Hands a conquered town back to its people |

Choir sites are small Citadels too, as above: a compound and a keep, the resonator, spire and held town shielded by a shield resonator.

**The Cathedral** is the Choir's capital. It uses the Citadel's generator and rules, with three rings: **outer works**, **cloister** and **sanctum**. The cloister's resonator chambers shield the sanctum the way the courtyard relays shield the keep. The First Voice waits in the sanctum. The capital becomes the Cathedral once the Choir crisis reaches War or the Finale and the Choir is hostile.

### The War in Heaven

**When it starts.** Both powers must be awake, neither's story finished, and the colony at war with at least one of them. Each day there's a chance it starts:

```latex
\text{daily odds} = \min\left(10\%,\ 5\% \times \frac{\text{war days} - 10}{60} \times \text{steepness} \times \text{intensity}\right)
```

The odds are 0 for the first 10 days of the colony's war. They reach 5% a day at 70 days, and are capped at 10%. It starts for certain on **game day 180** (adjustable from 120 to 600), or **30 days after either power's Act 3** begins, whichever comes first. In a typical game that puts it around day 85–110, as the reckoning lands.

**What changes when it starts:**

- Each power weights the other's settlements **3×** when choosing expansion targets. They take each other's towns, and every result is news.
- Each crisis sends only **80%** of its budget at the colony (the war front factor, 50–100%). The rest goes to the front.
- Taking a power's capital now **destroys** that power, instead of ending the game.
- The director hands out war jobs.

**War jobs.** Every job you win moves the *front* +1; every job you lose moves it −1.

| Your side | Jobs (weight) |
| --- | --- |
| Empire or Choir | Defend the front (3), strike the rival (2), escort a convoy (2), sabotage the rival's war machine (1); at front +3 or higher, the **final push** on the rival's capital (4) |
| Empire or Choir, rival destroyed | The victory offer (3) |
| Independent | Strike the Empire (2), sabotage the Empire (1), strike the Choir (2), sabotage the Choir (1); once one is destroyed, its rival's treaty offer (3) |
| Undeclared but at war | Strike and sabotage jobs against whichever power you oppose |

Each job is a Defend Ally, Escort or Sabotage quest. Letter jobs have 5 days to answer.

### Endings

| Ending | How |
| --- | --- |
| **Imperial victory** | On the Empire's side, destroy the Choir (or, without a war, accept the governorship with a Knight-titled colonist) |
| **Choral victory** | On the Choir's side, destroy the Empire, then accept the First Voice's offer |
| **Independence** | Destroy one power's capital, then sign the other's treaty (or, with only the Empire, force a treaty on a Broken Empire) |
| **Total independence** | Refuse the treaty, then destroy the second power too: a harder victory with its own epilogue |
| **Resistance victory** | Only when the Empire runs alone (no Biotech, the Choir switched off, or the Choir still asleep): take the Imperial capital |
| **The Choir silenced** | The Choir's mirror of Resistance: take the Cathedral while the Empire isn't awake. It's rare, because the Choir needs Royalty and the Empire wakes on day 20. |

Every ending has its own victory screen and a model-written epilogue that names the colonists who mattered.

**If the colony falls** (no free colonist is left, and vanilla's game over letter comes), the story ends too. The mod
works out what brought it down: the Empire, the Hollow Choir (including the last colonists being converted), the
colony's nemesis, another faction's raid, the last colonists carried off, or the rim itself (hunger, cold, heat,
disease, animals, a mental break, an accident). A letter follows with the colony's **eulogy**, written by the model
(or the template) and naming the colonists who mattered. If you take vanilla's new wanderers, their story is the
colony's second book.

**The chronicle.** For the video feature, the mod keeps a log of the colony's story as it's played, in your save data
folder under `RimChronicles/chronicle/<colony>/chronicle.jsonl`: founding and the colonists (with how they look),
plot letters and answers, the director's decisions, the powers' news, bulletins, field reports, deaths, captures,
departures, the colony's size each quadrum, and how each book ended. It's text only, a few KB a day, written in the
background. If you load an earlier save, whatever happened after it moves to `abandoned/` and stays out of videos.
When a book of the story ends, `sealed.json` beside it records the ending card, the memorial and the epilogue or eulogy.

**Export for video** (the button at the top of the Chronicle tab) writes a video package to
`RimChronicles/video/<colony>-day<N>/` in the save data folder, at any time: after an ending, or mid-game as "the story
so far". Its `README.txt` gives three ways to use it: hand it to Claude or ChatGPT (`BRIEF.md` tells the AI what to
do), render it yourself from the Rim Chronicles repository, or send it to Rim Chronicles News on YouTube (read
`TERMS.txt` and fill in `submission.json`; or use **Send to RCN…** beside the export button, which shows the terms,
takes your credit name and reply email, and zips the package ready to email). The package also has a ready shot list (`manifest.json`, built from the
story's own words) and finished cards in `cards/`: the title, the ending card, the memorial, portraits of the people
who mattered, the field reports and the credits, as SVG pictures any browser or video editor opens. The package holds
the colony's story only, nothing about you. The vanilla endings still count. A ship launch wakes the Empire, and the Royal Ascent wakes the Choir.

## 7. Troops: types, kits and numbers

Each crisis force is bought from its operation's mix with the threat budget. Every unit costs its pawn kind's combat power. Units are added one at a time, always the kind furthest below its share, until the budget runs out. A raid is never smaller than **2** units or larger than **40**.

### Imperial units

| Unit | Combat power | Kit | Skills | Resistance / will | Job |
| --- | --- | --- | --- | --- | --- |
| Praetorian | 150 | Cataphract armour and helmet, synthread underlayer; heavy or spacer gun | Shooting 8–13; never Brawler | 35–50 / 7–9 | Line troops; escorts Heralds and psykers |
| Herald | 90 | Imperial trooper gear and an orbital targeter | Shooting 6–11 | 45–60 / 8–10 | Calls orbital strikes. Not a psyker. A priority target. |
| Breacher | 110 | Power armour and helmet; Imperial frag grenades and EMP grenades | Shooting 5–10, Construction 6–12 | 30–45 / 6–8 | Opens walls, knocks out turrets, digs (sapper) |
| Skip Adept | 160 | Psyfocus robe, eltex skullcap, advanced industrial gun; Knight title | — | 60–80 / 11–14 | Pulls colonists out of cover; scatters defenders |
| Control Adept | 160 | As above | — | 60–80 / 11–14 | Stuns and slows defenders, especially shooters |
| Mind Adept | 200 | As above | — | 60–80 / 11–14 | Turns clustered colonists on each other (stage 3 onward) |
| Ward Adept | 160 | As above | — | 60–80 / 11–14 | Shields, cover and painblock for its own side |
| High Stellarch | 400 | Prestige cataphract armour, a Legendary persona blade; Stellarch title | Melee 12–16, Shooting 10–14 | 90–120 / 18–22 | The finale's commander; escapes once |

### Psycast kits

Each adept gets exactly its specialty's kit, up to its psylink level. The random psycasts vanilla would grant are removed. A psyker obeys neural heat and psyfocus like yours do.

| Specialty | Psycasts (psylink level needed) |
| --- | --- |
| Skip | Chaos Skip (3), Beckon (3), Skip (4), Mass Chaos Skip (6) |
| Control | Stun (1), Burden (1), Blinding Pulse (2), Vertigo Pulse (3) |
| Mind | Berserk (5), Berserk Pulse (6) |
| Ward | Painblock (1), Chunkskip (1), Smokepop (4), Wallraise (4), Invisibility (5), Bullet Shield (6) |
| High Stellarch | The whole Skip and Ward kits, plus Farskip (5) for its one escape |

**Never granted or cast:** Neuroquake, Manhunter Pulse, Flashstorm and Entropy Dump. Non-combat psycasts (Waterskip, Solar Pinhole, the Word-of casts, Focus) have no scorer, so they're never cast.

### Scaling by stage

| Stage | Gear quality | Psyfocus at spawn | Adept psylink | Adept bionics | Praetorian bionics | Herald / Breacher bionics |
| --- | --- | --- | --- | --- | --- | --- |
| 1 Probing | Good | 60% | 3 | 0 | 0 | 0 |
| 2 Reclamation | Excellent | 70% | 3–4 | 0 | 1 | 0 |
| 3 War | Masterwork | 80% | 4–5 | 1 | 2 | 1 |
| 4 Finale | Masterwork (adepts Legendary) | 90% | 5–6 | 2 | 3 | 2 |

A psyker's psylink is never below its kit's first psycast. A Mind Adept at stage 3 is always level 5, for example. The High Stellarch is always psylink 6 with Legendary gear, 3 bionics and full psyfocus.

### Hollow Choir units

| Unit | Combat power | Mechs it commands | Kit | Job |
| --- | --- | --- | --- | --- |
| Chorister | 85 | 5 | Advanced industrial or spacer gear and gun | The ordinary mechanitor |
| Cantor | 110 | 4 | Advanced industrial or spacer gear and gun | Calls cluster drops (the Herald's mirror) |
| Choirmaster | 140 | 8 | Spacer military gear and gun, implants | Senior mechanitor |
| First Voice | 250 | 12 | Spacer military gear, Legendary gun, implants | Leader; leads the Final Chorus |

Each mechanitor takes mechs up to its command, strongest first, and any left over go to the strongest. Mechanitors fight from about **7 cells** behind their mechs' centre and never more than 20 cells from them. If an enemy comes within 7 cells they fall back 12. **Killing a mechanitor shuts down its mechs.**

### Choir mechs

| Class | Vanilla mech (combat power, from stage) |
| --- | --- |
| Light | Militor (45, 1), Scorcher (75, 1), Pikeman (110, 1), Scyther (150, 2) |
| Line | Lancer (190, 1), Legionary (150, 2), Tesseron (150, 2) |
| Heavy | Centipede Gunner (190, 2), Centipede Blaster (190, 3), Centipede Burner (190, 3), Centurion (250, 3) |
| Tunneler | Tunneler (250, 1) |
| Boss (Finale only) | War Queen (600), Diabolus (500), Apocriton (600) |

A mech entry costs the average combat power of its class at that stage. If the game lacks every kind in a class, it falls back to a lighter class: Boss → Heavy → Line → Light, and Tunneler → Line.

### Operation mixes

Shares are relative weights. *(from N)* means the entry joins only from stage N.

| Operation | Arrives with | Mix |
| --- | --- | --- |
| ProbingRaid | 50% of the budget | Praetorian 4, Breacher 1 (from 2), Ward 1 (from 2), Herald 1 (from 3) |
| Breach | 75%, plus a 25% reserve | Praetorian 6, Breacher 3, Ward 1, Skip 1, Herald 1 (from 3) |
| PsychicAssault | 75%, plus a 25% reserve | Praetorian 6, Mind 2, Control 2, Ward 1, Skip 1 |
| Retrieval | 80% | Praetorian 4, Breacher 1, Skip 1, Ward 1, Herald 1 (from 3) |
| SiegeWithBombardment | 70%, plus a 30% reserve by beacon | Praetorian 7, Breacher 1, Control 1, Ward 1, Herald 1 (from 3) |
| Decapitation | 80%, by drop pod | Praetorian 3, Skip 1, Ward 1, Control 1 |
| FinalAssault | 100%, plus the High Stellarch | Praetorian 6, Breacher 2, Herald 1, Control 1, Mind 1, Ward 1, Skip 1 |
| ProbingSwarm | 50% | Light 4, Line 1 (from 2), Chorister 1 |
| TunnelBreach | 75%, plus a 25% reserve | Tunneler 2, Line 4, Light 2, Chorister 1, Cantor 1 (from 3) |
| TheHum | 75%, plus a 25% reserve | Light 3, Line 2, Chorister 2, Choirmaster 1 (from 3), Cantor 1 |
| Choir Retrieval | 80% | Light 2, Line 2, Tunneler 1, Chorister 1 |
| ClusterSiege | 70%, plus a 30% reserve | Line 4, Light 2, Heavy 1 (from 3), Chorister 2, Cantor 1 |
| Burrowing | 80% | Line 3, Light 1, Heavy 1 (from 3), Chorister 1 |
| FinalChorus | 100%, plus the First Voice | Line 4, Heavy 2, Light 2, Boss 1, Chorister 1, Choirmaster 1, Cantor 1 |

If relay intel is active, the next psychic assault comes with half its adept weight.

### How many troops to expect

These counts come from running the mix rules at difficulty 1.0 against a reference-strength colony (score 1,500). A weak colony (factor 0.3) sees about a third as many. A very strong one (factor 1.8) sees nearly twice as many, up to the 40-unit cap. Reserves and siege waves come on top.

| Operation | Stage 1 | Stage 2 | Stage 3 | Stage 4 |
| --- | --- | --- | --- | --- |
| ProbingRaid | 2 Praetorians | 6: 4 Praetorians, 1 Breacher, 1 Ward | 13: 6 Praetorians, 3 Breachers, 2 Ward, 2 Heralds | 22: 12 Praetorians, 4 Breachers, 3 Ward, 3 Heralds |
| Breach | — | 9: 5 Praetorians, 2 Breachers, 1 Ward, 1 Skip | 19: 9 Praetorians, 4 Breachers, 2 Ward, 2 Skip, 2 Heralds | 33: 15 Praetorians, 9 Breachers, 3 Ward, 3 Skip, 3 Heralds |
| PsychicAssault | — | 8: 4 Praetorians, 2 Control, 1 Ward, 1 Skip | 16: 7 Praetorians, 3 Mind, 3 Control, 2 Ward, 1 Skip | 27: 13 Praetorians, 5 Mind, 5 Control, 2 Ward, 2 Skip |
| Retrieval | — | 10: 6 Praetorians, 2 Breachers, 1 Skip, 1 Ward | 20: 9 Praetorians, 3 Breachers, 3 Skip, 2 Ward, 3 Heralds | 34: 17 Praetorians, 5 Breachers, 4 Skip, 4 Ward, 4 Heralds |
| Siege | — | — | 17: 9 Praetorians, 2 Breachers, 2 Control, 2 Ward, 2 Heralds | 30: 17 Praetorians, 3 Breachers, 3 Control, 3 Ward, 4 Heralds |
| Decapitation | — | — | 18: 9 Praetorians, 3 Skip, 3 Ward, 3 Control | 31: 16 Praetorians, 5 Skip, 5 Ward, 5 Control |
| FinalAssault | — | — | — | 40 + Stellarch: 19 Praetorians, 6 Breachers, 3 Heralds, 3 each of Control, Mind, Ward and Skip |
| ProbingSwarm | 5: 4 light, 1 Chorister | 8: 5 light, 2 line, 1 Chorister | 16: 10 light, 3 line, 3 Choristers | 28: 18 light, 5 line, 5 Choristers |
| TunnelBreach | — | 9: 3 line, 2 tunnelers, 2 light, 2 Choristers | 17: 7 line, 3 tunnelers, 3 light, 2 Choristers, 2 Cantors | 29: 11 line, 6 tunnelers, 6 light, 3 Choristers, 3 Cantors |
| TheHum | — | 12: 4 light, 3 line, 3 Choristers, 2 Cantors | 22: 7 light, 5 line, 5 Choristers, 3 Choirmasters, 2 Cantors | 39: 13 light, 9 line, 9 Choristers, 4 Choirmasters, 4 Cantors |
| Choir Retrieval | — | 9: 3 light, 3 line, 2 tunnelers, 1 Chorister | 20: 7 light, 6 line, 3 tunnelers, 4 Choristers | 33: 11 light, 11 line, 6 tunnelers, 5 Choristers |
| ClusterSiege | — | — | 18: 7 line, 4 light, 2 heavy, 3 Choristers, 2 Cantors | 31: 13 line, 6 light, 3 heavy, 6 Choristers, 3 Cantors |
| Burrowing | — | — | 19: 10 line, 3 light, 3 heavy, 3 Choristers | 33: 16 line, 6 light, 5 heavy, 6 Choristers |
| FinalChorus | — | — | — | 33 + First Voice: 10 line, 5 heavy, 6 light, 3 bosses, 3 each of Chorister, Choirmaster and Cantor |

The stage 4 columns for the non-finale operations apply once the finale is reached and those operations are still drawn.

### Garrisons

| Place | Mix |
| --- | --- |
| Forward Outpost | Praetorian 4, Breacher 1, Herald 1 (from 3) |
| Psychic Relay | Praetorian 4, Control 1, Ward 1, Mind 1 |
| Orbital Uplink | Praetorian 5, Herald 2, Ward 1 |
| Citadel outer works | Praetorian 6, Breacher 1, Herald 1 (at most 24 defenders) |
| Citadel courtyard | Praetorian 5, Control 1, Ward 1, Herald 1 (at most 22) |
| Citadel keep | Praetorian 4, Mind 1, Skip 1, Ward 1, plus the High Stellarch (at most 16) |
| Cluster Outpost | Light 3, Line 2, Chorister 1 |
| Resonator | Line 3, Light 2, Chorister 1, Choirmaster 1 (from 3) |
| Signal Spire | Line 3, Heavy 1 (from 3), Cantor 2, Chorister 1 |
| Choir-held town | Line 4, Light 2, Heavy 1 (from 3), Chorister 2 |
| Cathedral outer works | Line 5, Light 3, Chorister 1, Cantor 1 |
| Cathedral cloister | Line 4, Heavy 2, Chorister 1, Choirmaster 1 |
| Cathedral sanctum | Boss 2 (at the Finale), Heavy 2, Choirmaster 1, plus the First Voice |
| A Cantor's cluster drop | Light 2, Line 1, Heavy 1 (from 3) |

The whole Citadel is capped near 60 defenders (24 + 22 + 16), whatever the budget.

## 8. Lord rules: how crisis forces think

In RimWorld, a *lord* is the group brain that runs a raid. It moves through *toils* (phases), switches between them on *triggers*, and gives each pawn a *duty*. Every crisis operation runs on one lord job, `LordJob_RcOperation`. Its state graph is built from the operation's profile, so the retreat rules that are unit-tested are the ones that run in game.

### Rules every operation follows

1. **No vanilla panic flee.** Vanilla raids can break and run at a random 40–70% of losses. Crisis lords switch that off (`AddFleeToil = false`). The profile's loss thresholds are the only way out, and they always end in the crisis retreat.
2. **Every operation can retreat,** except the FinalAssault and FinalChorus. A test checks that every reachable phase has a loss path to a retreat.
3. **Focus fire.** Every 250 ticks the lord picks one shared target. While a hunted pawn is up and on the map, that's the target. Otherwise it's the colonist within 45 cells of the squad who is easiest to bring down: anyone tending wounds first, then the lowest health minus half their pain. Turrets are never the focus. Each soldier shoots the focus if it's within 65 cells, or fights normally if not.
4. **Protect key units.** Adepts, Heralds and the High Stellarch each escort a Praetorian, within 5 cells, spread evenly across the Praetorians. If a guard goes down, they pick a new one within 250 ticks.
5. **Carry off the downed.** During a retreat, every 120 ticks, a free soldier within 30 cells carries a downed crisis unit off the map, but only if no standing enemy (turrets aside) is within 10 cells of the body. Captures aren't free.
6. **Pull out when the war ends.** Every 250 ticks the lord checks whether the crisis is off or over, the power isn't hostile any more, or the stage has dropped to none. If so, it retreats (the *Abandoned* trigger).
7. **Guilty on downed.** A downed crisis unit counts as an attacker for goodwill, as vanilla raiders do.

### Phases and their triggers

| Phase | Lord toil | What pawns do |
| --- | --- | --- |
| Probe / Assault / Hunt | `LordToil_RcAssault` | The `RimChronicles_Assault` duty, with escorts for key units |
| Breach | Vanilla `LordToil_AssaultColonyBreaching` | Breachers cut a path through the walls and the rest follow |
| Regroup | `LordToil_DefendPoint` (staging point, 8-cell radius) | Fall back to where they came in and hold |
| Travel | `LordToil_RcTravel` | Walk to the siege or cluster camp spot under the `RimChronicles_Travel` duty; never leave the map |
| Siege | `LordToil_RcSiege` / `LordToil_RcClusterSiege` | Build or hold the camp, man the mortars, defend it |
| Retrieve | `LordToil_RcRetrieve` | Go for the held captive or defector |
| Retreat | `LordToil_RcRetreat` (exit map, jogging; when walled in with no way to the edge, the whole force digs toward one shared exit) | Leave, carrying off the downed |

| Trigger | Fires when |
| --- | --- |
| LossesOver *x* | That share of the force is dead, downed or fled |
| TimeUp *n* | *n* ticks have passed in the phase |
| TargetDown | The hunted pawn is dead, downed, off the map, or back on the power's side (a freed captive). A captive the colony still holds on the map isn't done, even downed or carried by a warden: the retrieval keeps coming until it frees them. Checked every 60 ticks. |
| Arrived | The force reached the camp spot |
| BuildersLost | Under half the camp's builders (or mechanitors) are still up, but the force has lost less than 50% |
| Abandoned | The crisis ended or peace was made. Checked every 250 ticks. |

### Each operation's graph

| Operation | Starts in | Moves on |
| --- | --- | --- |
| ProbingRaid / ProbingSwarm | Probe | **25%** lost, or **15,000 ticks** (6 game hours), → retreat. Each scout on its feet notes the colony's doors within **20** cells with a clear line of sight, every 250 ticks. When the operation ends, the doors seen by scouts who got off the map alive (or were carried off) become the power's report, nearest its entry point first (up to 6). |
| Decapitation / Burrowing | Hunt | Target down, **50%** lost, or **10,000 ticks** → retreat |
| Breach, PsychicAssault, TunnelBreach, TheHum | Assault (Breach for Breach) | **40%** lost → regroup for **2,500 ticks**, then the reserve drops in by pod and the second assault begins. **60%** lost at any point after → retreat. |
| Retrieval | Retrieve | Target freed (or, for a defector, down), **50%** lost, or **10,000 ticks** (counts as repelled) → retreat |
| Siege / ClusterSiege | Travel | **40%** lost → retreat. Arrived, or **5,000 ticks** → siege. |
|  (siege phase) | Siege | **50%** lost → retreat. Builders lost while strong, or **120,000 ticks** (2 days) → assault. |
|  (after the siege) | Assault | **65%** lost → retreat |
| FinalAssault / FinalChorus | Assault | Only *Abandoned*. It fights to the end. |

**How results count.** A loss threshold counts as *repelled*, and *Abandoned* counts as *aborted*. Anything else counts as *succeeded*: a probe running out its timer, a hunt that downs its target, a retrieval that frees its captive. If the lord disappears without ending properly (everyone dead, downed or gone), it counts as repelled. Two repelled operations move the crisis from Probing to Reclamation; a probe that leaves on its timer doesn't count.

**Scouting.** A probing raid or swarm only learns what its scouts see and bring home. Its scouts walk a ring of 8 points round the colony, **10** cells beyond its edge (the 90th-percentile distance of its buildings from its centre; at least 18 cells out), starting at the point nearest where they came in, half going one way round and half the other, moving on every **1,250** ticks (about a lap and a half in the 6 hours). They never trash buildings or dig; they shoot only what comes within about 22 cells. The Choir's mechanitors keep to their posts behind the mechs. Each scout notes the doors and traps it can see (within 20 cells, with nothing blocking the view, every 250 ticks), and only what scouts who got off the map alive saw goes into the report; a downed scout carried off by a comrade counts. Kill or capture the whole probe and it learns nothing: the power keeps its older report, if it had one. A probe whose escaped scouts got close (saw a door or a trap) replaces the old report.

The report holds:

- **Doors** (up to 6, nearest the probe's entry first): a siege camp faces them.
- **Traps** (up to 40): the power's troops know them. As in vanilla, a raider who knows a trap walks around it where it can and never sets it off. Traps the scouts didn't see still work, and so does a trap moved since.
- **Kill box: yes or no.** It's a kill box when the escaped scouts saw **3 or more traps**, or when the walk from their entry to the colony's centre through the doors is at least **40 cells longer and 1.4 times as long** as the straight line (a snaking corridor).

With a kill box on the report:

- **Imperial assaults breach.** A siege's final assault, the final assault and the Breach operation's second wave use vanilla's breaching assault instead, aimed at the colony's centre along the straight line from where the troops stand: they cut through the walls rather than walk the corridor. This is decided when the operation starts. The psychic assault doesn't breach: it keeps its walk behind the Praetorians, around the traps it knows. Which operation comes is unchanged: a kill box changes how an assault is fought, not how often sieges come.
- **Siege mortars** put 60% of their shots on the kill box: half on **the wall to break** (the first colony wall on the straight line from the camp to the colony's centre), half on the known traps. Mortars scatter up to 9 cells, so this wears the area down rather than picks off single traps.
- **Orbital strikes and cluster drops** add the wall to break (score 4 × value, a precise shell; ×2 with `Goal:BreakWalls`) and the known traps (1.5 × value, worth more where traps bunch up; a salvo) to their targets. They still need a Herald, Cantor or uplink that can see the target.
- **The Choir doesn't breach**: its commander AI keeps its mechanitors back. Its cluster drops land near the traps and the wall instead.

All crisis troops also do what vanilla's smart raiders do, report or not: they know about 3 traps in 10 by chance, and keep out of your turrets' reach where they can (the avoid grid).

A letter tells you how the probe went: *Scouts got away* (or *The Choir has your doors*), *They found the kill box*, *Scouts saw nothing*, or *No scouts got away*. The director model never sees the report. Moving the doors and traps the scouts saw spoils it.

### Duties

**`RimChronicles_Assault`** is vanilla's colony assault with focus fire. In priority order, a pawn will:

1. Take combat drugs.
2. Use aggressive abilities.
3. Shoot the lord's focus, or the nearest enemy, within 65 cells (keeping targets out to 72).
4. Wreck colony things close by.
5. Wreck buildings further away.
6. Go to the nearest hostile.
7. Wreck anything inert.
8. Dig through walls (sapper), but not natural rock.

It also picks up better weapons on the way.

**`RimChronicles_Retrieve`** is for a Retrieval's soldiers. They take drugs, fight anything within 12 cells, close in on the captive, dig through walls to reach them, then fight anything within 65 cells. A soldier within **1.9 cells** of the held captive frees them. The captive rejoins the squad and leaves with it. A downed defector is kidnapped instead.

**`RimChronicles_Travel`** is a siege force's walk to its camp spot. A pawn fights anything within 12 cells, walks to the spot through any danger, goes for the nearest enemy if the way is shut, and otherwise waits near the spot. Unlike vanilla's travel duty, it never walks off the map. Any job left over from an earlier phase that would take a pawn off the map is cancelled when the next phase starts, unless that phase is the retreat.

**`RimChronicles_Command`** is a Choir mechanitor's duty. It holds within 3 cells of the spot the commander AI picks, shooting anything within 40 cells.

**Psyker casting** sits in every humanlike think tree, after mental states and before lord duties, so a crisis psyker can cast under any duty. Every **250 ticks** it scores each psycast the pawn can afford. Casts that would push heat to the limit, or cost more psyfocus than the pawn has, are skipped. Above 60% heat, a cast's score drops by up to 4. The best cast wins if it scores at least **1.5**. Otherwise the psyker holds and keeps fighting while its heat falls.

| Scorer | Psycast | Fires on |
| --- | --- | --- |
| SkipOutOfCover | Skip | The colonist in the best cover, or with the best weapon, sent next to 2+ Praetorians |
| SkipAllyOutOfMelee | Skip | An ally losing a melee (2+ enemies on it, or 1 while badly hurt) |
| ChaosSkipCluster | Chaos / Mass Chaos Skip | A colonist holding a chokepoint with 2 more within 4 cells |
| BeckonShooter | Beckon | A colonist shooting from cover |
| StunShooter | Stun | The colonist with the most dangerous weapon in range |
| BurdenCloser | Burden | A colonist closing on a psyker or Herald |
| PulseCluster | Vertigo, Blinding, Berserk Pulse | 3+ colonists in the radius and at most 1 ally |
| BerserkInGroup | Berserk | A colonist standing with 2+ others |
| PainblockAlly | Painblock | The most valuable ally in pain and still fighting |
| ChunkCover | Chunkskip | Cover beside an ally pinned in the open |
| WallraiseLane | Wallraise | A wall across a colony turret's firing line at an ally |
| SmokeAdvance | Smokepop | 2+ allies crossing open ground under fire |
| ShieldGroup | Bullet Shield | 3+ allies under ranged fire |
| InvisibleFlank | Invisibility | A Herald, or the adept itself, before any enemy has seen it |

A psycast with no scorer is never cast, and a scorer whose psycast is missing switches itself off with a warning.

**Breacher EMP.** Every 120 ticks, a Breacher carrying EMP grenades throws one at a colony turret within 30 cells. This runs in the think tree, so it works under the vanilla breaching duty too.

### Siege lords

- **On arrival,** the camp's first stage is placed as blueprints, and a survival meal for each soldier drops in.
- **Builders** are picked once, Praetorians and Breachers first, so psykers and Heralds stay free to fight. They get vanilla's Build duty: build, fight fires, man mortars. Fallen builders aren't replaced, and losing them is what breaks the siege.
- **Everyone else** defends the camp, within the camp radius plus 3.
- **Every 500 ticks** the camp moves to its next stage once the current one is built or wrecked.
- **Strikes:** while the siege lasts, including its assault but not the retreat, the camp's relay and beacon work and its Herald or uplink calls strikes.
- **Cluster siege:** mechanitors hold the camp under the Command duty, and mechs defend within 16 cells.

### Choir chain of command

Each mech is assigned to a mechanitor when it spawns. Every 250 ticks each mechanitor moves to a spot about 7 cells behind its mechs' centre, falling back 12 cells if an enemy comes within 7. Mechs take the Assault duty, or the Retrieve duty in a retrieval.

When a mechanitor is **killed, downed or captured**, every mech it commanded shuts down where it stands. Shut-down mechs never go feral, and any colonist can dismantle them. You get a message: *"With X down, N of the Choir's mechs fall silent."*

### Garrison lords

- **Site garrisons** (outposts, relays, uplinks, holdings, Choir sites) use vanilla's `LordJob_DefendBase` around the site centre.
- **Citadel and Cathedral rings** use `LordJob_RcGarrison`, which holds its ring with `LordToil_DefendPoint` and has no panic flee.
  - When you enter a ring, the next ring inward gets a reinforce memo, and that garrison switches to the assault toil and moves up to meet you.
  - The **keep's or sanctum's honour guard** (ring 2) never leaves.
- **The High Stellarch** is checked every 30 ticks. Once, below 40% health or when downed, it skips away for 25% psyfocus. In the Citadel it skips to the keep cell farthest from your colonists; anywhere else it leaves the map, to be met again.

### Arrival rules

- **ProbingRaid, Breach and PsychicAssault** walk in from a map edge, preferring roads.
- **Sieges and cluster sieges** walk in from the map edge nearest their camp spot.
- **Decapitation** drops pods 3–12 cells from the target, on open-sky cells only. The target is chosen in order: the ideoligion's leader, then a plot protagonist, then the highest Imperial title, then the most valuable colonist.
- **Retrieval** drops near the held captive.
- **Reserves** drop in by pod at the staging point, without punching through roofs.
- **Drop pods** never land under a roof of any kind, so never inside a room under overhead mountain.
- **Burrowing** mechs can come up under a constructed roof, after 26–30 seconds of warning.

## 9. Locations and map generation

Every site, siege camp, Citadel and Cathedral is assembled by code from a library of hand-built pieces. The model never draws a map. Each site's seed comes from its world-object ID, so a site always regenerates the same way.

### Pieces

A piece is a small hand-built chunk: a room, an emplacement or a cover line. Pieces rotate in 90° steps, and their door sides rotate with them. Materials are chosen when the piece is stamped. A piece can be stamped instantly (sites) or as blueprints for pawns to build (Imperial sieges).

| Piece | Size | Tags |
| --- | --- | --- |
| Sandbag line | 5×1 | Cover, Line |
| Sandbag corner | 3×3 | Cover, Corner |
| Mortar pit | 5×5 | Emplacement, Artillery |
| Turret nest | 5×5 | Emplacement, Turret |
| Barracks | 7×6 | Room, Barracks |
| Siege uplink | 5×3 | Uplink |
| Shield relay | 5×3 | Relay, Shield |
| Drop beacon | 3×3 | Beacon |
| Command room | 9×7 | Room, CommsRoom |
| Relay chamber | 7×7 | Room, RelayChamber |
| Uplink station | 9×7 | Room, UplinkStation |
| Power yard | 7×6 | Power |
| Armory | 7×6 | Room, Armory |
| Records room | 7×6 | Room, Records (holds Imperial dispatches) |
| Throne room | 11×9 | Room, Throne |
| Archotech vault | 7×6 | Room, Vault, Sealed (breach-only entry) |

The Choir has 8 pieces of its own: cluster nest (5×5), cluster mortar (5×5), cluster spire (5×3), cluster shield resonator (5×3), cluster beacon (3×3), resonator chamber (7×7), spire station (9×7) and sanctum (11×9).

### How a site is built

0. **Split into two rings:** the compound around a 32×32 hole, and the keep in it. Each ring goes through the steps below on its own.
1. **Partition** the area into room slots, with 2-cell lanes between them and a 2-cell margin.
2. **Place the objective** room deepest from the gates.
3. **Fill the required pieces,** then optional pieces by weight, up to each one's maximum, within the piece share of the budget.
4. **Wrap** everything in walls, with gates on one side.
5. **Populate** the garrison from the archetype's mix with the rest of the budget.
6. **Validate.** If a check fails, try the next seed. After **5** failures, use a known-good fixed layout and log it, with the first seed's problems and the piece tags loaded.

**Validators:**

- **Reachability:** a path from the map edge to the objective.
- **Power:** every powered piece connects to a generator.
- **No sealed rooms,** except pieces tagged Sealed.
- **Budget:** the site's threat cost stays inside the archetype's range.
- **Sites** are checked ring by ring, then together: the keep sits in the compound's hole, the objective room is reachable from the edge through both rings' gates, and a shielded site has its shield piece, reachable too.
- **The Citadel and Cathedral** are checked ring by ring. The throne room and every courtyard relay must be reachable from the edge, and the rings must nest without overlapping.

### How sites reach the world map

- The director offers `Site:*` options when a plot creates a site. A second, optional call fills in flavour only: the name, a lore line for the news, and an optional special room.
- **Psychic Relay** sites can also be revealed by Psyker intel. A Garrison intel item reports a known site's defender count.
- **Reclaimed Holdings** and **Choir-held towns** appear only while the power holds a settlement it conquered near you. Destroying the comms console returns it to the faction it was taken from.
- **The capital** becomes the Citadel or Cathedral map when you storm it, during the Storm the Capital job or a war's final push.

### Siege camp layout

The camp is a sandbag line facing the colony, with lines on both flanks and tents behind. The mortar pits, uplink, shield relay and beacon are laid out in later stages (see section 5). The Choir's cluster camp uses the same layout with its own pieces, which drop in by pod instead of being built.

## 10. Dev Mode, saves and troubleshooting

Turn on **Development mode**. Every action below is in the debug menu under the **Rim Chronicles** category.

### Dev Mode actions

| Area | Actions |
| --- | --- |
| News | Force bulletin; Show news log; Show news desk; Reporter: offer hosting now, show field reports, kill (raiders), kill (by colony), replacement now; Dump world snapshot |
| Plots | Show plots; Plot: advance beat, director log, check beat spacing, kill protagonist (by nemesis), kill protagonist (other) |
| Minor arcs | Nemesis: force seed, show grudges; Lost Family: force seed; Silent Press: silence the reporter, advance |
| Quests | Quest: Hunt, Rescue, Deliver, Escort, Defend ally, Sabotage, Choice letter (each as a test); test (oldest plot); show links |
| Empire | Empire: show state, trigger awakening, end stirring now, expansion tick, set stance, promote a minor plot, reach an ending |
| Imperial crisis | Crisis: show state, decide now, fire operation, fire siege with goal, ask director for a siege goal, ask director for a site, call orbital strike, strike state, show siege scoring, show scouting report (both powers: doors, traps, kill box, the wall to break), report a kill box (Empire) |
| Crisis units | Crisis: spawn unit, spawn psyker squad, spawn captive, spawn High Stellarch, Stellarch state, check units, check psycasts, psyker report, psyker debug on/off, grant intel |
| Crisis maps | Crisis: generate site, batch sites, generate Citadel, batch Citadels, Citadel state, stamp piece, stamp piece as Imperial blueprints, turn pieces, check pieces |
| Hollow Choir | Hollow Choir: show, create faction, trigger stirring, wake now, expand now, raid (1,500 points), grant rank favor, react to the Royal Ascent |
| Choir crisis | Choir crisis: show state, decide now, fire operation, fire cluster siege with goal, show cluster siege scoring, report a kill box, call cluster drop, drop a resonator, spawn unit, First Voice state, generate Cathedral |
| Liberations | Liberations: show, tell and offer now (today's conquests too) |
| Storyteller raids | Faces: show candidates, next raid brings a face (then fire a raid with vanilla's incident tools) |
| War in Heaven | War in Heaven: show, show allegiance, set side, start now, move the front, destroy a power, reach an ending, send a summons now, return the summoned colonist now, convert the selected colonist |
| Video endings | Video: show endings, record an ending card (any of the 21; no effect on the game), make the colony fall (by each cause, through vanilla's real game over), write the eulogy again, write the chronicle now, export for video, clear endings. Endings reached from Dev Mode, or with god mode on, are marked (dev) |
| Testing | Spawn test squad (6 veterans, 1 psycaster); Dev: fail next daily step, daily step failures |

In the settings, **Record director cases** (Dev Mode only) saves every director decision as a training case.

### Saves

- One game component saves all plot state, generated text, the director's decision log, the news archive, both crises and the War in Heaven.
- Generated text is saved once and never regenerated on load. A bulletin that was written but not yet delivered is saved too.
- Loading tolerates missing or null data, so the mod can be added to a running save. Back up first all the same.
- Settings are saved in RimWorld's `Config` folder, and that's where an API key ends up, in plain text.

### Compatibility

- The mod adds a layer on top of your storyteller and doesn't replace it. Vanilla raids from other factions are untouched.
- Without Royalty, there's no Empire, crisis, Choir or War in Heaven. Without Biotech, the Empire's story runs alone and ends in Imperial victory, Resistance or Independence.
- The crisis uses vanilla Royalty psycasts only. Support for Vanilla Psycasts Expanded is planned for a later version.
- The vanilla mechanoid hive stays as wild mechs; the Choir is a separate faction.
- Every engine call goes through one adapter layer that's checked against the 1.7 source. An update to the 1.7 beta should touch only that layer.

### Troubleshooting

| Symptom | Likely cause | Fix |
| --- | --- | --- |
| "Rim Chronicles couldn't reach the narration model" | Ollama isn't running, the address is wrong, or the model isn't pulled | Start Ollama, check `http://localhost:11434/`, press **Download model**, then **Test connection** |
| Letters read like templates | Tier is Off, the model failed its checks twice, or the server is down | Check the tier and the connection; template text is the intended fallback |
| A plot never moves | The pacing gate is closed: an active threat, desperate mood, half the colony in a break, or a beat in the last 2 days | Run **Show plots** to see the gate's reason |
| No crisis raids | Allied with the Empire, Act 1 not finished, Empire dormant, the crisis gap or a cooldown, or a Broken Empire capped at Reclamation | Run **Crisis: show state**, which says why |
| The news stopped with no letter | Your colony killed the reporter, so Silent Press has started | Wait for the clues and the envoy, or pay the reparations |
| The fine-tuned director never picks crisis or war options | That model wasn't trained on them, so they fall back to weighted chance | Use `rimchron-director-e4b`, or a prompted model |
| The Citadel map stutters | A large map with up to 60 defenders | Lower the Citadel map size, or turn on lazy rings |
