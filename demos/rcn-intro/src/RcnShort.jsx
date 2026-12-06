import React from 'react';
import {
  AbsoluteFill, Audio, Sequence, interpolate, spring, staticFile,
  useCurrentFrame, useVideoConfig, Easing,
} from 'remotion';
import { Pawn } from './Pawn';
import { Backdrop, Ticker, C, DISPLAY, SANS, MONO } from './RcnIntro';
import { StoryCard } from './RcnReport';
import { SHORT, buildTimeline } from './report-timeline.mjs';

// The vertical short (1080×1920, for TikTok and YouTube Shorts): a breaking-news trailer for a report, from the
// report's `short`. It shares the report's cast, pronunciations and ticker, and draws the same story cards, scaled.
// Phone apps cover the top ~140 px, the bottom ~320 px and a column of buttons on the right; the text stays clear.

const clamp = { extrapolateLeft: 'clamp', extrapolateRight: 'clamp' };
const ease = Easing.bezier(0.22, 1, 0.36, 1);
const MARGIN = 50;
const CARD_TOP = 380;
const CARD_SCALE = 0.9;         // the cards are laid out for 1060 px; 0.9 fits them in 1080 with margins
const TICKER_BOTTOM = 330;      // above the apps' captions and buttons
const SUBS_BOTTOM = TICKER_BOTTOM + 100;
const BED_VOLUME = 1;
const VOICE_VOLUME = 0.95;

// ── Breaking-news slam (first SHORT.intro seconds) ──────────────
const BreakingSlam = ({ d }) => {
  const f = useCurrentFrame();
  const { fps } = useVideoConfig();
  const s = spring({ frame: f, fps, config: { damping: 12, stiffness: 150, mass: 0.7 } });
  const scale = interpolate(s, [0, 1], [2.2, 1]);
  const flash = interpolate(f, [0, 3, 12], [0, 0.6, 0], clamp);
  const bar = interpolate(f, [5, 20], [0, 1], { ...clamp, easing: ease });
  const tag = interpolate(f, [14, 26], [0, 1], clamp);
  const end = Math.round(SHORT.intro * fps);
  const out = interpolate(f, [end - 12, end], [0, 1], { ...clamp, easing: ease });
  return (
    <AbsoluteFill style={{ alignItems: 'center', justifyContent: 'center' }}>
      <AbsoluteFill style={{ background: '#fff', opacity: flash }} />
      <div style={{
        display: 'flex', flexDirection: 'column', alignItems: 'center', marginTop: -160,
        transform: `scale(${scale * (1 - 0.3 * out)})`, opacity: 1 - out,
      }}>
        <div style={{ fontFamily: DISPLAY, fontSize: 260, lineHeight: 0.9, color: C.ink, letterSpacing: 14, textShadow: '0 10px 40px rgba(0,0,0,0.6)' }}>
          RC<span style={{ color: C.red }}>N</span>
        </div>
        <div style={{
          marginTop: 30, background: C.red, color: '#fff', fontFamily: DISPLAY, fontSize: 104, letterSpacing: 6,
          padding: '10px 40px 4px', clipPath: `inset(0 ${100 - bar * 100}% 0 0)`, boxShadow: `0 0 40px ${C.red}`,
        }}>BREAKING NEWS</div>
        <div style={{ marginTop: 26, fontFamily: SANS, fontWeight: 600, fontSize: 40, letterSpacing: 12, color: C.ink, opacity: tag }}>
          {d.networkFull.toUpperCase()}
        </div>
      </div>
    </AbsoluteFill>
  );
};

// ── Top of the frame: RCN, a blinking BREAKING badge, the dateline ──
const ShortChrome = ({ d }) => {
  const f = useCurrentFrame();
  const a = interpolate(f, [0, 12], [0, 1], clamp);
  const blink = Math.floor(f / 15) % 2 === 0 ? 1 : 0.35;
  return (
    <AbsoluteFill style={{ opacity: a }}>
      <div style={{ position: 'absolute', left: MARGIN, top: 150, display: 'flex', alignItems: 'center', gap: 18 }}>
        <div style={{ fontFamily: DISPLAY, fontSize: 76, color: C.ink, letterSpacing: 6, lineHeight: 1 }}>
          RC<span style={{ color: C.red }}>N</span>
        </div>
        <div style={{
          fontFamily: SANS, fontWeight: 700, fontSize: 30, color: '#fff', background: C.red,
          padding: '8px 18px', letterSpacing: 5, display: 'flex', alignItems: 'center', gap: 12,
        }}>
          <span style={{ width: 14, height: 14, borderRadius: 7, background: '#fff', opacity: blink }} /> BREAKING
        </div>
      </div>
      <div style={{ position: 'absolute', left: MARGIN, top: 250, fontFamily: MONO, color: C.ink }}>
        <div style={{ fontSize: 32 }}>{d.dateline}</div>
        <div style={{ fontSize: 26, color: C.mute, marginTop: 4 }}>{d.location}</div>
      </div>
    </AbsoluteFill>
  );
};

