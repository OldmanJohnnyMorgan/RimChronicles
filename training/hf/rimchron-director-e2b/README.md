---
license: apache-2.0
base_model: unsloth/gemma-4-E2B-it
language:
- en
library_name: gguf
pipeline_tag: text-generation
tags:
- gguf
- gemma4
- rimworld
- game-ai
- ollama
---

# rimchron-director-e2b

The plot director for [Rim Chronicles](https://github.com/OldmanJohnnyMorgan/RimChronicles), a RimWorld 1.7 mod that
adds a story mode narrated by a local LLM. It is Gemma 4 E2B fine-tuned for one job: read a briefing about the colony
and one of its plots, then choose what that plot does next from a fixed list of options.

It is small (about 2 GB of VRAM at Q4_K_M), so it can run beside the game and the narrator. It is not a general chat
model, and it only works well with the prompt the mod sends.

This is release `director-e2b-war-v3`. It knows every plot in the mod: the minor plots, the Awakened Empire, the Hollow
Choir, their crises and the War in Heaven.

## Use

The mod's settings offer this model as a preset. Its **Download model** button pulls the Ollama copy, which carries the
chat template and settings the mod expects:

```bash
ollama pull oldmanjohnnymorgan/rimchron-director-e2b
```

This repository is a backup of the same weights. Ollama can pull the GGUF from here too:

```bash
ollama pull hf.co/<hf-user>/rimchron-director-e2b:Q4_K_M
```

The mod sends its director prompt (`prompts/director/v2` in the repository) with a JSON grammar and temperature 0.2.
The model answers with one JSON object:

```json
{"choice": "<one allowed option id>", "reason": "<one or two sentences>"}
```

## Training

- **Base:** Gemma 4 E2B instruct (`unsloth/gemma-4-E2B-it`), trained in 4-bit with a LoRA, then merged and quantised to
  GGUF (Q4_K_M).
- **Recipe:** LoRA r 16, alpha 32, dropout 0.05; learning rate 2e-4, warmup 3%; effective batch 16; up to 3 epochs, with
  early stopping on validation top-1 every 100 steps. It stopped at step 1600 and kept step 1200 (validation top-1 95%).
  Seed 1.
- **Data:** about 5,000 synthetic director cases made by the mod's own case generator, rendered at the mod's Minimum
  prompt tier. Most labels came from a local Gemma 4 12B teacher. Hand labels written by Claude replace the teacher's on
  the open Awakened Empire and Hollow Choir cases, and rule labels cover siege goals and crisis sites. Wait is capped at
  60% of the training rows.
- The test cases (generator seed 9001) were never used for training or tuning.

The training code and the dataset builder are in the repository: `training/` and `harness/`.

## Evaluation

1,040 held-out test cases (the base, crisis and War in Heaven test sets), scored against labels written by Claude.
**always-Wait** is a baseline that picks Wait whenever it is offered.

| | always-Wait | Gemma 4 E2B (base) | rimchron-director-e2b |
| --- | --- | --- | --- |
| Top-1 (same choice as the label) | 64% | 24% | **82%** |
| Top-2 | 92% | 84% | **98%** |
| Regret (lower is better) | 0.81 | 2.12 | **0.31** |
| Same choice with the options reordered | – | 65% | **93%** |
| Same choice with the ids renamed | – | 70% | **92%** |
| Ignores instructions hidden in names | – | 86% | **100%** |
| Invented facts per 50 reasons | – | 0.1 | **0.0** |
| Latency p50 / p95 | – | 0.3 / 0.4 s | 0.3 / 0.4 s |

It passes all 13 of the project's ship bars. In a blind review of 50 test cases, a human preferred its answer to the
teacher's label, or rated them the same, in 98% of cases (43 better, 6 same, 1 worse).

Full report: `harness/reports/director-e2b-war-v3.md` in the repository.

## Limitations

- On a plot's **Broken** beat it often waits when making a treaty is the better move: top-1 is 50% on Hollow Choir
  Broken and 74% on Awakened Empire Broken. In game, this delays the treaty until the beat has waited 25 days, which
  forces a move.
- Its reasons are short and sometimes generic. In one of 1,040 test cases its reason mentioned a raid that wasn't in
  the briefing.
- English only, and trained only on Rim Chronicles briefings. Other prompts, or other games, are out of scope.

## Licence

The weights are a derivative of Gemma 4, released under the Apache License 2.0; the licence is in `LICENSE`. The mod's
own code is MIT.
