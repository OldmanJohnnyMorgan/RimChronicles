import React from 'react';
import {
  AbsoluteFill, Audio, Sequence, interpolate, spring, staticFile,
  useCurrentFrame, useVideoConfig, Easing,
} from 'remotion';
import { Pawn } from './Pawn';
import { Colonist } from './Colonist';
import { Backdrop, LogoSlam, Chrome, Ticker, C, DISPLAY, SANS } from './RcnIntro';

const clamp = { extrapolateLeft: 'clamp', extrapolateRight: 'clamp' };
// The bed is ducked under the lines inside the file itself (make-report-bed.mjs), sample by sample:
// a per-frame volume callback steps the gain 30 times a second, which clicks on sustained notes.
const BED_VOLUME = 1; // levels are set in the file: the groove sits about 17 dB under the voice while it speaks
const VOICE_VOLUME = 0.95;
const ease = Easing.bezier(0.22, 1, 0.36, 1);

import { FPS, INTRO_SEC, buildTimeline, reportDuration } from './report-timeline.mjs';

export { FPS, INTRO_SEC, buildTimeline, reportDuration };

// ── Story card (left side) ───────────────────────────────────────
// A row of colonist portraits under the card's text, RimWorld colonist-bar style. The dead are greyed, with a †.
// A pawn's `look` names another cast entry to draw (the same colonist in an earlier run, say); its name stays the label.
const Portraits = ({ pawns, cast, from }) => {
  const f = useCurrentFrame();
  const { fps } = useVideoConfig();
  return (
    <div style={{ marginTop: 22, display: 'flex', gap: 14 }}>
      {pawns.map((p, i) => {
        const s = spring({ frame: f - from - i * 5, fps, config: { damping: 14 } });
        return (
          <div key={p.name} style={{ width: 138, textAlign: 'center', opacity: s, transform: `translateY(${(1 - s) * 24}px)` }}>
            <div style={{
              height: 150, background: 'rgba(7,9,13,0.72)', border: `2px solid ${p.dead ? '#5a5d63' : 'rgba(242,239,232,0.35)'}`,
              display: 'flex', alignItems: 'flex-end', justifyContent: 'center', overflow: 'hidden',
            }}>
              <Colonist look={cast[p.look || p.name] || {}} dead={!!p.dead} size={128} phase={i} />
            </div>
            <div style={{
              fontFamily: SANS, fontWeight: 600, fontSize: 22, color: p.dead ? C.mute : C.ink, marginTop: 6,
              whiteSpace: 'nowrap', overflow: 'hidden', textOverflow: 'ellipsis',
            }}>{p.name}{p.dead ? ' †' : ''}</div>
            {p.note && <div style={{ fontFamily: SANS, fontSize: 17, color: C.mute, letterSpacing: 1 }}>{p.note}</div>}
          </div>
        );
      })}
    </div>
  );
};

// A pull quote: the creator's own words, in big type, with who said it.
const QuoteBlock = ({ quote, big }) => {
  const f = useCurrentFrame();
  const a = interpolate(f, [8, 26], [0, 1], { ...clamp, easing: ease });
  const by = interpolate(f, [22, 36], [0, 1], clamp);
  return (
    <div style={{ marginTop: 26, maxWidth: 1060, opacity: a, transform: `translateY(${(1 - a) * 20}px)` }}>
      <div style={{ display: 'flex', gap: 18 }}>
        <div style={{ fontFamily: DISPLAY, fontSize: 150, lineHeight: 0.8, color: C.red, marginTop: 6 }}>“</div>
        <div style={{
          fontFamily: SANS, fontStyle: 'italic', fontWeight: 500, fontSize: big ? 58 : 46, lineHeight: 1.28, color: C.ink,
          textShadow: '0 6px 24px rgba(0,0,0,0.7)',
        }}>{quote.text}</div>
      </div>
      {quote.by && (
        <div style={{
          marginTop: 18, marginLeft: 92, fontFamily: SANS, fontWeight: 700, fontSize: big ? 34 : 28, letterSpacing: 4,
          color: C.gold, opacity: by,
        }}>— {quote.by.toUpperCase()}</div>
      )}
    </div>
  );
};

