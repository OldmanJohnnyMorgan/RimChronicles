// Writes lines.json: every line of every report (src/report-*.json), with stable ids, for the voice tool
// (training/voice/). It is committed so the PC can voice the lines without Node.
//   --check  only say whether lines.json is up to date, and how many lines have audio (used by render:kotton)
import { existsSync, readFileSync, readdirSync, writeFileSync } from 'node:fs';
import { dirname, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';
import { reportLines } from '../src/report-timeline.mjs';

const root = resolve(dirname(fileURLToPath(import.meta.url)), '..');
const reports = readdirSync(resolve(root, 'src')).filter((f) => /^report-.*\.json$/.test(f)).sort();
const seen = new Map();
for (const f of reports)
  for (const l of reportLines(JSON.parse(readFileSync(resolve(root, 'src', f), 'utf8')))) if (!seen.has(l.id)) seen.set(l.id, l);
const lines = [...seen.values()];
const doc = JSON.stringify({ title: `RCN reports: ${reports.join(', ')}`, lines }, null, 2) + '\n';
const path = resolve(root, 'lines.json');
const voicePath = resolve(root, 'public/voice/voice.json');
const voiced = existsSync(voicePath) ? JSON.parse(readFileSync(voicePath, 'utf8')).lines : {};
const have = lines.filter((l) => voiced[l.id]).length;

if (process.argv.includes('--check')) {
  const current = existsSync(path) && readFileSync(path, 'utf8') === doc;
  console.log(current ? `lines.json is up to date: ${lines.length} lines, ${have} with audio.`
    : 'WARN lines.json is out of date: run `npm run lines`, commit it, and voice the changed lines.');
} else {
  writeFileSync(path, doc);
  console.log(`${lines.length} lines from ${reports.length} report(s) -> lines.json; ${have} already have audio.`);
}
