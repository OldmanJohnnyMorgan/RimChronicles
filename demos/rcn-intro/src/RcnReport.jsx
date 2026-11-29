import React from 'react';
import {
  AbsoluteFill, Audio, Sequence, interpolate, spring, staticFile,
  useCurrentFrame, useVideoConfig, Easing,
} from 'remotion';
import { Pawn } from './Pawn';
import { Backdrop, LogoSlam, Chrome, Ticker, C, DISPLAY, SANS } from './RcnIntro';

const clamp = { extrapolateLeft: 'clamp', extrapolateRight: 'clamp' };
const BED_VOLUME = 0.85;
const ease = Easing.bezier(0.22, 1, 0.36, 1);

import { FPS, INTRO_SEC, buildTimeline, reportDuration } from './report-timeline.mjs';

export { FPS, INTRO_SEC, buildTimeline, reportDuration };

// ── Story card (left side) ───────────────────────────────────────
const StoryCard = ({ seg, durFrames }) => {
  const f = useCurrentFrame();
  const { fps } = useVideoConfig();
  const a = interpolate(f, [0, 16], [0, 1], { ...clamp, easing: ease });
  const out = interpolate(f, [durFrames - 10, durFrames], [0, 1], clamp);
  const card = seg.card;
  return (
    <div style={{
      position: 'absolute', left: 70, top: 210, width: 1080,
      opacity: a * (1 - out), transform: `translateX(${(1 - a) * -70}px)`,
    }}>
      <div style={{
        display: 'inline-block', fontFamily: SANS, fontWeight: 700, fontSize: 26, letterSpacing: 6,
        color: C.bg0, background: C.gold, padding: '6px 16px',
      }}>{card.kicker}</div>
      <div style={{
        fontFamily: DISPLAY, fontSize: 92, lineHeight: 1.02, color: C.ink, marginTop: 18,
        textShadow: '0 8px 30px rgba(0,0,0,0.7)', maxWidth: 1060,
      }}>{card.title}</div>

      {card.bullets && card.bullets.length > 0 && (
        <div style={{ marginTop: 26, display: 'flex', flexDirection: 'column', gap: 12 }}>
          {card.bullets.map((b, i) => {
            const bi = interpolate(f, [12 + i * 8, 24 + i * 8], [0, 1], clamp);
            return (
              <div key={i} style={{
                display: 'flex', alignItems: 'center', gap: 16, opacity: bi,
                transform: `translateX(${(1 - bi) * -24}px)`,
              }}>
                <div style={{ width: 12, height: 12, background: C.red, flexShrink: 0 }} />
                <div style={{ fontFamily: SANS, fontWeight: 500, fontSize: 36, color: C.ink }}>{b}</div>
              </div>
            );
          })}
        </div>
      )}

      {card.stats && (
        <div style={{ marginTop: 34, display: 'grid', gridTemplateColumns: 'repeat(4, 1fr)', gap: 20, width: 1060 }}>
          {card.stats.map(([num, label], i) => {
            const s = spring({ frame: f - 10 - i * 6, fps, config: { damping: 14 } });
            return (
              <div key={i} style={{
                borderTop: `4px solid ${C.red}`, background: 'rgba(7,9,13,0.6)', padding: '14px 18px',
                transform: `translateY(${(1 - s) * 30}px)`, opacity: s,
              }}>
                <div style={{ fontFamily: DISPLAY, fontSize: 84, color: C.ink, lineHeight: 1 }}>{num}</div>
                <div style={{ fontFamily: SANS, fontSize: 26, color: C.mute, marginTop: 6, letterSpacing: 2 }}>{label.toUpperCase()}</div>
              </div>
            );
          })}
        </div>
      )}
    </div>
  );
};

// ── Reporter name plate (first segment only) ─────────────────────
const NamePlate = ({ r, durFrames }) => {
  const f = useCurrentFrame();
  const bar = interpolate(f, [0, 16], [0, 1], { ...clamp, easing: ease });
  const out = interpolate(f, [durFrames - 12, durFrames], [0, 1], clamp);
  return (
    <div style={{ position: 'absolute', right: 120, bottom: 120, opacity: 1 - out, textAlign: 'right', zIndex: 5 }}>
      <div style={{
        background: C.ink, color: C.bg0, padding: '12px 30px 8px', fontFamily: DISPLAY, fontSize: 50,
        letterSpacing: 2, clipPath: `inset(0 0 0 ${100 - bar * 100}%)`,
      }}>{r.name.toUpperCase()}</div>
      <div style={{
        background: C.red, color: '#fff', padding: '6px 30px', fontFamily: SANS, fontWeight: 600,
        fontSize: 24, letterSpacing: 6, display: 'inline-block',
      }}>{r.title.toUpperCase()} · RCN</div>
    </div>
  );
};

