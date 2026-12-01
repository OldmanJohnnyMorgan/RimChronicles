import React from 'react';
import { Composition, Img, getStaticFiles, staticFile } from 'remotion';
import './fonts.js';
// The package in use (`npm run use -- <package folder>` copies it into input/; the scripts do it for you).
import chronicle from '../input/chronicle-export.json';
import manifest from '../input/manifest.json';
import scene from '../input/scene.json';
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

// A package card (cards/*.svg, copied to public/cards/) as a picture: `npm run cards` renders each to PNG for editors.
const Card = ({ name }) => (name ? <Img src={staticFile(`cards/${name}`)} style={{ width: 1920, height: 1080 }} /> : null);

export const RemotionRoot = () => (
  <>
  <Composition id="Card" component={Card} durationInFrames={1} fps={30} width={1920} height={1080} defaultProps={{ name: '' }} />
  <Composition
    id="Epilogue"
    component={Video}
    durationInFrames={Math.round(totalSeconds(manifest) * manifest.fps)}
    fps={manifest.fps}
    {...size}
    defaultProps={{ manifest, chronicle, scene: scene.svg ? scene : null, voice: null }}
    calculateMetadata={async ({ props }) => {
      const voice = props.voice ?? (await loadVoice());
      // Shots stretch to fit their recorded lines, so the length comes from the timeline with the voice.
      const seconds = totalSeconds(props.manifest, makeData(props.chronicle), voice);
      return { durationInFrames: Math.round(seconds * manifest.fps), props: { ...props, voice } };
    }}
  />
  </>
);
