import React from 'react';
import { AbsoluteFill, interpolate, spring, useCurrentFrame, useVideoConfig } from 'remotion';
import { Pawn } from '../components/Pawn.jsx';
import { Backdrop, Window } from '../components/Ui.jsx';
import { C, DISPLAY, SANS, clamp } from '../theme.js';

// plot_handoff: a story passes from one protagonist to another (an heir takes up a dead colonist's feud).
export const PlotHandoff = ({ shot, data, t }) => {
  const f = useCurrentFrame();
  const { fps } = useVideoConfig();
  const e = data.byId[shot.slots.event] || {};
  const from = data.byId[e.protagonist];
  const to = data.byId[e.heir];
  const a = spring({ frame: f - 0.3 * fps, fps, config: { damping: 16 } });
  const arrow = interpolate(t, [1.2, 2.2], [0, 1], clamp);
  return (
    <AbsoluteFill>
      <Backdrop tint="rgba(106,149,196,0.12)" />
      <div style={{ position: 'absolute', top: 140, left: 0, right: 0, display: 'flex', justifyContent: 'center', alignItems: 'flex-end', gap: 120, opacity: a }}>
        {from && <div style={{ textAlign: 'center' }}><Pawn look={data.appearanceOf(from.id, e.day)} size={380} still dead={!!from.died} /><div style={{ fontFamily: DISPLAY, fontSize: 60, color: C.mute }}>{from.name.toUpperCase()}</div></div>}
        <div style={{ fontFamily: DISPLAY, fontSize: 140, color: C.gold, opacity: arrow, marginBottom: 160 }}>→</div>
        {to && <div style={{ textAlign: 'center' }}><Pawn look={data.appearanceOf(to.id, e.day)} size={380} still /><div style={{ fontFamily: DISPLAY, fontSize: 60, color: C.ink }}>{to.name.toUpperCase()}</div></div>}
      </div>
      <div style={{ position: 'absolute', left: 260, right: 260, bottom: 120, opacity: arrow }}>
        <Window title={`Day ${e.day ?? ''}`} accent={C.blue}><div style={{ fontFamily: SANS, fontSize: 36, color: C.ink, lineHeight: 1.35 }}>{e.text}</div></Window>
      </div>
    </AbsoluteFill>
  );
};