// ── Subtitles ────────────────────────────────────────────────────
const Subtitles = ({ lines, label }) => {
  const f = useCurrentFrame();
  const { fps } = useVideoConfig();
  const t = f / fps;
  const cur = lines.find((l) => t >= l.start && t < l.end);
  if (!cur) return null;
  const a = Math.max(0, Math.min(1, (t - cur.start) / 0.2, (cur.end - t) / 0.2));
  return (
    <div style={{ position: 'absolute', left: 70, right: 640, bottom: 100, opacity: a }}>
      <div style={{
        display: 'inline-block', fontFamily: SANS, fontSize: 38, lineHeight: 1.3, color: C.ink,
        background: 'rgba(7,9,13,0.82)', padding: '10px 24px', borderRadius: 4,
        borderLeft: `5px solid ${C.red}`,
      }}>
        <span style={{ color: C.red, fontWeight: 700, marginRight: 12 }}>{label}:</span>
        {cur.text}
      </div>
    </div>
  );
};

// ── Reporter on set ──────────────────────────────────────────────
const Reporter = ({ lines, startSec }) => {
  const f = useCurrentFrame();
  const { fps } = useVideoConfig();
  const t = f / fps + startSec;
  const s = spring({ frame: f, fps, config: { damping: 15, stiffness: 90 } });
  const talking = lines.some((l) => t >= l.start && t < l.end - 0.15);
  return (
    <div style={{ position: 'absolute', right: 110, bottom: 60, transform: `translateX(${(1 - s) * 500}px)` }}>
      <div style={{
        position: 'absolute', left: -120, right: -120, top: 40, bottom: -10,
        background: 'radial-gradient(ellipse at 50% 55%, rgba(227,176,75,0.22) 0%, rgba(200,49,43,0.10) 40%, transparent 70%)',
      }} />
      <Pawn
        talking={talking} size={560}
        skin="#f3caa8" hair="#e8c766" hairShade="#b8913a" beard="#c49a3e" glasses
        jacket="#2b2f38" jacketShade="#1f232b" tie="#c8312b"
      />
    </div>
  );
};

// ── Composition ──────────────────────────────────────────────────
export const RcnReport = ({ report, network, voice = null }) => {
  const f = useCurrentFrame();
  const { fps, durationInFrames } = useVideoConfig();
  const tl = buildTimeline(report, voice);
  const allLines = tl.segments.flatMap((s) => s.lines);
  const voiced = allLines.filter((l) => l.audio);
  // The bed drops under every recorded line, with short ramps either side.
  const bedVolume = (frame) => {
    const t = frame / fps;
    let duck = 0;
    for (const l of voiced) duck = Math.max(duck, Math.min(1, (t - (l.start - 0.3)) / 0.3, (l.end + 0.4 - t) / 0.4));
    return BED_VOLUME * (1 - 0.7 * Math.max(0, Math.min(1, duck)));
  };
  const fadeIn = interpolate(f, [0, 12], [0, 1], clamp);
  const fadeOut = interpolate(f, [durationInFrames - 24, durationInFrames - 1], [1, 0], clamp);
  const d = { ...network, ...report };
  const showFrom = Math.round(4.2 * fps);

  return (
    <AbsoluteFill style={{ background: C.bg0 }}>
      <AbsoluteFill style={{ opacity: fadeIn * fadeOut }}>
        <Backdrop />
        <Sequence durationInFrames={Math.round(INTRO_SEC * fps)}><LogoSlam d={d} /></Sequence>
        <Sequence from={showFrom}><Chrome d={d} /></Sequence>
        <Sequence from={showFrom}><Reporter lines={allLines} startSec={showFrom / fps} /></Sequence>
        <Sequence from={showFrom - 10}><Ticker d={d} /></Sequence>
        {tl.segments.map((seg, i) => {
          const from = Math.round(seg.start * fps);
          const dur = Math.round((seg.end - seg.start) * fps);
          return (
            <Sequence key={i} from={from} durationInFrames={dur}>
              <StoryCard seg={seg} durFrames={dur} />
              {i === 0 && <NamePlate r={report.reporter} durFrames={dur} />}
            </Sequence>
          );
        })}
        <Subtitles lines={allLines} label={report.speakerLabel} />
      </AbsoluteFill>
      <Audio src={staticFile('report-bed.wav')} volume={voiced.length ? bedVolume : BED_VOLUME} />
      {voiced.map((l) => (
        <Sequence key={l.id + l.start} from={Math.round(l.start * fps)} durationInFrames={Math.ceil((l.end - l.start + 0.5) * fps)} layout="none">
          <Audio src={staticFile(l.audio)} />
        </Sequence>
      ))}
    </AbsoluteFill>
  );
};
