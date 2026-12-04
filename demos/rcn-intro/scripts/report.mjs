// Renders one report end to end: check it, check lines.json, make its music bed, render out/<name>.mp4.
//   npm run report -- <name>           (for src/report-<name>.json)
//   npm run report -- <name> --short   the vertical short instead: out/<name>-short.mp4
import { spawnSync } from 'node:child_process';
import { existsSync } from 'node:fs';
import { dirname, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

const root = resolve(dirname(fileURLToPath(import.meta.url)), '..');
const name = process.argv.slice(2).find((a) => !a.startsWith('--'));
const short = process.argv.includes('--short');
if (!name || !existsSync(resolve(root, `src/report-${name}.json`))) {
  console.error('usage: npm run report -- <name>   (for src/report-<name>.json)');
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
const out = `out/${name}${short ? '-short' : ''}.mp4`;
node([remotion, 'render', 'src/index.js', `${short ? 'short' : 'report'}-${name}`, out]);
console.log(`\nDone: ${out}`);
