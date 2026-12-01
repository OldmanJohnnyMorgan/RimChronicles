// The package's SVG cards as PNG pictures (cards/png/), for video editors that don't take SVG.
//   npm run cards -- <package folder>
import { copyFileSync, mkdirSync, readdirSync, rmSync } from 'node:fs';
import { dirname, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';
import { bundle } from '@remotion/bundler';
import { renderStill, selectComposition } from '@remotion/renderer';
import { usePackage } from './use.mjs';

const root = resolve(dirname(fileURLToPath(import.meta.url)), '..');
const { pkg } = usePackage(process.argv[2]); // the bundle imports input/, so a package must be in use
const cards = resolve(pkg, 'cards');
const names = readdirSync(cards).filter((f) => f.endsWith('.svg')).sort();
// The cards are too big to pass as props (their fonts are embedded), so they're served as static files.
const served = resolve(root, 'public', 'cards');
rmSync(served, { recursive: true, force: true });
mkdirSync(served, { recursive: true });
for (const name of names) copyFileSync(resolve(cards, name), resolve(served, name));
const out = resolve(cards, 'png');
mkdirSync(out, { recursive: true });
const serveUrl = await bundle({ entryPoint: resolve(root, 'src', 'index.js') });
for (const name of names) {
  const inputProps = { name };
  const composition = await selectComposition({ serveUrl, id: 'Card', inputProps });
  const file = resolve(out, name.replace(/\.svg$/, '.png'));
  await renderStill({ composition, serveUrl, frame: 0, output: file, inputProps });
  console.log(file);
}
