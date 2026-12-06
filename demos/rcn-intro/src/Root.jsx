import React from 'react';
import { Composition, getStaticFiles, staticFile } from 'remotion';
import './fonts';
import { RcnIntro } from './RcnIntro';
import { RcnReport, reportDuration, FPS } from './RcnReport';
import { RcnShort } from './RcnShort';
import { SHORT } from './report-timeline.mjs';
import bulletin from './bulletin.json';

// Every src/report-<name>.json is a report: its composition is `report-<name>`, its music bed public/beds/<name>.wav.
// A report with a `short` also gets `short-<name>`, the vertical trailer (1080×1920), bed public/beds/short-<name>.wav.
const reportFiles = require.context('./', false, /^\.\/report-[a-z0-9-]+\.json$/);
const reports = reportFiles.keys().map((k) => ({ name: k.match(/report-([a-z0-9-]+)\.json$/)[1], report: reportFiles(k) }));

// The voice tool (training/voice/) writes public/voice/voice.json; without it the reports are subtitles only.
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
    {reports.map(({ name, report }) => (
      <Composition
        key={name}
        id={`report-${name}`}
        component={RcnReport}
        durationInFrames={reportDuration(report)}
        fps={FPS}
        width={1920}
        height={1080}
        defaultProps={{ report, network, bed: `beds/${name}.wav`, voice: null }}
        calculateMetadata={async ({ props }) => {
          const voice = props.voice ?? (await loadVoice());
          return { durationInFrames: reportDuration(props.report, voice), props: { ...props, voice } };
        }}
      />
    ))}
    {reports.filter(({ report }) => report.short).map(({ name, report }) => (
      <Composition
        key={`short-${name}`}
        id={`short-${name}`}
        component={RcnShort}
        durationInFrames={reportDuration(report, null, SHORT)}
        fps={FPS}
        width={1080}
        height={1920}
        defaultProps={{ report, network, bed: `beds/short-${name}.wav`, voice: null }}
        calculateMetadata={async ({ props }) => {
          const voice = props.voice ?? (await loadVoice());
          return { durationInFrames: reportDuration(props.report, voice, SHORT), props: { ...props, voice } };
        }}
      />
    ))}
  </>
);
