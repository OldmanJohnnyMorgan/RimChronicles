// Synthesizes public/report-bed.wav, a placeholder news bed sized to the Kotton report (with its voice, if any).
//   - a slam hit and three-note chime under the logo
//   - then a light news groove at 100 bpm in D minor (Dm–Bb–F–C): soft pad, plucked arpeggio, bass, kick and hats
//   - ducked under every line, sample by sample (no per-frame volume steps, which click), by 7 dB so it stays audible
//   - high-passed at 90 Hz so nothing is left as a hum
// Plain Node, deterministic, no ffmpeg. Replace the file with real music any time.
import { existsSync, readFileSync, writeFileSync } from 'node:fs';
import { dirname, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';
import { buildTimeline } from '../src/report-timeline.mjs';

const root = resolve(dirname(fileURLToPath(import.meta.url)), '..');
const report = JSON.parse(readFileSync(resolve(root, 'src/report-kotton-day1.json'), 'utf8'));
const vp = resolve(root, 'public/voice/voice.json');
const tl = buildTimeline(report, existsSync(vp) ? JSON.parse(readFileSync(vp, 'utf8')) : null);
const lines = tl.segments.flatMap((s) => s.lines);
const total = tl.total + 0.5;
const SR = 44100, N = Math.ceil(total * SR);
const out = new Float32Array(N), pad = new Float32Array(N);
let seed = 7;
const rnd = () => ((seed = (seed * 1664525 + 1013904223) >>> 0) / 4294967296);
const midi = (m) => 440 * 2 ** ((m - 69) / 12);
const add = (buf, t0, len, fn) => { const a = Math.floor(t0 * SR); for (let i = 0; i < len * SR && a + i < N; i++) if (a + i >= 0) buf[a + i] += fn(i / SR); };

// ── logo slam ────────────────────────────────────────────────────
add(out, 0, 0.5, (t) => (rnd() * 2 - 1) * Math.exp(-t * 10) * 0.3);
add(out, 0, 1.8, (t) => (Math.sin(2 * Math.PI * 98 * t * (1 - 0.3 * Math.min(1, t * 4))) * 0.8 + Math.sin(2 * Math.PI * 196 * t) * 0.3) * Math.exp(-t * 2.5) * 0.5);
[76, 79, 83].forEach((m, k) => add(out, 1.9 + k * 0.28, 1.6, (t) =>
  (Math.sin(2 * Math.PI * midi(m) * t) + 0.25 * Math.sin(2 * Math.PI * midi(m) * 2.76 * t)) * Math.exp(-t * 3) * 0.1));

// ── instruments ──────────────────────────────────────────────────
const pluck = (t0, m, amp, bright = 0.5, decay = 0.995) => {
  const L = Math.max(2, Math.round(SR / midi(m))), ring = new Float32Array(L);
  let prev = 0;
  for (let i = 0; i < L; i++) { prev += bright * ((rnd() * 2 - 1) - prev); ring[i] = prev; }
  const a = Math.floor(t0 * SR);
  for (let i = 0, k = 0; i < 2.2 * SR && a + i < N; i++) {
    const nk = (k + 1) % L, y = ring[k];
    ring[k] = decay * 0.5 * (ring[k] + ring[nk]); k = nk;
    out[a + i] += y * amp;
  }
};
const padChord = (t0, len, notes, amp) => {
  const ph = notes.flatMap(() => [rnd(), rnd(), rnd()]);
  add(pad, t0, len + 0.8, (t) => {
    const env = Math.min(1, t / 0.6) * Math.min(1, Math.max(0, (len + 0.8 - t) / 0.8));
    let x = 0;
    notes.forEach((m, j) => { for (let d = 0; d < 3; d++) { const p = j * 3 + d; ph[p] = (ph[p] + midi(m) * (1 + (d - 1) * 0.005) / SR) % 1; x += 2 * ph[p] - 1; } });
    return x * env * amp;
  });
};
const kick = (t0, amp) => add(out, t0, 0.35, (t) => Math.sin(2 * Math.PI * (55 * t + 70 * (1 - Math.exp(-t * 30)) / 30)) * Math.exp(-t * 9) * amp);
const hat = (t0, amp) => {
  let lp = 0;
  add(out, t0, 0.05, (t) => { const n = rnd() * 2 - 1; lp += 0.5 * (n - lp); return (n - lp) * Math.exp(-t * 90) * amp; });
};

// ── the groove ───────────────────────────────────────────────────
const BEAT = 0.6, BAR = 4 * BEAT, START = 3.0;
const PROG = [[50, 'm'], [46, 'M'], [53, 'M'], [48, 'M']]; // Dm Bb F C
const tri = ([r, q]) => [r, r + (q === 'M' ? 4 : 3), r + 7];
for (let b = 0, t = START; t < total - 2.5; b++, t += BAR) {
  const [r, q] = PROG[b % 4], c = tri([r, q]);
  padChord(t, BAR, [c[0] + 12, c[1] + 12, c[2] + 12], 0.018);
  pluck(t, r - 12, 0.32, 0.35, 0.996);                       // bass on 1
  pluck(t + 2 * BEAT, r - 12 + (b % 2 ? 7 : 0), 0.26, 0.35, 0.996); // and 3
  const arp = [c[0] + 24, c[1] + 24, c[2] + 24, c[1] + 24, c[0] + 36, c[2] + 24, c[1] + 24, c[2] + 24];
  arp.forEach((m, i) => pluck(t + i * BEAT / 2, m, i % 2 ? 0.09 : 0.12, 0.55, 0.993));
  [0, 2].forEach((k) => kick(t + k * BEAT, 0.32));
  for (let i = 0; i < 8; i++) hat(t + i * BEAT / 2 + (i % 2 ? 0.01 : 0), i % 2 ? 0.08 : 0.04);
}

// Pad through a gentle low-pass, then everything through a 90 Hz high-pass.
let lp1 = 0, lp2 = 0;
const kLp = 1 - Math.exp(-2 * Math.PI * 1600 / SR);
for (let i = 0; i < N; i++) { lp1 += kLp * (pad[i] - lp1); lp2 += kLp * (lp1 - lp2); out[i] += lp2; }
const kHp = Math.exp(-2 * Math.PI * 90 / SR);
let hpIn = 0, hpOut = 0;
for (let i = 0; i < N; i++) { const x = out[i]; hpOut = kHp * (hpOut + x - hpIn); hpIn = x; out[i] = hpOut; }

// ── fade in after the slam, out at the end, and duck under every line ──
const DUCK = 10 ** (-7 / 20);
const target = new Float32Array(N).fill(1);
for (const l of lines) {
  const a = Math.max(0, Math.floor((l.start - 0.15) * SR)), b = Math.min(N, Math.ceil((l.end + 0.25) * SR));
  for (let i = a; i < b; i++) target[i] = DUCK;
}
const kG = 1 - Math.exp(-1 / (0.08 * SR)); // 80 ms glide: smooth, no steps
let g = 1;
for (let i = 0; i < N; i++) {
  g += kG * (target[i] - g);
  const t = i / SR;
  out[i] *= g * Math.min(1, Math.max(0, (total - 0.5 - t) / 2.5));
}

// Peak at -6 dBFS: the voice takes peak at -3, so the mix keeps headroom.
let peak = 0;
for (let i = 0; i < N; i++) peak = Math.max(peak, Math.abs(out[i]));
const gain = peak > 0 ? 10 ** (-6 / 20) / peak : 1;
const buf = Buffer.alloc(44 + N * 2);
buf.write('RIFF', 0); buf.writeUInt32LE(36 + N * 2, 4); buf.write('WAVE', 8); buf.write('fmt ', 12);
buf.writeUInt32LE(16, 16); buf.writeUInt16LE(1, 20); buf.writeUInt16LE(1, 22); buf.writeUInt32LE(SR, 24);
buf.writeUInt32LE(SR * 2, 28); buf.writeUInt16LE(2, 32); buf.writeUInt16LE(16, 34); buf.write('data', 36); buf.writeUInt32LE(N * 2, 40);
for (let i = 0; i < N; i++) buf.writeInt16LE(Math.round(Math.max(-1, Math.min(1, out[i] * gain)) * 32767), 44 + i * 2);
writeFileSync(resolve(root, 'public/report-bed.wav'), buf);
const voiced = lines.filter((l) => l.audio).length;
console.log(`public/report-bed.wav: ${total.toFixed(1)} s, ducked under ${lines.length} lines (${voiced} with your voice)`);