// Orders: a checklist of the mission, ticked where done.
const OrdersBlock = ({ orders }) => {
  const f = useCurrentFrame();
  const { fps } = useVideoConfig();
  return (
    <div style={{ marginTop: 26, display: 'flex', flexDirection: 'column', gap: 14 }}>
      {orders.map((o, i) => {
        const bi = interpolate(f, [12 + i * 9, 24 + i * 9], [0, 1], clamp);
        const tick = spring({ frame: f - 22 - i * 9, fps, config: { damping: 11 } });
        return (
          <div key={i} style={{ display: 'flex', alignItems: 'center', gap: 20, opacity: bi, transform: `translateX(${(1 - bi) * -24}px)` }}>
            <div style={{
              width: 40, height: 40, flexShrink: 0, border: `4px solid ${o.done ? C.gold : C.mute}`,
              background: o.done ? 'rgba(227,176,75,0.16)' : 'rgba(7,9,13,0.6)',
              display: 'flex', alignItems: 'center', justifyContent: 'center',
            }}>
              {o.done && (
                <svg viewBox="0 0 24 24" width={30} height={30} style={{ transform: `scale(${tick})` }}>
                  <path d="M4 12.5 L10 18 L20 5" fill="none" stroke={C.gold} strokeWidth={4} strokeLinecap="round" strokeLinejoin="round" />
                </svg>
              )}
            </div>
            <div style={{ fontFamily: SANS, fontWeight: 500, fontSize: 36, color: o.done ? C.ink : C.mute }}>{o.text}</div>
          </div>
        );
      })}
    </div>
  );
};

// A scoreboard: two columns, e.g. each wave and what it earned.
const TableBlock = ({ rows, columns }) => {
  const f = useCurrentFrame();
  return (
    <div style={{ marginTop: 26, width: 1060, borderTop: `4px solid ${C.red}` }}>
      {columns && (
        <div style={{ display: 'flex', padding: '10px 18px 6px', fontFamily: SANS, fontWeight: 700, fontSize: 22, letterSpacing: 4, color: C.mute }}>
          <div style={{ width: 300 }}>{columns[0].toUpperCase()}</div><div>{columns[1].toUpperCase()}</div>
        </div>
      )}
      {rows.map(([left, right], i) => {
        const bi = interpolate(f, [12 + i * 7, 22 + i * 7], [0, 1], clamp);
        return (
          <div key={i} style={{
            display: 'flex', alignItems: 'baseline', padding: '8px 18px', opacity: bi,
            background: i % 2 ? 'rgba(7,9,13,0.35)' : 'rgba(7,9,13,0.65)',
          }}>
            <div style={{ width: 300, flexShrink: 0, fontFamily: SANS, fontWeight: 700, fontSize: 32, color: C.gold }}>{left}</div>
            <div style={{ fontFamily: SANS, fontWeight: 500, fontSize: 34, color: C.ink }}>{right}</div>
          </div>
        );
      })}
    </div>
  );
};

// A head-to-head: two runs (or colonies, or ships) side by side, row by row. Each row's right-hand value lands a beat
// after the left one, so the second run reads as the answer to the first.
const CompareBlock = ({ compare }) => {
  const f = useCurrentFrame();
  const { fps } = useVideoConfig();
  const [a, b] = compare.columns;
  const head = interpolate(f, [6, 18], [0, 1], clamp);
  const cell = { width: 380, flexShrink: 0, whiteSpace: 'nowrap', overflow: 'hidden', textOverflow: 'ellipsis' };
  return (
    <div style={{ marginTop: 26, width: 1060 }}>
      <div style={{ display: 'flex', alignItems: 'flex-end', padding: '0 18px 8px', opacity: head }}>
        <div style={{ width: 300, flexShrink: 0 }} />
        <div style={{ ...cell, fontFamily: DISPLAY, fontSize: 40, color: C.mute }}>{a.toUpperCase()}</div>
        <div style={{ ...cell, fontFamily: DISPLAY, fontSize: 40, color: C.red }}>{b.toUpperCase()}</div>
      </div>
      <div style={{ borderTop: `4px solid ${C.red}` }}>
        {compare.rows.map(([label, left, right], i) => {
          const li = interpolate(f, [14 + i * 10, 24 + i * 10], [0, 1], clamp);
          const ri = spring({ frame: f - 22 - i * 10, fps, config: { damping: 13 } });
          return (
            <div key={i} style={{
              display: 'flex', alignItems: 'baseline', padding: '8px 18px', opacity: li,
              background: i % 2 ? 'rgba(7,9,13,0.35)' : 'rgba(7,9,13,0.65)',
            }}>
              <div style={{ width: 300, flexShrink: 0, fontFamily: SANS, fontWeight: 700, fontSize: 30, color: C.gold }}>{label}</div>
              <div style={{ ...cell, fontFamily: SANS, fontWeight: 500, fontSize: 34, color: C.mute }}>{left}</div>
              <div style={{
                ...cell, fontFamily: SANS, fontWeight: 700, fontSize: 34, color: C.ink,
                opacity: ri, transform: `translateX(${(1 - ri) * 30}px)`,
              }}>{right}</div>
            </div>
          );
        })}
      </div>
    </div>
  );
};

