// One still per shot (its middle frame), to look at a package's video without rendering it all.
//   npm run stills -- <package folder> [--out <folder>]
import { mkdirSync } from 'node:fs';
import { dirname, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';
import { bundle } from '@remotion/bundler';
import { renderStill, selectComposition } from '@remotion/renderer';
import { makeData } from '../src/data.js';
import { timeline } from '../src/timing.js';
import { usePackage } from './use.mjs';
import { readFileSync } from 'node:fs';

const root = resolve(dirname(fileURLToPath(import.meta.url)), '..');
const args = process.argv.slice(2);
const outAt = args.indexOf('--out');
const folder = args.find((a, i) => !a.startsWith('--') && (outAt < 0 || i !== outAt + 1));
const { pkg } = usePackage(folder);
const out = outAt >= 0 ? resolve(args[outAt + 1]) : resolve(pkg, 'stills');
mkdirSync(out, { recursive: true });

const manifest = JSON.parse(readFileSync(resolve(root, 'input', 'manifest.json'), 'utf8'));
const chronicle = JSON.parse(readFileSync(resolve(root, 'input', 'chronicle-export.json'), 'utf8'));
const tl = timeline(manifest, makeData(chronicle), null);
const serveUrl = await bundle({ entryPoint: resolve(root, 'src', 'index.js') });
const composition = await selectComposition({ serveUrl, id: 'Epilogue' });
for (const s of tl) {
  const frame = Math.round(((s.start + s.end) / 2) * manifest.fps);
  const file = resolve(out, `shot-${String(s.index + 1).padStart(2, '0')}-${s.shot.template}.png`);
  await renderStill({ composition, serveUrl, frame, output: file });
  console.log(file);
}
