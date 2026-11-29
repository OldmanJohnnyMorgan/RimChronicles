// Synthesizes public/beds/<name>.wav, a placeholder bed sized to src/report-<name>.json (with its voice, if any):
//   node scripts/make-report-bed.mjs <name>
//   - the RCN slam hit and three-note chime under the logo
//   - then an original, simple lofi loop: 80 bpm with swing, electric-piano 9th chords (Dm9 G13 Cmaj9 Am7), a round
//     bass, soft kick, snare and hats, all warmed through a low-pass. No vinyl crackle: it reads as a fault.
//   - quiet: the groove sits at -30 dBFS RMS and dips another 6 dB under every line, smoothly, inside the file
// Plain Node, deterministic, no ffmpeg. Replace the file with real music any time.
import { existsSync, mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { dirname, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';
import { buildTimeline } from '../src/report-timeline.mjs';

const root = resolve(dirname(fileURLToPath(import.meta.url)), '..');
const name = process.argv[2];
if (!name || !existsSync(resolve(root, `src/report-${name}.json`))) {
  console.error(`usage: node scripts/make-report-bed.mjs <name>   (for src/report-<name>.json)`);
  process.exit(1);
}
const report = JSON.parse(readFileSync(resolve(root, `src/report-${name}.json`), 'utf8'));
const vp = resolve(root, 'public/voice/voice.json');
const tl = buildTimeline(report, existsSync(vp) ? JSON.parse(readFileSync(vp, 'utf8')) : null);
const lines = tl.segments.flatMap((s) => s.lines);
const total = tl.total + 0.5;
const SR = 44100, N = Math.ceil(total * SR);
const sting = new Float32Array(N), groove = new Float32Array(N);
let seed = 11;
const rnd = () => ((seed = (seed * 1664525 + 1013904223) >>> 0) / 4294967296);
const midi = (m) => 440 * 2 ** ((m - 69) / 12);
const add = (buf, t0, len, fn) => { const a = Math.floor(t0 * SR); for (let i = 0; i < len * SR && a + i < N; i++) if (a + i >= 0) buf[a + i] += fn(i / SR); };

// ── logo slam (unchanged look, softer) ───────────────────────────
add(sting, 0, 0.4, (t) => (rnd() * 2 - 1) * Math.exp(-t * 12) * 0.2);
add(sting, 0, 1.6, (t) => Math.sin(2 * Math.PI * 98 * t * (1 - 0.3 * Math.min(1, t * 4))) * Math.exp(-t * 2.8) * 0.45);
[76, 79, 83].forEach((m, k) => add(sting, 1.9 + k * 0.28, 1.6, (t) => Math.sin(2 * Math.PI * midi(m) * t) * Math.exp(-t * 3) * 0.09));

// ── instruments ──────────────────────────────────────────────────
// Electric piano: a sine with a little second harmonic and a quick bell partial; slow tremolo.
const ep = (t0, m, vel, len = 2.6) => {
  const f = midi(m);
  add(groove, t0, len, (t) => {
    const env = Math.min(1, t / 0.006) * Math.exp(-t * 1.1) * Math.min(1, (len - t) / 0.3);
    const trem = 1 - 0.12 * (0.5 + 0.5 * Math.sin(2 * Math.PI * 4.2 * t));
    const tone = Math.sin(2 * Math.PI * f * t) + 0.18 * Math.sin(2 * Math.PI * 2 * f * t) + 0.12 * Math.sin(2 * Math.PI * 7 * f * t) * Math.exp(-t * 14);
    return tone * env * trem * vel;
  });
};
const bass = (t0, m, len, vel) => {
  const f = midi(m);
  add(groove, t0, len, (t) => {
    const env = Math.min(1, t / 0.01) * Math.exp(-t * 1.6) * Math.min(1, (len - t) / 0.08);
    return (Math.sin(2 * Math.PI * f * t) + 0.25 * Math.sin(2 * Math.PI * 2 * f * t)) * env * vel;
  });
};
const kick = (t0, vel) => add(groove, t0, 0.3, (t) => Math.sin(2 * Math.PI * (52 * t + 60 * (1 - Math.exp(-t * 35)) / 35)) * Math.exp(-t * 11) * vel);
const snare = (t0, vel) => {
  let lp = 0;
  add(groove, t0, 0.22, (t) => {
    const n = rnd() * 2 - 1; lp += 0.35 * (n - lp);
    return (lp * Math.exp(-t * 18) * 0.9 + Math.sin(2 * Math.PI * 185 * t) * Math.exp(-t * 30) * 0.5) * vel;
  });
};
const hat = (t0, vel) => {
  let lp = 0;
  add(groove, t0, 0.04, (t) => { const n = rnd() * 2 - 1; lp += 0.6 * (n - lp); return (n - lp) * Math.exp(-t * 110) * vel; });
};

// ── the loop ─────────────────────────────────────────────────────
const BPM = 80, BEAT = 60 / BPM, BAR = 4 * BEAT, START = 3.0;
const SWING = 0.12 * BEAT;                       // late offbeats: the lazy feel
const eighth = (k) => (k % 2 ? k * BEAT / 2 + SWING : k * BEAT / 2);
const CHORDS = [
  { bass: 38, notes: [53, 57, 60, 64] },          // Dm9   (F A C E over D)
  { bass: 43, notes: [53, 59, 64, 69] },          // G13   (F B E A over G)
  { bass: 48, notes: [52, 55, 59, 62] },          // Cmaj9 (E G B D over C)
  { bass: 45, notes: [55, 60, 64, 67] },          // Am7   (G C E G over A)
];
for (let b = 0, t = START; t < total - 3; b++, t += BAR) {
  const c = CHORDS[b % 4];
  const human = () => (rnd() - 0.5) * 0.012;
  c.notes.forEach((m, j) => ep(t + j * 0.018 + human(), m, 0.05 + 0.01 * rnd()));          // strummed chord on 1
  c.notes.slice(1).forEach((m, j) => ep(t + eighth(5) + j * 0.015, m, 0.028, 1.2));      // soft stab on the and of 3
  bass(t + human(), c.bass, BEAT * 1.6, 0.16);
  bass(t + eighth(5), c.bass + (b % 2 ? 7 : 0), BEAT * 0.9, 0.11);
  kick(t, 0.38); kick(t + eighth(5), 0.26);
  snare(t + BEAT, 0.13); snare(t + 3 * BEAT, 0.13);
  for (let k = 0; k < 8; k++) hat(t + eighth(k) + human(), k % 2 ? 0.035 : 0.05);
}

// Warm it: two low-pass poles at 3 kHz, then a 70 Hz high-pass so nothing hums.
const onePole = (buf, fc) => { const k = 1 - Math.exp(-2 * Math.PI * fc / SR); let y = 0; for (let i = 0; i < N; i++) { y += k * (buf[i] - y); buf[i] = y; } };
onePole(groove, 3000); onePole(groove, 3000);
const hpK = Math.exp(-2 * Math.PI * 70 / SR);
let hpIn = 0, hpOut = 0;
for (let i = 0; i < N; i++) { const x = groove[i]; hpOut = hpK * (hpOut + x - hpIn); hpIn = x; groove[i] = hpOut; }

// Level by loudness, not peak: the groove sits at -30 dBFS RMS (your voice is around -18).
let sum = 0, cnt = 0;
for (let i = Math.floor((START + 2) * SR); i < N - 4 * SR; i++) { sum += groove[i] * groove[i]; cnt++; }
const grooveGain = 10 ** (-30 / 20) / Math.sqrt(sum / Math.max(1, cnt));

// Fade the loop in after the slam and out at the end; dip 6 dB under every line with an 80 ms glide.
const DUCK = 10 ** (-6 / 20);
const target = new Float32Array(N).fill(1);
for (const l of lines) {
  const a = Math.max(0, Math.floor((l.start - 0.15) * SR)), b = Math.min(N, Math.ceil((l.end + 0.25) * SR));
  for (let i = a; i < b; i++) target[i] = DUCK;
}
const kG = 1 - Math.exp(-1 / (0.08 * SR));
let g = 1;
const out = new Float32Array(N);
for (let i = 0; i < N; i++) {
  g += kG * (target[i] - g);
  const t = i / SR;
  const fadeIn = Math.min(1, Math.max(0, (t - START) / 2));
  const fadeOut = Math.min(1, Math.max(0, (total - 0.5 - t) / 3));
  out[i] = (groove[i] * grooveGain * fadeIn * g + sting[i] * 0.5) * fadeOut;
}

const buf = Buffer.alloc(44 + N * 2);
buf.write('RIFF', 0); buf.writeUInt32LE(36 + N * 2, 4); buf.write('WAVE', 8); buf.write('fmt ', 12);
buf.writeUInt32LE(16, 16); buf.writeUInt16LE(1, 20); buf.writeUInt16LE(1, 22); buf.writeUInt32LE(SR, 24);
buf.writeUInt32LE(SR * 2, 28); buf.writeUInt16LE(2, 32); buf.writeUInt16LE(16, 34); buf.write('data', 36); buf.writeUInt32LE(N * 2, 40);
let peak = 0;
for (let i = 0; i < N; i++) { peak = Math.max(peak, Math.abs(out[i])); buf.writeInt16LE(Math.round(Math.max(-1, Math.min(1, out[i])) * 32767), 44 + i * 2); }
mkdirSync(resolve(root, 'public/beds'), { recursive: true });
writeFileSync(resolve(root, `public/beds/${name}.wav`), buf);
const voiced = lines.filter((l) => l.audio).length;
console.log(`public/beds/${name}.wav: ${total.toFixed(1)} s lofi bed, peak ${(20 * Math.log10(peak)).toFixed(1)} dBFS, ` +
  `dips under ${lines.length} lines (${voiced} with your voice)`);
