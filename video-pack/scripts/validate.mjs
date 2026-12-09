// Checks the shot manifest against the chronicle export (spec §7). Exit code 1 on any failure.
import { readFileSync } from 'node:fs';
import { dirname, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';
import { makeData } from '../src/data.js';
import { allLines, TAIL, timeShot, totalSeconds } from '../src/timing.js';
import { readVoice } from './voice-file.mjs';

const root = resolve(dirname(fileURLToPath(import.meta.url)), '..');
const manifestPath = resolve(process.argv[2] ? process.cwd() : root, process.argv[2] || 'input/manifest.json');
const manifest = JSON.parse(readFileSync(manifestPath, 'utf8'));
const chronicle = JSON.parse(readFileSync(resolve(dirname(manifestPath), manifest.chronicle), 'utf8'));
const data = makeData(chronicle);
const voice = readVoice(root);
let voicedLines = 0, allLinesCount = 0;
const stretched = [];

const TEMPLATES = {
  news_bulletin: { min: 6, max: 18, ids: ['bulletin'] },
  title_card: { min: 4, max: 8, ids: [] },
  colony_card: { min: 6, max: 14, ids: ['event'] },
  empire_map: { min: 6, max: 14, ids: ['events'] },
  event_timeline: { min: 6, max: 16, ids: ['events'] },
  battle_report: { min: 7, max: 14, ids: ['events'] },
  letter_card: { min: 6, max: 12, ids: ['event', 'pawn'] },
  pawn_tribute: { min: 5, max: 10, ids: ['pawn'] },
  ending_card: { min: 15, max: 45, ids: [] },
  memorial_roll: { min: 5, max: 12, ids: ['pawns'] },
  credits: { min: 3, max: 8, ids: [] },
  plot_handoff: { min: 5, max: 10, ids: ['event'] },
  field_report: { min: 6, max: 16, ids: ['report'] },
  quote_card: { min: 4, max: 10, ids: ['source'] },
  last_bulletin: { min: 6, max: 14, ids: [] },
};
// The correspondent's templates: always the news voice.
const NEWS = new Set(['news_bulletin', 'field_report', 'last_bulletin']);

const errors = [];
const warn = [];
const fail = (i, msg) => errors.push(`shot ${i + 1} (${manifest.shots[i]?.template}): ${msg}`);

if (manifest.manifest_version !== 1) errors.push('manifest_version must be 1');
// Self-made videos are the in-game outlet's (R1): the RCN desk is only for videos Rim Chronicles News hosts.
if ((manifest.brand ?? 'dispatch') === 'rcn' && process.env.RCN_HOSTED !== '1') errors.push('brand "rcn" is only for videos Rim Chronicles News hosts; use "dispatch"');
if (!['dispatch', 'rcn', undefined].includes(manifest.brand)) errors.push('brand must be dispatch or rcn');
if (!['16:9', '9:16'].includes(manifest.format)) errors.push('format must be 16:9 or 9:16');

// Text the narration may draw on: every string in the chronicle.
const corpus = JSON.stringify(chronicle);
const allowedWords = new Set(corpus.match(/[A-Za-z][A-Za-z'-]*/g));
const numbers = new Set(corpus.match(/\d+/g));

let otherNewsLines = 0;
manifest.shots.forEach((shot, i) => {
  const t = TEMPLATES[shot.template];
  if (!t) return fail(i, `unknown template "${shot.template}"`);
  if (typeof shot.duration !== 'number' || shot.duration < t.min || shot.duration > t.max)
    fail(i, `duration ${shot.duration}s outside ${t.min}–${t.max}s`);
  const s = shot.slots || {};
  for (const key of t.ids) {
    const v = s[key];
    if (v == null) { fail(i, `missing slot "${key}"`); continue; }
    for (const id of [].concat(v)) {
      const e = data.byId[id];
      if (!e) fail(i, `${key}: no entry "${id}" in the chronicle`);
      else if (e.abandoned) fail(i, `${key}: "${id}" is on an abandoned timeline`);
    }
  }
  for (const key of ['appearance', 'events', 'history']) {
    for (const id of [].concat(s[key] ?? [])) if (key !== 'history' && !data.byId[id]) fail(i, `${key}: no entry "${id}" in the chronicle`);
  }
  if (shot.template === 'ending_card') {
    if (s.card && s.card !== data.header.card) fail(i, `card "${s.card}" isn't the chronicle's ending (${data.header.card})`);
    if (s.read_aloud && !data.resolve(s.epilogue || 'sealed.epilogue')?.text) fail(i, 'epilogue not found');
  }
  if (shot.template === 'battle_report' && !(s.events || []).some((id) => data.byId[id]?.battle))
    fail(i, 'none of its events is a battle (an entry with "battle"); use event_timeline instead');
  if (shot.template === 'quote_card' && s.quote && !corpus.includes(s.quote)) fail(i, 'the quote is not word for word in the chronicle');

  // Voice rules: the correspondent's templates are always news; at most one other news line in the whole video.
  if (NEWS.has(shot.template) && s.voice && s.voice !== 'news') fail(i, `${shot.template} must use the news voice`);
  if (!NEWS.has(shot.template) && s.voice === 'news') otherNewsLines += (s.narration || []).length;
  if (s.voice && !['narrator', 'news'].includes(s.voice)) fail(i, `voice must be narrator or news, not ${s.voice}`);

  // Lines must fit in the shot.
  const lines = timeShot(shot, data, voice);
  allLinesCount += lines.length;
  voicedLines += lines.filter((l) => l.audio).length;
  // A shot stretches to fit its lines (src/timing.js), so an overrun is a note, not a failure.
  const last = lines[lines.length - 1];
  if (last && last.end > shot.duration - TAIL)
    stretched.push(`shot ${i + 1} (${shot.template}) ${shot.duration}s -> ${(Math.ceil((last.end + TAIL) * 10) / 10).toFixed(1)}s`);

  // Invented facts: words and numbers in the narration and captions that the chronicle never uses.
  const said = [...(s.narration || []), s.caption, s.title, s.subtitle].filter(Boolean);
  for (const text of said) {
    // A capital at the start of a sentence isn't a name; any other capitalised word must be in the chronicle.
    const firsts = new Set((text.match(/(?:^|[.!?]\s+)([A-Za-z][A-Za-z'-]*)/g) || []).map((m) => m.replace(/^[.!?\s]+/, '')));
    for (const w of text.match(/[A-Za-z][A-Za-z'-]*/g) || []) {
      const proper = /^[A-Z]/.test(w) && !firsts.has(w) && !/^(It|The|Then|First|On|By|Both|Twice|A|And|Held|Brought|Made|In|At|Of)$/.test(w);
      if (proper && !allowedWords.has(w) && !allowedWords.has(w.replace(/'s$/, '')))
        fail(i, `"${w}" is not in the chronicle (invented name?)`);
    }
    for (const n of text.match(/\d+/g) || []) if (!numbers.has(n)) warn.push(`shot ${i + 1}: number ${n} isn't in the chronicle; check it is derived (e.g. a span of years)`);
  }
});
if (otherNewsLines > 1) errors.push(`the news voice has ${otherNewsLines} lines outside bulletins (at most 1)`);

const planned = totalSeconds(manifest);
const total = totalSeconds(manifest, data, voice);
const [lo, hi] = manifest.duration_range || [60, 180];
if (planned < lo || planned > hi) errors.push(`total ${planned}s outside ${lo}–${hi}s`);
else if (total > hi) warn.push(`with the recorded lines the video runs ${total.toFixed(0)}s, past the ${hi}s aim`);

// lines.json (the voice tool's script) must match what the manifest speaks.
const linesFile = resolve(dirname(manifestPath), 'lines.json');
const sig = (ls) => ls.map((l) => `${l.id}:${l.speaker}`).join();
const want = sig(allLines(manifest, data));
let have = '';
try { have = sig(JSON.parse(readFileSync(linesFile, 'utf8')).lines); } catch { /* missing */ }
if (voice && have !== want) warn.push('lines.json is out of date: run `npm run lines` before voicing');

for (const w of warn) console.log(`warn  ${w}`);
if (errors.length) {
  for (const e of errors) console.log(`FAIL  ${e}`);
  console.log(`\n${errors.length} problem(s); fix the manifest before rendering.`);
  process.exit(1);
}
console.log(`OK  ${manifest.shots.length} shots, ${total.toFixed(0)}s, every id found, voice rules hold.`);
if (stretched.length) console.log(`    Stretched to fit their lines: ${stretched.join('; ')}.`);
console.log(voice ? `    ${voicedLines} of ${allLinesCount} lines have audio (public/voice/voice.json); the rest are subtitles only.` : '    No voice audio (public/voice/voice.json): subtitles only.');
