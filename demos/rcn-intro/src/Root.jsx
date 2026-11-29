import React from 'react';
import { Composition, getStaticFiles, staticFile } from 'remotion';
import './fonts';
import { RcnIntro } from './RcnIntro';
import { RcnReport, reportDuration, FPS } from './RcnReport';
import bulletin from './bulletin.json';
import kottonDay1 from './report-kotton-day1.json';

// The voice tool (training/voice/) writes public/voice/voice.json; without it the report is subtitles only.
const loadVoice = async () => {
  if (!getStaticFiles().some((f) => f.name === 'voice/voice.json')) return null;
  try {
    const res = await fetch(staticFile('voice/voice.json'));
    return res.ok ? await res.json() : null;
  } catch {
    return null;
  }
};

const network = { networkFull: bulletin.networkFull, tagline: bulletin.tagline };

export const RemotionRoot = () => (
  <>
    <Composition
      id="RcnIntro"
      component={RcnIntro}
      durationInFrames={480}
      fps={30}
      width={1920}
      height={1080}
      defaultProps={{ bulletin, showCaptions: true }}
    />
    <Composition
      id="RcnReportKottonDay1"
      component={RcnReport}
      durationInFrames={reportDuration(kottonDay1)}
      fps={FPS}
      width={1920}
      height={1080}
      defaultProps={{ report: kottonDay1, network, voice: null }}
      calculateMetadata={async ({ props }) => {
        const voice = props.voice ?? (await loadVoice());
        return { durationInFrames: reportDuration(props.report, voice), props: { ...props, voice } };
      }}
    />
  </>
);