// `left`, `top` and `scale` place it: the report's left column by default; the vertical short scales it to fit 1080 px
// and sets `big` for type that reads on a phone.
export const StoryCard = ({ seg, durFrames, cast, left = 70, top = 210, scale = 1, big = false }) => {
  const f = useCurrentFrame();
  const { fps } = useVideoConfig();
  const a = interpolate(f, [0, 16], [0, 1], { ...clamp, easing: ease });
  const out = interpolate(f, [durFrames - 10, durFrames], [0, 1], clamp);
  const card = seg.card;
  return (
    <div style={{
      position: 'absolute', left, top, width: 1080, transformOrigin: '0 0',
      opacity: a * (1 - out), transform: `translateX(${(1 - a) * -70}px) scale(${scale})`,
    }}>
      <div style={{
        display: 'inline-block', fontFamily: SANS, fontWeight: 700, fontSize: big ? 32 : 26, letterSpacing: 6,
        color: C.bg0, background: C.gold, padding: '6px 16px',
      }}>{card.kicker}</div>
      {card.title && <div style={{
        fontFamily: DISPLAY, fontSize: big ? 108 : 92, lineHeight: 1.02, color: C.ink, marginTop: 18,
        textShadow: '0 8px 30px rgba(0,0,0,0.7)', maxWidth: 1060,
      }}>{card.title}</div>}

      {card.quote && <QuoteBlock quote={card.quote} big={big} />}
      {card.orders && <OrdersBlock orders={card.orders} />}
      {card.table && <TableBlock rows={card.table} columns={card.columns} />}
      {card.compare && <CompareBlock compare={card.compare} />}

      {card.bullets && card.bullets.length > 0 && (
        <div style={{ marginTop: 26, display: 'flex', flexDirection: 'column', gap: 12 }}>
          {card.bullets.map((b, i) => {
            const bi = interpolate(f, [12 + i * 8, 24 + i * 8], [0, 1], clamp);
            return (
              <div key={i} style={{
                display: 'flex', alignItems: 'center', gap: 16, opacity: bi,
                transform: `translateX(${(1 - bi) * -24}px)`,
              }}>
                <div style={{ width: big ? 16 : 12, height: big ? 16 : 12, background: C.red, flexShrink: 0 }} />
                <div style={{ fontFamily: SANS, fontWeight: 500, fontSize: big ? 48 : 36, color: C.ink }}>{b}</div>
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

      {seg.pawns && seg.pawns.length > 0 && (
        <Portraits pawns={seg.pawns} cast={cast || {}} from={16 + (card.bullets?.length || card.orders?.length || card.table?.length || card.compare?.rows?.length || 0) * 8} />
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
const Reporter = ({ lines, startSec, outfit }) => {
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
        jacket="#2b2f38" jacketShade="#1f232b" tie="#c8312b" outfit={outfit}
      />
    </div>
  );
};

// ── Composition ──────────────────────────────────────────────────
export const RcnReport = ({ report, network, bed, voice = null }) => {
  const f = useCurrentFrame();
  const { fps, durationInFrames } = useVideoConfig();
  const tl = buildTimeline(report, voice);
  const allLines = tl.segments.flatMap((s) => s.lines);
  const voiced = allLines.filter((l) => l.audio);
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
        <Sequence from={showFrom}><Reporter lines={allLines} startSec={showFrom / fps} outfit={report.reporter?.outfit} /></Sequence>
        <Sequence from={showFrom - 10}><Ticker d={d} /></Sequence>
        {tl.segments.map((seg, i) => {
          const from = Math.round(seg.start * fps);
          const dur = Math.round((seg.end - seg.start) * fps);
          return (
            <Sequence key={i} from={from} durationInFrames={dur}>
              <StoryCard seg={seg} durFrames={dur} cast={report.cast} />
              {i === 0 && <NamePlate r={report.reporter} durFrames={dur} />}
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
