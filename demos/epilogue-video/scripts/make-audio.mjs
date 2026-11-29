// Writes public/audio/music.wav for the epilogue video, from the manifest:
//   - the shared Rim Chronicles lofi bed (demos/shared/lofi.mjs), the same as the RCN reports, dipping under every line
//   - the RCN slam on each news bulletin (full for the opener, softer for short ones)
//   - a quiet chime when a letter lands
// Voiced lines come from public/voice/voice.json (the voice tool); without it the lines are subtitles only and the
// bed still dips under them. Deterministic: the same manifest always gives the same audio.
import { readFileSync } from 'node:fs';
import { dirname, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';
import { chime, lofi, rcnSlam, writeWav } from '../../shared/lofi.mjs';
import { makeData } from '../src/data.js';
import { eventRevealTimes } from '../src/reveal.js';
import { timeline, totalSeconds } from '../src/timing.js';
import { readVoice } from './voice-file.mjs';

const root = resolve(dirname(fileURLToPath(import.meta.url)), '..');
const manifest = JSON.parse(readFileSync(resolve(root, 'manifest.json'), 'utf8'));
const data = makeData(JSON.parse(readFileSync(resolve(root, manifest.chronicle), 'utf8')));
const tl = timeline(manifest, data, readVoice(root));
const total = totalSeconds(manifest) + 1;

// The opener is a full bulletin: its logo slam plays first, so the groove comes in after it.
const opener = tl[0].shot.template === 'news_bulletin' && tl[0].shot.slots.variant === 'full';
const lines = tl.flatMap((s) => s.lines.map((l) => ({ start: l.absStart, end: l.absEnd })));
const music = lofi({ total, start: opener ? 3.6 : 0.5, lines });

for (const s of tl) {
  if (s.shot.template === 'news_bulletin') rcnSlam(music, s.start, s.shot.slots.variant === 'full' ? 0.5 : 0.3);
  for (const r of eventRevealTimes(s.shot, data)) {
    const notes = { threat: [81, 76], death: [74, 69], positive: [86, 91], neutral: [86, 86] }[r.letter] || [86, 86];
    chime(music, s.start + r.at, notes, 0.012);
  }
}

const peak = writeWav(resolve(root, 'public/audio/music.wav'), music);
const voiced = tl.reduce((a, s) => a + s.lines.filter((l) => l.audio).length, 0);
console.log(`audio: ${total.toFixed(0)} s lofi bed -> public/audio/music.wav (peak ${peak.toFixed(1)} dBFS; dips under ${lines.length} lines, ${voiced} voiced)`);
