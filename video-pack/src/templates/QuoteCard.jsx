import React from 'react';
import { AbsoluteFill, interpolate } from 'remotion';
import { C, MONO, SANS, clamp, ease } from '../theme.js';

// quote_card: one line from the chronicle, word for word, with where it came from.
export const QuoteCard = ({ shot, data, t }) => {
  const src = data.byId[shot.slots.source] || {};
  const a = interpolate(t, [0.2, 1.2], [0, 1], { ...clamp, easing: ease });
  const who = src.type === 'bulletin' || src.type === 'field_report' ? `${data.reporter.name}, ${data.reporter.outlet}` : src.type === 'director' ? 'The director' : data.header.colony;
  return (
    <AbsoluteFill style={{ background: `radial-gradient(ellipse at center, ${C.bg1} 0%, ${C.bg0} 75%)`, justifyContent: 'center', alignItems: 'center' }}>
      <div style={{ maxWidth: 1400, textAlign: 'center', opacity: a, transform: `translateY(${(1 - a) * 20}px)` }}>
        <div style={{ fontFamily: SANS, fontSize: 64, fontStyle: 'italic', lineHeight: 1.3, color: C.ink }}>“{shot.slots.quote}”</div>
        <div style={{ fontFamily: MONO, fontSize: 30, color: C.gold, marginTop: 40 }}>— {who}{src.day != null ? `, day ${src.day}` : ''}</div>
      </div>
    </AbsoluteFill>
  );
};
