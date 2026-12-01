import React from 'react';
import { AbsoluteFill, interpolate, spring, useCurrentFrame, useVideoConfig } from 'remotion';
import { Pawn } from '../components/Pawn.jsx';
import { Window } from '../components/Ui.jsx';
import { C, DISPLAY, MONO, SANS, clamp, ease } from '../theme.js';

// field_report: the correspondent's report from her stay at the colony (the mod's hosting quest). The outcome sets the
// tone: a glowing review, a negative editorial, or a hostile one when the colony turned her away.
const OUTCOME = {
  Hosted: { label: 'A GLOWING REVIEW', colour: C.green },
  Failed: { label: 'A NEGATIVE EDITORIAL', colour: C.red },
  Cancelled: { label: 'A NEGATIVE EDITORIAL', colour: C.red },
  Refused: { label: 'A HOSTILE EDITORIAL', colour: C.red },
};

export const FieldReport = ({ shot, data, lines, t }) => {
  const f = useCurrentFrame();
  const { fps } = useVideoConfig();
  const r = data.byId[shot.slots.report] || {};
  const o = OUTCOME[r.outcome] || OUTCOME.Hosted;
  const reporter = data.reporter;
  const look = data.appearanceOf('reporter', r.day);
  const talking = lines.some((l) => t >= l.start && t < l.end);
  const a = spring({ frame: f - 0.2 * fps, fps, config: { damping: 16 } });
  const days = r.start_day >= 0 && r.end_day >= 0 ? `DAYS ${r.start_day}–${r.end_day}` : `DAY ${r.day}`;
  const title = r.outcome === 'Refused' ? `${data.header.colony} turned the press away` : `${reporter.name} in ${data.header.colony}`;
  return (
    <AbsoluteFill style={{ background: `radial-gradient(ellipse at 30% 40%, ${C.bg1} 0%, ${C.bg0} 75%)` }}>
      <div style={{ position: 'absolute', left: 0, right: 0, top: 0, height: 110, background: C.bg1, borderBottom: `4px solid ${C.red}` }}>
        <div style={{ position: 'absolute', left: 70, top: 22, fontFamily: DISPLAY, fontSize: 58, letterSpacing: 4, color: C.ink }}>{(r.outlet || reporter.outlet).toUpperCase()}</div>
        <div style={{ position: 'absolute', right: 70, top: 38, fontFamily: MONO, fontSize: 30, color: C.mute }}>FIELD REPORT · {days}</div>
      </div>
      <div style={{ position: 'absolute', left: 1240, bottom: 60 }}><Pawn look={look} talking={talking} size={520} label="RD" /></div>
      <div style={{ position: 'absolute', left: 90, top: 190, opacity: a, transform: `translateY(${(1 - a) * 30}px)` }}>
        <Window width={1080} title={title} accent={o.colour}>
          <div style={{ fontFamily: SANS, color: C.ink }}>
            <div style={{ fontFamily: DISPLAY, fontSize: 54, letterSpacing: 4, color: o.colour }}>{o.label}</div>
            {r.editorial && <div style={{ fontSize: 40, fontStyle: 'italic', lineHeight: 1.35, marginTop: 24 }}>“{r.editorial}”</div>}
            {(r.moments || []).slice(0, 5).map((m, i) => {
              const ma = interpolate(t, [0.8 + i * 0.9, 1.3 + i * 0.9], [0, 1], { ...clamp, easing: ease });
              return <div key={i} style={{ fontSize: 32, marginTop: 16, opacity: ma, transform: `translateX(${(1 - ma) * 24}px)` }}>· {m}</div>;
            })}
          </div>
        </Window>
      </div>
    </AbsoluteFill>
  );
};
