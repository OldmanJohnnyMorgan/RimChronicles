// The Rim Chronicles music bed, shared by the RCN reports (demos/rcn-intro) and the epilogue video
// (demos/epilogue-video). Plain Node, deterministic, no samples, no ffmpeg.
//
//   lofi({ total, start, lines })  an original lofi loop: 80 bpm with swing, electric-piano 9th chords
//                                   (Dm9 G13 Cmaj9 Am7), a round bass, soft kick, snare and hats, warmed through a
//                                   low-pass and high-passed at 70 Hz. It sits at -30 dBFS RMS and dips 6 dB under
//                                   every line, smoothly, inside the samples (a per-frame volume in Remotion clicks).
//   rcnSlam(buf, t0)                the RCN logo slam: a soft hit and a three-note chime.
//   chime(buf, t0, notes, amp)     a small bell, e.g. when a letter lands.
//   writeWav(path, buf)            16-bit mono WAV.
import { mkdirSync, writeFileSync } from 'node:fs';
import { dirname } from 'node:path';

export const SR = 44100;
const midi = (m) => 440 * 2 ** ((m - 69) / 12);

const makeAdd = (buf) => (t0, len, fn) => {
  const a = Math.floor(t0 * SR);
  for (let i = 0; i < len * SR && a + i < buf.length; i++) if (a + i >= 0) buf[a + i] += fn(i / SR);
};

/** lines: [{ start, end }] in seconds, where someone speaks. Returns a Float32Array of `total` seconds. */
export const lofi = ({ total, start = 3, lines = [], duckDb = 6, levelDb = -30, seed = 11 }) => {
  const N = Math.ceil(total * SR);
  const groove = new Float32Array(N);
  const add = makeAdd(groove);
  let s = seed;
  const rnd = () => ((s = (s * 1664525 + 1013904223) >>> 0) / 4294967296);

  const ep = (t0, m, vel, len = 2.6) => {
    const f = midi(m);
    add(t0, len, (t) => {
      const env = Math.min(1, t / 0.006) * Math.exp(-t * 1.1) * Math.min(1, (len - t) / 0.3);
      const trem = 1 - 0.12 * (0.5 + 0.5 * Math.sin(2 * Math.PI * 4.2 * t));
      const tone = Math.sin(2 * Math.PI * f * t) + 0.18 * Math.sin(2 * Math.PI * 2 * f * t) + 0.12 * Math.sin(2 * Math.PI * 7 * f * t) * Math.exp(-t * 14);
      return tone * env * trem * vel;
    });
  };
  const bass = (t0, m, len, vel) => {
    const f = midi(m);
    add(t0, len, (t) => {
      const env = Math.min(1, t / 0.01) * Math.exp(-t * 1.6) * Math.min(1, (len - t) / 0.08);
      return (Math.sin(2 * Math.PI * f * t) + 0.25 * Math.sin(2 * Math.PI * 2 * f * t)) * env * vel;
    });
  };
  const kick = (t0, vel) => add(t0, 0.3, (t) => Math.sin(2 * Math.PI * (52 * t + 60 * (1 - Math.exp(-t * 35)) / 35)) * Math.exp(-t * 11) * vel);
  const snare = (t0, vel) => {
    let lp = 0;
    add(t0, 0.22, (t) => { const n = rnd() * 2 - 1; lp += 0.35 * (n - lp); return (lp * Math.exp(-t * 18) * 0.9 + Math.sin(2 * Math.PI * 185 * t) * Math.exp(-t * 30) * 0.5) * vel; });
  };
  const hat = (t0, vel) => {
    let lp = 0;
    add(t0, 0.04, (t) => { const n = rnd() * 2 - 1; lp += 0.6 * (n - lp); return (n - lp) * Math.exp(-t * 110) * vel; });
  };

  const BEAT = 60 / 80, BAR = 4 * BEAT, SWING = 0.12 * BEAT;
  const eighth = (k) => (k % 2 ? k * BEAT / 2 + SWING : k * BEAT / 2);
  const CHORDS = [
    { bass: 38, notes: [53, 57, 60, 64] }, // Dm9
    { bass: 43, notes: [53, 59, 64, 69] }, // G13
    { bass: 48, notes: [52, 55, 59, 62] }, // Cmaj9
    { bass: 45, notes: [55, 60, 64, 67] }, // Am7
  ];
  for (let b = 0, t = start; t < total - 3; b++, t += BAR) {
    const c = CHORDS[b % 4];
    const human = () => (rnd() - 0.5) * 0.012;
    c.notes.forEach((m, j) => ep(t + j * 0.018 + human(), m, 0.05 + 0.01 * rnd()));
    c.notes.slice(1).forEach((m, j) => ep(t + eighth(5) + j * 0.015, m, 0.028, 1.2));
    bass(t + human(), c.bass, BEAT * 1.6, 0.16);
    bass(t + eighth(5), c.bass + (b % 2 ? 7 : 0), BEAT * 0.9, 0.11);
    kick(t, 0.38); kick(t + eighth(5), 0.26);
    snare(t + BEAT, 0.13); snare(t + 3 * BEAT, 0.13);
    for (let k = 0; k < 8; k++) hat(t + eighth(k) + human(), k % 2 ? 0.035 : 0.05);
  }

  // Warm it (two low-pass poles at 3 kHz), then a 70 Hz high-pass so nothing hums.
  for (let pass = 0; pass < 2; pass++) { const k = 1 - Math.exp(-2 * Math.PI * 3000 / SR); let y = 0; for (let i = 0; i < N; i++) { y += k * (groove[i] - y); groove[i] = y; } }
  const hpK = Math.exp(-2 * Math.PI * 70 / SR);
  let hpIn = 0, hpOut = 0;
  for (let i = 0; i < N; i++) { const x = groove[i]; hpOut = hpK * (hpOut + x - hpIn); hpIn = x; groove[i] = hpOut; }

  // Level by loudness, then fade in after `start`, out at the end, and dip under every line.
  let sum = 0, cnt = 0;
  for (let i = Math.floor((start + 2) * SR); i < N - 4 * SR; i++) { sum += groove[i] * groove[i]; cnt++; }
  const gain = 10 ** (levelDb / 20) / Math.sqrt(sum / Math.max(1, cnt) || 1);
  const target = new Float32Array(N).fill(1);
  const duck = 10 ** (-duckDb / 20);
  for (const l of lines) {
    const a = Math.max(0, Math.floor((l.start - 0.15) * SR)), b = Math.min(N, Math.ceil((l.end + 0.25) * SR));
    for (let i = a; i < b; i++) target[i] = duck;
  }
  const kG = 1 - Math.exp(-1 / (0.08 * SR));
  let g = 1;
  for (let i = 0; i < N; i++) {
    g += kG * (target[i] - g);
    const t = i / SR;
    groove[i] *= gain * g * Math.min(1, Math.max(0, (t - start) / 2)) * Math.min(1, Math.max(0, (total - 0.5 - t) / 3));
  }
  return groove;
};

