// Reads public/voice/voice.json (written by the voice tool, training/voice/) if it exists.
import { existsSync, readFileSync } from 'node:fs';
import { resolve } from 'node:path';

export const VOICE_DIR = 'public/voice';

export const readVoice = (root) => {
  const p = resolve(root, VOICE_DIR, 'voice.json');
  return existsSync(p) ? JSON.parse(readFileSync(p, 'utf8')) : null;
};
