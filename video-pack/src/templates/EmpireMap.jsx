import React, { useMemo } from 'react';
import { AbsoluteFill, interpolate, useCurrentFrame, useVideoConfig } from 'remotion';
import { WorldMap } from '../components/WorldMap.jsx';
import { Window } from '../components/Ui.jsx';
import { C, LETTER, SANS, clamp, ease } from '../theme.js';
import { eventRevealTimes } from '../reveal.js';
import { dateOf } from '../timing.js';
import { CENTRE, layout } from '../worldmap.js';

// empire_map: the colony's own map (src/worldmap.js), with the powers at their real bearings. A power whose event is in
// the shot spreads from its capital as that event lands; one already in the story by then is shown spread. Towns change
// hands as the events reveal. A War in Heaven event lights the front between them and sends both against the colony.

const Arrow = ({ from, to, p, colour }) => {
  if (p <= 0) return null;
  const x = from.x + (to.x - from.x) * p, y = from.y + (to.y - from.y) * p;
  return (
    <g>
      <line x1={from.x} y1={from.y} x2={x} y2={y} stroke={colour} strokeWidth="7" strokeDasharray="18 12" opacity="0.9" />
      <circle cx={x} cy={y} r="10" fill={colour} stroke="#101214" strokeWidth="3" />
    </g>
  );
};

export const EmpireMap = ({ shot, data, t }) => {
  const f = useCurrentFrame();
  const { fps } = useVideoConfig();
  const lay = useMemo(() => layout(data), [data]);
  const events = eventRevealTimes(shot, data).map((r) => ({ ...data.byId[r.id], at: r.at }));
  const cur = events.filter((e) => t >= e.at).pop();
  const day = cur?.day ?? events[0]?.day ?? data.header.ended?.day ?? 0;
  const entries = data.chronicle.entries;
  const before = (power) => entries.some((e) => e.type === 'power' && e.power === power && e.day < (events[0]?.day ?? day));

  const spread = {};
  for (const power of lay.powers) {
    const mine = events.find((e) => e.power === power);
    spread[power] = mine && !before(power)
      ? interpolate(t, [mine.at, mine.at + 3], [0.05, 1], { ...clamp, easing: ease })
      : before(power) || (mine && t >= mine.at) ? 1 : 0;
  }

  const warEvent = events.find((e) => e.power === 'war');
  const war = warEvent ? interpolate(t, [warEvent.at, warEvent.at + 1.5], [0, 1], clamp)
    : entries.some((e) => e.type === 'power' && e.power === 'war' && e.day <= day) ? 1 : 0;
  const raids = warEvent ? interpolate(t, [warEvent.at + 0.6, warEvent.at + 3.5], [0, 1], { ...clamp, easing: ease }) : 0;
  const capitals = lay.places.filter((p) => p.kind === 'capital' && lay.powerAt(p, day));

  const zoom = interpolate(f, [0, shot.duration * fps], [1.0, 1.07]);
  const curA = cur ? interpolate(t, [cur.at, cur.at + 0.5], [0, 1], clamp) : 0;
  return (
    <AbsoluteFill style={{ background: '#0b1118' }}>
      <AbsoluteFill style={{ transform: `scale(${zoom})`, transformOrigin: `${(CENTRE.x / 19.2).toFixed(1)}% ${(CENTRE.y / 10.8).toFixed(1)}%` }}>
        <WorldMap lay={lay} day={day} spread={spread} war={war} colony={data.header.colony} home={data.chronicle.world?.home} />
        {raids > 0 && (
          <svg width="1920" height="1080" style={{ position: 'absolute', inset: 0 }}>
            {capitals.map((p) => {
              const a = Math.atan2(p.y - CENTRE.y, p.x - CENTRE.x);
              return <Arrow key={p.id} from={p} to={{ x: CENTRE.x + Math.cos(a) * 70, y: CENTRE.y + Math.sin(a) * 70 }} p={raids}
                colour={lay.powerAt(p, day) === 'choir' ? C.teal : C.purple} />;
            })}
          </svg>
        )}
      </AbsoluteFill>
      <AbsoluteFill style={{ boxShadow: 'inset 0 0 240px rgba(0,0,0,0.85)' }} />
      {cur && (
        <div style={{ position: 'absolute', left: 70, top: 60, opacity: curA, transform: `translateY(${(1 - curA) * -30}px)` }}>
          <Window width={760} accent={LETTER[cur.letter]}>
            <div style={{ fontFamily: SANS, fontSize: 22, color: C.mute, letterSpacing: 3 }}>{dateOf(cur.day).long.toUpperCase()}</div>
            <div style={{ fontFamily: SANS, fontSize: 34, lineHeight: 1.3, color: C.ink, marginTop: 6 }}>{cur.text}</div>
          </Window>
        </div>
      )}
    </AbsoluteFill>
  );
};
