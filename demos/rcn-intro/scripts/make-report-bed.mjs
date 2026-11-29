// Synthesizes public/report-bed.wav, a placeholder news bed as long as the Kotton report (with its voice, if any):
// a slam hit with a three-note chime under the logo, then a low drone and soft pulse, fading out at the end.
// Plain Node, deterministic, no ffmpeg. Replace the file with real music any time.
import { existsSync, readFileSync, writeFileSync } from 'node:fs';
import { dirname, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';
import { buildTimeline } from '../src/report-timeline.mjs';

const root = resolve(dirname(fileURLToPath(import.meta.url)), '..');
const report = JSON.parse(readFileSync(resolve(root, 'src/report-kotton-day1.json'), 'utf8'));
const vp = resolve(root, 'public/voice/voice.json');
const total = buildTimeline(report, existsSync(vp) ? JSON.parse(readFileSync(vp, 'utf8')) : null).total + 0.5;
const SR = 44100, N = Math.ceil(total * SR), out = new Float32Array(N);
let seed = 7;
const rnd = () => ((seed = (seed * 1664525 + 1013904223) >>> 0) / 4294967296);

const add = (t0, len, fn) => { const a = Math.floor(t0 * SR); for (let i = 0; i < len * SR && a + i < N; i++) out[a + i] += fn(i / SR); };
// logo slam: noise burst and low hit at the start, chime as the tagline lands
add(0, 0.6, (t) => (rnd() * 2 - 1) * Math.exp(-t * 9) * 0.35);
add(0, 2.4, (t) => (Math.sin(2 * Math.PI * 55 * t) + Math.sin(2 * Math.PI * 110 * t)) * Math.exp(-t * 1.8) * 0.45);
[76, 79, 83].forEach((m, k) => add(1.9 + k * 0.28, 1.6, (t) => Math.sin(2 * Math.PI * 440 * 2 ** ((m - 69) / 12) * t) * Math.exp(-t * 3) * 0.12));
// drone bed under the report
add(3.0, total - 3.0, (t) => {
  const env = Math.min(1, t / 2) * Math.min(1, (total - 3.0 - t) / 3);
  const trem = 0.75 + 0.25 * Math.sin(2 * Math.PI * 0.5 * t);
  return (Math.sin(2 * Math.PI * 73.42 * t) + 0.8 * Math.sin(2 * Math.PI * 110 * t) + 0.3 * Math.sin(2 * Math.PI * 146.83 * t)) * env * trem * 0.16;
});
// a soft pulse every beat (100 bpm)
for (let t = 5; t < total - 3; t += 0.6) add(t, 0.25, (u) => Math.sin(2 * Math.PI * (90 - 40 * u) * u) * Math.exp(-u * 18) * 0.12);

const buf = Buffer.alloc(44 + N * 2);
buf.write('RIFF', 0); buf.writeUInt32LE(36 + N * 2, 4); buf.write('WAVE', 8); buf.write('fmt ', 12);
buf.writeUInt32LE(16, 16); buf.writeUInt16LE(1, 20); buf.writeUInt16LE(1, 22); buf.writeUInt32LE(SR, 24);
buf.writeUInt32LE(SR * 2, 28); buf.writeUInt16LE(2, 32); buf.writeUInt16LE(16, 34); buf.write('data', 36); buf.writeUInt32LE(N * 2, 40);
for (let i = 0; i < N; i++) buf.writeInt16LE(Math.round(Math.tanh(out[i] * 1.2) * 32000), 44 + i * 2);
writeFileSync(resolve(root, 'public/report-bed.wav'), buf);
console.log(`public/report-bed.wav: ${total.toFixed(1)} s placeholder bed`);