// ── Johnny, centred and big, filling the middle; the subtitles sit over his chest ──
const REPORTER_SIZE = 640;      // Pawn width; it is 1.23× as tall
const REPORTER_BOTTOM = TICKER_BOTTOM;  // face and mic clear the subtitles; his body runs down behind them
const Reporter = ({ lines, startSec, outfit }) => {
  const f = useCurrentFrame();
  const { fps } = useVideoConfig();
  const t = f / fps + startSec;
  const s = spring({ frame: f, fps, config: { damping: 15, stiffness: 90 } });
  const talking = lines.some((l) => t >= l.start && t < l.end - 0.15);
  return (
    <div style={{ position: 'absolute', left: '50%', bottom: REPORTER_BOTTOM, transform: `translate(-50%, ${(1 - s) * 600}px)` }}>
      <div style={{
        position: 'absolute', left: -100, right: -100, top: 40, bottom: -10,
        background: 'radial-gradient(ellipse at 50% 55%, rgba(227,176,75,0.22) 0%, rgba(200,49,43,0.10) 40%, transparent 70%)',
      }} />
      <Pawn
        talking={talking} size={REPORTER_SIZE}
        skin="#f3caa8" hair="#e8c766" hairShade="#b8913a" beard="#c49a3e" glasses
        jacket="#2b2f38" jacketShade="#1f232b" tie="#c8312b" outfit={outfit}
      />
    </div>
  );
};

// ── Subtitles: big, above the ticker, clear of the right-hand buttons ──
const Subtitles = ({ lines, label }) => {
  const f = useCurrentFrame();
  const { fps } = useVideoConfig();
  const t = f / fps;
  const cur = lines.find((l) => t >= l.start && t < l.end);
  if (!cur) return null;
  const a = Math.max(0, Math.min(1, (t - cur.start) / 0.15, (cur.end - t) / 0.15));
  return (
    <div style={{ position: 'absolute', left: MARGIN, right: 150, bottom: SUBS_BOTTOM, opacity: a, zIndex: 6 }}>
      <div style={{
        display: 'inline-block', fontFamily: SANS, fontWeight: 600, fontSize: 46, lineHeight: 1.28, color: C.ink,
        background: 'rgba(7,9,13,0.86)', padding: '12px 26px', borderRadius: 4, borderLeft: `6px solid ${C.red}`,
      }}>
        <span style={{ color: C.red, fontWeight: 800, marginRight: 12 }}>{label}:</span>
        {cur.text}
      </div>
    </div>
  );
};

export const RcnShort = ({ report, network, bed, voice = null }) => {
  const f = useCurrentFrame();
  const { fps, durationInFrames } = useVideoConfig();
  const tl = buildTimeline(report, voice, SHORT);
  const allLines = tl.segments.flatMap((s) => s.lines);
  const voiced = allLines.filter((l) => l.audio);
  const fadeIn = interpolate(f, [0, 6], [0, 1], clamp);
  const fadeOut = interpolate(f, [durationInFrames - 18, durationInFrames - 1], [1, 0], clamp);
  const d = { ...network, ...report };
  const showFrom = Math.round((SHORT.intro - 0.3) * fps);

  return (
    <AbsoluteFill style={{ background: C.bg0 }}>
      <AbsoluteFill style={{ opacity: fadeIn * fadeOut }}>
        <Backdrop />
        <Sequence durationInFrames={Math.round(SHORT.intro * fps)}><BreakingSlam d={d} /></Sequence>
        <Sequence from={showFrom}><ShortChrome d={d} /></Sequence>
        <Sequence from={showFrom}><Reporter lines={allLines} startSec={showFrom / fps} outfit={report.reporter?.outfit} /></Sequence>
        <Sequence from={showFrom}><Ticker d={d} bottom={TICKER_BOTTOM} /></Sequence>
        {tl.segments.map((seg, i) => {
          const from = Math.round(seg.start * fps);
          const dur = Math.round((seg.end - seg.start) * fps);
          return (
            <Sequence key={i} from={from} durationInFrames={dur}>
              <StoryCard seg={seg} durFrames={dur} cast={report.cast} left={MARGIN} top={CARD_TOP} scale={CARD_SCALE} big />
            </Sequence>
          );
        })}
        <Subtitles lines={allLines} label={report.speakerLabel} />
      </AbsoluteFill>
      {bed && <Audio src={staticFile(bed)} volume={BED_VOLUME} />}
      {voiced.map((l) => (
        <Sequence key={l.id + l.start} from={Math.round(l.start * fps)} durationInFrames={Math.ceil((l.end - l.start + 0.5) * fps)} layout="none">
          <Audio src={staticFile(l.audio)} volume={VOICE_VOLUME} />
        </Sequence>
      ))}
    </AbsoluteFill>
  );
};
