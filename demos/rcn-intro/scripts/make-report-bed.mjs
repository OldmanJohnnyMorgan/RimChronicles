// Writes public/beds/<name>.wav, the music bed for src/report-<name>.json, sized to the report (with its voice, if
// any): the RCN logo slam, then the shared Rim Chronicles lofi bed (demos/shared/lofi.mjs), quiet and dipping under
// every line inside the file.
//   node scripts/make-report-bed.mjs <name> [--short]   (--short: public/beds/<name>-short.wav, for the 9:16 short)
import { existsSync, readFileSync } from 'node:fs';
import { dirname, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';
import { lofi, rcnSlam, writeWav } from '../../shared/lofi.mjs';
import { buildTimeline, shortReport } from '../src/report-timeline.mjs';

const root = resolve(dirname(fileURLToPath(import.meta.url)), '..');
const name = process.argv[2];
const short = process.argv.includes('--short');
if (!name || !existsSync(resolve(root, `src/report-${name}.json`))) {
  console.error('usage: node scripts/make-report-bed.mjs <name>   (for src/report-<name>.json)');
  process.exit(1);
}
const full = JSON.parse(readFileSync(resolve(root, `src/report-${name}.json`), 'utf8'));
const report = short ? shortReport(full) : full;
if (!report) {
  console.error(`src/report-${name}.json has no "short" list`);
  process.exit(1);
}
const out = short ? `${name}-short` : name;
const vp = resolve(root, 'public/voice/voice.json');
const tl = buildTimeline(report, existsSync(vp) ? JSON.parse(readFileSync(vp, 'utf8')) : null);
const lines = tl.segments.flatMap((s) => s.lines);
const music = lofi({ total: tl.total + 0.5, start: 3, lines });
rcnSlam(music, 0);
const peak = writeWav(resolve(root, `public/beds/${out}.wav`), music);
const voiced = lines.filter((l) => l.audio).length;
console.log(`public/beds/${out}.wav: ${(tl.total + 0.5).toFixed(1)} s lofi bed, peak ${peak.toFixed(1)} dBFS, ` +
  `dips under ${lines.length} lines (${voiced} voiced)`);
