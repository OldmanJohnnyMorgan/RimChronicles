// Writes lines.json: every line the manifest speaks, with its stable id, for the voice tool (training/voice/).
// It is committed, so the PC can voice the lines without Node. `npm run validate` says when it is out of date.
import { readFileSync, writeFileSync } from 'node:fs';
import { dirname, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';
import { makeData } from '../src/data.js';
import { allLines } from '../src/timing.js';
import { readVoice } from './voice-file.mjs';

const root = resolve(dirname(fileURLToPath(import.meta.url)), '..');
const manifest = JSON.parse(readFileSync(resolve(root, 'input', 'manifest.json'), 'utf8'));
const data = makeData(JSON.parse(readFileSync(resolve(root, 'input', manifest.chronicle), 'utf8')));
const lines = allLines(manifest, data);
writeFileSync(resolve(root, 'input', 'lines.json'), JSON.stringify({ title: manifest.title, lines }, null, 2) + '\n');
const voiced = readVoice(root)?.lines ?? {};
const byVoice = lines.reduce((a, l) => ({ ...a, [`${l.voice} (${l.speaker})`]: (a[`${l.voice} (${l.speaker})`] || 0) + 1 }), {});
const have = lines.filter((l) => voiced[l.id]).length;
console.log(`${lines.length} lines (${Object.entries(byVoice).map(([v, n]) => `${n} ${v}`).join(', ')}) -> lines.json; ${have} already have audio.`);
