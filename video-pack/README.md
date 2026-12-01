# Rim Chronicles video pack

Turns a **video package** from the mod (the **Export for video** button in the game's Chronicle tab) into an MP4:
the colony's story told with RimWorld-like cards, the in-game outlet's news desk, captions and a lofi music bed.
This is "way 2" in the package's `README.txt`. Way 1 is giving the package to an AI (`BRIEF.md`); way 3 is sending it
to Rim Chronicles News.

## Run it

You need [Node.js 22](https://nodejs.org) and this repository.

```bash
cd video-pack
npm install
npm run make -- "<path to the package folder>"     # check, music, render: <package>/<title>.mp4
```

The package folder is in your RimWorld save data folder, under `RimChronicles/video/<colony>-day<N>/`. A render takes
a few minutes on a fast PC (about 15 on 2 cores).

| Command | What it does |
| --- | --- |
| `npm run check -- <package>` | Checks the shot list (`manifest.json`) against the story: every id found, every shot the right length, the voice rules, and no name or number the story doesn't have |
| `npm run make -- <package>` | Check, make the music, render the MP4 into the package (`--out <file>` to put it elsewhere) |
| `npm run stills -- <package>` | One PNG per shot in `<package>/stills/`, to look at the video without rendering it |
| `npm run cards -- <package>` | The package's SVG cards as PNG in `<package>/cards/png/`, for editors that don't take SVG |
| `npm run studio` | Live preview of the package last used (`npm run use -- <package>` first; with no package, the sample in `sample/`) |
| `npm run lines` | Writes `input/lines.json`: every line the video speaks, for a voice tool |

## Change the video

Edit the package's `manifest.json`, the shot list, and run `make` again. The shot list's rules are in the package's
`manifest.schema.json`. Or ask an AI to do it with the package's `BRIEF.md`. Keep to the story: `check` fails names
and words the chronicle doesn't have.

## Voices

The video is captions only by default. To add voices, use any text-to-speech you like:

1. `npm run lines` writes `input/lines.json`, every line with its id, voice (`narrator` or `news`) and text.
2. Make one WAV per line, and write `public/voice/voice.json`:
   `{ "lines": { "<id>": { "file": "voice/<id>.wav", "seconds": 3.2 } } }`.
3. Run `make` again. Shots stretch to fit the recorded lines, and the music dips under them.

`training/voice/` in this repository is one way to do it (Chatterbox, cloning a short clip of a voice). Use only a
voice you have the right to use. No voice or voice model is included here: the voice on Rim Chronicles News videos
stays with the channel.

## The look

Self-made videos use the game's own outlet (the Rim Dispatch) and its correspondent. The Rim Chronicles News desk and
its anchor are for videos the channel hosts (`check` refuses `"brand": "rcn"`).

The map (`empire_map`) is drawn for each colony when the video renders (`src/worldmap.js`): the colony in the middle,
the powers' capitals and towns at the bearings the chronicle logged, terrain seeded by the colony and coloured by its
home biome. `npm test` checks the layout.

The ending card's scene comes from the mod's `Video/Cards/scenes.json` and `layers/`, the same as the package's SVG
cards. Fonts (Anton, Fira Sans, Anonymous Pro) are bundled through Fontsource; the music is synthesized in Node
(`scripts/lofi.mjs`), so there are no samples to license.

## Files

| Path | What |
| --- | --- |
| `src/templates/` | One React component per shot template (the list is in `manifest.schema.json`) |
| `src/data.js` | Reads an export; also accepts the older demo format |
| `src/timing.js`, `src/reveal.js` | When each line is spoken and each letter lands; shared by the video and the music |
| `scripts/` | `use`, `validate`, `make`, `stills`, `cards`, `make-audio`, `export-lines` |
| `sample/` | A small package (a colony that falls to the Empire), used when no package is given |

A package for every ending card, to test the templates against: `dotnet run --project harness/RimChronicles.Eval -- video-gen`
from the repository root writes them to `results/video/seed-1/<card>/` (synthetic stories, built the same way as Export
for video).
| `input/` | The package in use (git-ignored) |
