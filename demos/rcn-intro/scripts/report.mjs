// Renders one report end to end: check it, check lines.json, make its music bed, render out/<name>.mp4.
//   npm run report -- <name>        (for src/report-<name>.json)
//   npm run report -- <name> --short   the 9:16 short from the report's `short` list: out/<name>-short.mp4
import { spawnSync } from 'node:child_process';
import { existsSync } from 'node:fs';
import { dirname, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

const root = resolve(dirname(fileURLToPath(import.meta.url)), '..');
const name = process.argv[2];
const short = process.argv.includes('--short');
if (!name || !existsSync(resolve(root, `src/report-${name}.json`))) {
  console.error('usage: npm run report -- <name> [--short]   (for src/report-<name>.json)');
  process.exit(1);
}
// Every step runs in Node directly, with no shell: on Windows a shell splits Node's path at "Program Files".
const node = (args) => {
  const r = spawnSync(process.execPath, args, { cwd: root, stdio: 'inherit' });
  if (r.error) { console.error(r.error.message); process.exit(1); }
  if (r.status !== 0) process.exit(r.status ?? 1);
};
const remotion = resolve(root, 'node_modules/@remotion/cli/remotion-cli.js');
if (!existsSync(remotion)) {
  console.error('Remotion isn\'t installed here: run `npm install` in demos/rcn-intro first.');
  process.exit(1);
}
node(['scripts/validate-report.mjs', name]);
node(['scripts/export-lines.mjs', '--check']);
node(['scripts/make-report-bed.mjs', name, ...(short ? ['--short'] : [])]);
const out = short ? `${name}-short` : name;
node([remotion, 'render', 'src/index.js', short ? `short-${name}` : `report-${name}`, `out/${out}.mp4`]);
console.log(`\nDone: out/${out}.mp4`);
