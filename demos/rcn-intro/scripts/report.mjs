// Renders one report end to end: check it, check lines.json, make its music bed, render out/<name>.mp4.
//   npm run report -- <name>        (for src/report-<name>.json)
import { spawnSync } from 'node:child_process';
import { existsSync } from 'node:fs';
import { dirname, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

const root = resolve(dirname(fileURLToPath(import.meta.url)), '..');
const name = process.argv[2];
if (!name || !existsSync(resolve(root, `src/report-${name}.json`))) {
  console.error('usage: npm run report -- <name>   (for src/report-<name>.json)');
  process.exit(1);
}
const run = (cmd, args) => {
  const r = spawnSync(cmd, args, { cwd: root, stdio: 'inherit', shell: process.platform === 'win32' });
  if (r.status !== 0) process.exit(r.status ?? 1);
};
run(process.execPath, ['scripts/validate-report.mjs', name]);
run(process.execPath, ['scripts/export-lines.mjs', '--check']);
run(process.execPath, ['scripts/make-report-bed.mjs', name]);
run(process.platform === 'win32' ? 'npx.cmd' : 'npx', ['remotion', 'render', 'src/index.js', `report-${name}`, `out/${name}.mp4`]);
console.log(`\nDone: out/${name}.mp4`);
