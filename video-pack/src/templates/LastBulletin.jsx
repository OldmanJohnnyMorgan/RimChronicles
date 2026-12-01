import React from 'react';
import { AbsoluteFill, interpolate, random, useCurrentFrame } from 'remotion';
import { C, DISPLAY, MONO, SANS, clamp } from '../theme.js';

// last_bulletin: a fallen colony's last word from the news desk. The feed from the colony breaks up into static and the
// desk loses contact. If the correspondent ever stayed there, her last report's first moment is quoted.
const Static = ({ f, strength }) => (
  <svg width="1920" height="1080" style={{ position: 'absolute', inset: 0, opacity: strength }}>
    {Array.from({ length: 160 }, (_, i) => {
      const y = random(`y${i}-${Math.floor(f / 2)}`) * 1080;
      const w = 200 + random(`w${i}-${Math.floor(f / 2)}`) * 1400;
      const x = random(`x${i}-${Math.floor(f / 2)}`) * (1920 - w);
      const g = Math.floor(60 + random(`g${i}-${f}`) * 160);
      return <rect key={i} x={x} y={y} width={w} height={2 + random(`h${i}`) * 4} fill={`rgb(${g},${g},${g})`} opacity={0.5} />;
    })}
  </svg>
);

export const LastBulletin = ({ shot, data, t }) => {
  const f = useCurrentFrame();
  const r = data.byId[shot.slots.report];
  const quote = r?.editorial || r?.moments?.[0];
  const noise = interpolate(t, [0, 1.2, 2.2, shot.duration], [0.15, 0.6, 0.85, 1], clamp);
  const lost = interpolate(t, [1.6, 2.4], [0, 1], clamp);
  return (
    <AbsoluteFill style={{ background: '#050608' }}>
      <Static f={f} strength={noise * 0.6} />
      <div style={{ position: 'absolute', left: 0, right: 0, top: 0, height: 100, background: C.bg1, borderBottom: `4px solid ${C.red}` }}>
        <div style={{ position: 'absolute', left: 70, top: 20, fontFamily: DISPLAY, fontSize: 56, letterSpacing: 4, color: C.ink }}>{data.reporter.outlet.toUpperCase()}</div>
        <div style={{ position: 'absolute', right: 70, top: 34, fontFamily: MONO, fontSize: 30, color: C.red, opacity: (f % 30) < 18 ? 1 : 0.2 }}>● SIGNAL LOST</div>
      </div>
      <div style={{ position: 'absolute', top: 360, left: 0, right: 0, textAlign: 'center', opacity: lost }}>
        <div style={{ fontFamily: MONO, fontSize: 34, letterSpacing: 8, color: C.mute }}>{data.header.colony.toUpperCase()} · {(data.header.ended?.date || '').toUpperCase()}</div>
        <div style={{ fontFamily: DISPLAY, fontSize: 120, letterSpacing: 8, color: C.ink, marginTop: 18 }}>CONTACT LOST</div>
        {quote && <div style={{ fontFamily: SANS, fontStyle: 'italic', fontSize: 36, color: C.mute, marginTop: 40, padding: '0 260px' }}>From our correspondent's last report: “{quote}”</div>}
      </div>
    </AbsoluteFill>
  );
};
