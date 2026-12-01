// The whole job for one package: use it, check the shot list, make the music, render the MP4 into the package.
//   npm run make -- <package folder> [--out <file.mp4>] [--check-only]
import { spawnSync } from 'node:child_process';
import { dirname, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';
import { usePackage } from './use.mjs';

const root = resolve(dirname(fileURLToPath(import.meta.url)), '..');
const args = process.argv.slice(2);
const folder = args.find((a) => !a.startsWith('--') && args[args.indexOf(a) - 1] !== '--out');
const outAt = args.indexOf('--out');
const { pkg, manifest } = usePackage(folder);
const run = (cmd, cmdArgs) => {
  const r = spawnSync(cmd, cmdArgs, { cwd: root, stdio: 'inherit' });
  if (r.status !== 0) process.exit(r.status ?? 1);
};

console.log(`Package: ${pkg}\n"${manifest.title}"`);
run(process.execPath, ['scripts/validate.mjs']);
if (args.includes('--check-only')) process.exit(0);
run(process.execPath, ['scripts/make-audio.mjs']);
const slug = manifest.title.toLowerCase().replace(/[^a-z0-9]+/g, '-').replace(/^-|-$/g, '') || 'video';
const out = outAt >= 0 ? resolve(args[outAt + 1]) : resolve(pkg, `${slug}.mp4`);
run(process.execPath, [resolve(root, 'node_modules', '@remotion', 'cli', 'remotion-cli.js'), 'render', 'src/index.js', 'Epilogue', out]);
console.log(`\nDone: ${out}`);
