# Video feature schemas (V0)

The contracts for the video feature (`../project-plan.md`). JSON Schema 2020-12. Each file carries its own version
field, and readers must accept every older version, because packages written in play-tests will be read by much later
video packs.

| File | Describes | Written by | Read by |
| --- | --- | --- | --- |
| `endings.json` | The 22 ending cards: id, group, title, what the mod records to pick it, slots, look, music | Hand (this file is the one list) | Core `VideoEnding` (tested against it), the video pack's `ending_card` |
| `chronicle-entry.schema.json` | One line of `chronicle.jsonl`, the mod's append-only story log | The mod, during play | The mod's export |
| `sealed.schema.json` | `sealed.json`: the ending, memorial and epilogue | The mod, when the credits show or the colony falls | The export |
| `chronicle-export.schema.json` | `chronicle-export.json`, the story file in a video package | Export for video | An AI, the video pack, `validate` |
| `manifest.schema.json` | `manifest.json`, the shot list | The mod (starter), an AI or the player | The video pack |
| `submission.schema.json` | `submission.json`, for RCN hosting | The player (or the Zip for RCN dialog) | RCN |
| `examples/` | A two-colonist colony that falls to the Empire on day 135: log, sealed, export, manifest and submission | Hand | Anyone checking the schemas |

## Ids

- Pawns: `pawn-<thingIDNumber>`. Factions: `faction-<loadID>`. Powers: `empire`, `choir`, and `war` for the War in
  Heaven. These stay the same for the colony's life, so entries written years apart join up.
- Entry ids are unique within a chronicle (`event-0031`, `bulletin-0017`, `report-01`). A shot list refers to entries
  by these ids only.

## Rules every writer follows

- **Text is finished.** Every `text`, `narration` and `editorial` field is the words the player saw, with names already
  filled in. The video side never fills a template.
- **Dev Mode is flagged (R4).** Any entry made by a Dev Mode action, or while god mode is on, carries `"dev": true`. A
  sealed ending reached that way has `ending.dev: true`, and its card reads "(dev)" after the title.
- **Reloads.** On load, entries with `tick` past the loaded tick move to `abandoned/`. The export never includes them.
- **Books.** A fall writes `sealed.json` with `book: 1`. If new wanderers take up the colony, entries go on with
  `book: 2`, and the next ending writes `sealed-book-2.json`. The export puts earlier books in `earlier_books`.
- **Afterword (R3).** Sealing records `afterword_from_tick`. Entries after it go in the export's `afterword`, which the
  starter manifest leaves out.
- **Brand (R1).** The export always says `"brand": "dispatch"`. Only RCN sets a manifest's brand to `rcn`.
- **Unknown is fine.** Readers skip entry types and fields they don't know.

## Differences from the demos

`demos/epilogue-video/` predates these schemas. V8 converts it:

- The demo's `empire` entries become `power` entries (they covered the Choir too).
- `header.ending` / `ending_title` become `header.card` / `card_title`, with card ids from `endings.json`.
- `ending_card` now needs a `card` slot, and manifests need a `brand`.
- New templates: `plot_handoff`, `field_report`, `quote_card` and `last_bulletin`.