/** The RCN logo slam at t0: a soft noise burst, a low hit and a three-note chime. */
export const rcnSlam = (buf, t0, amp = 0.5) => {
  const add = makeAdd(buf);
  let s = 7;
  const rnd = () => ((s = (s * 1664525 + 1013904223) >>> 0) / 4294967296);
  add(t0, 0.4, (t) => (rnd() * 2 - 1) * Math.exp(-t * 12) * 0.2 * amp);
  add(t0, 1.6, (t) => Math.sin(2 * Math.PI * 98 * t * (1 - 0.3 * Math.min(1, t * 4))) * Math.exp(-t * 2.8) * 0.45 * amp);
  [76, 79, 83].forEach((m, k) => add(t0 + 1.9 + k * 0.28, 1.6, (t) => Math.sin(2 * Math.PI * midi(m) * t) * Math.exp(-t * 3) * 0.09 * amp));
};

/** A small bell: one sine per note, a little apart, decaying in about a second. */
export const chime = (buf, t0, notes, amp = 0.02) => {
  const add = makeAdd(buf);
  notes.forEach((m, k) => add(t0 + k * 0.12, 1.0, (t) =>
    (Math.sin(2 * Math.PI * midi(m) * t) + 0.25 * Math.sin(2 * Math.PI * midi(m) * 2.76 * t)) * Math.min(1, t / 0.004) * Math.exp(-t * 3.2) * amp));
};

export const writeWav = (path, samples) => {
  const N = samples.length;
  const buf = Buffer.alloc(44 + N * 2);
  buf.write('RIFF', 0); buf.writeUInt32LE(36 + N * 2, 4); buf.write('WAVE', 8); buf.write('fmt ', 12);
  buf.writeUInt32LE(16, 16); buf.writeUInt16LE(1, 20); buf.writeUInt16LE(1, 22); buf.writeUInt32LE(SR, 24);
  buf.writeUInt32LE(SR * 2, 28); buf.writeUInt16LE(2, 32); buf.writeUInt16LE(16, 34); buf.write('data', 36); buf.writeUInt32LE(N * 2, 40);
  let peak = 0;
  for (let i = 0; i < N; i++) { peak = Math.max(peak, Math.abs(samples[i])); buf.writeInt16LE(Math.round(Math.max(-1, Math.min(1, samples[i])) * 32767), 44 + i * 2); }
  mkdirSync(dirname(path), { recursive: true });
  writeFileSync(path, buf);
  return 20 * Math.log10(peak || 1e-9);
};
