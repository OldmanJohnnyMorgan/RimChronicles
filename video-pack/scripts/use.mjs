// Puts a video package in input/ for the video, the studio and the other scripts: its chronicle-export.json and
// manifest.json, and scene.json, the ending card's scene from the mod's Video/Cards (scenes.json and its layers).
//   node scripts/use.mjs <package folder>     (no folder: the sample package in sample/)
import { copyFileSync, existsSync, mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { dirname, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

const root = resolve(dirname(fileURLToPath(import.meta.url)), '..');
const cards = resolve(root, '..', 'Video', 'Cards');

export const usePackage = (folder) => {
  const pkg = resolve(folder || resolve(root, 'sample'));
  for (const f of ['chronicle-export.json', 'manifest.json'])
    if (!existsSync(resolve(pkg, f))) throw new Error(`${pkg} has no ${f}: is it a Rim Chronicles video package?`);
  const input = resolve(root, 'input');
  mkdirSync(input, { recursive: true });
  copyFileSync(resolve(pkg, 'chronicle-export.json'), resolve(input, 'chronicle-export.json'));
  const manifest = JSON.parse(readFileSync(resolve(pkg, 'manifest.json'), 'utf8'));
  manifest.chronicle = 'chronicle-export.json';
  writeFileSync(resolve(input, 'manifest.json'), JSON.stringify(manifest, null, 2) + '\n');
  if (existsSync(resolve(pkg, 'lines.json'))) copyFileSync(resolve(pkg, 'lines.json'), resolve(input, 'lines.json'));

  const card = JSON.parse(readFileSync(resolve(pkg, 'chronicle-export.json'), 'utf8')).header?.card;
  let scene = {};
  if (existsSync(resolve(cards, 'scenes.json'))) {
    const s = JSON.parse(readFileSync(resolve(cards, 'scenes.json'), 'utf8')).scenes[card];
    if (s) {
      const svg = s.layers.map((l) => {
        const p = resolve(cards, 'layers', `${l}.svg`);
        return existsSync(p) ? readFileSync(p, 'utf8').replaceAll('{{accent}}', s.accent) : '';
      }).join('\n');
      scene = { card, sky: s.sky, accent: s.accent, svg };
    }
  }
  writeFileSync(resolve(input, 'scene.json'), JSON.stringify(scene) + '\n');
  return { pkg, manifest };
};

if (process.argv[1] === fileURLToPath(import.meta.url)) {
  const { pkg, manifest } = usePackage(process.argv[2]);
  console.log(`Using ${pkg}: "${manifest.title}", ${manifest.shots.length} shots.`);
}
