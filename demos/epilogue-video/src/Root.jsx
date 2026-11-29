import React from 'react';
import { Composition, getStaticFiles, staticFile } from 'remotion';
import './fonts.js';
import chronicle from '../chronicle/chronicle-export.json';
import manifest from '../manifest.json';
import { makeData } from './data.js';
import { totalSeconds } from './timing.js';
import { Video } from './Video.jsx';

// The voice tool (training/voice/) writes public/voice/voice.json. Without it the video is subtitles only.
const loadVoice = async () => {
  if (!getStaticFiles().some((f) => f.name === 'voice/voice.json')) return null;
  try {
    const res = await fetch(staticFile('voice/voice.json'));
    return res.ok ? await res.json() : null;
  } catch {
    return null;
  }
};

const size = manifest.format === '9:16' ? { width: 1080, height: 1920 } : { width: 1920, height: 1080 };

export const RemotionRoot = () => (
  <Composition
    id="Epilogue"
    component={Video}
    durationInFrames={Math.round(totalSeconds(manifest) * manifest.fps)}
    fps={manifest.fps}
    {...size}
    defaultProps={{ manifest, chronicle, voice: null }}
    calculateMetadata={async ({ props }) => {
      const voice = props.voice ?? (await loadVoice());
      // Shots stretch to fit their recorded lines, so the length comes from the timeline with the voice.
      const seconds = totalSeconds(props.manifest, makeData(props.chronicle), voice);
      return { durationInFrames: Math.round(seconds * manifest.fps), props: { ...props, voice } };
    }}
  />
);
