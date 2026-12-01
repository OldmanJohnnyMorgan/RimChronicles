import React, { useMemo } from 'react';
import { useCurrentFrame, useVideoConfig } from 'remotion';
import { C, OUT, SANS } from '../theme.js';
import { CENTRE, homeLook, random } from '../worldmap.js';

// A stylised hex world map (drawn, not taken from the game), different for every colony: terrain from noise seeded by
// the colony's id and coloured by its home biome, the colony in the middle, and each power's territory spreading from
// its own capital and towns (src/worldmap.js places them). Positions are in a 1920×1080 frame.
const R = 30;
const HW = Math.sqrt(3) * R;

const hash = (x, y) => { const s = Math.sin(x * 127.1 + y * 311.7) * 43758.5453; return s - Math.floor(s); };
const noise = (x, y) => {
  const xi = Math.floor(x), yi = Math.floor(y), xf = x - xi, yf = y - yi;
  const sm = (t) => t * t * (3 - 2 * t);
  const a = hash(xi, yi), b = hash(xi + 1, yi), c = hash(xi, yi + 1), d = hash(xi + 1, yi + 1);
  return a + (b - a) * sm(xf) + (c - a) * sm(yf) + (a - b - c + d) * sm(xf) * sm(yf);
};
const hexPath = (cx, cy) => {
  let d = '';
  for (let i = 0; i < 6; i++) {
    const a = (Math.PI / 180) * (60 * i - 30);
    d += `${i ? 'L' : 'M'}${(cx + R * Math.cos(a)).toFixed(1)} ${(cy + R * Math.sin(a)).toFixed(1)}`;
  }
  return d + 'Z';
};

const useHexes = (seed, home) => useMemo(() => {
  const r = random(seed);
  const ox = r() * 500, oy = r() * 500;
  const look = homeLook(home);
  const seaAngle = r() * Math.PI * 2; // a coastal colony has sea on one side
  const out = [];
  for (let row = -1; row < 1080 / (R * 1.5) + 1; row++) {
    for (let col = -1; col < 1920 / HW + 1; col++) {
      const cx = col * HW + (row % 2 ? HW / 2 : 0), cy = row * R * 1.5;
      let n = noise(cx / 260 + ox, cy / 260 + oy) * 0.65 + noise(cx / 90 + ox, cy / 90 + oy) * 0.35;
      const dCol = Math.hypot(cx - CENTRE.x, cy - CENTRE.y);
      if (dCol < 160) n = Math.max(n, 0.45); // the colony stands on land
      if (look.coastal && dCol > 110 && dCol < 520) {
        const side = Math.cos(Math.atan2(cy - CENTRE.y, cx - CENTRE.x) - seaAngle);
        if (side > 0.55) n -= 0.35 * (side - 0.55) / 0.45;
      }
      const land = n > 0.36;
      const terrain = !land ? 'sea' : n > 0.74 - look.hills * (dCol < 400 ? 2 : 1) ? 'mountain' : cy < 260 ? 'tundra' : n > 0.55 ? 'forest' : 'plain';
      out.push({ cx, cy, d: hexPath(cx, cy), land, fill: look.terrain[terrain], dCol, j: hash(col, row) });
    }
  }
  return out;
}, [seed, home]);

const POWER_COLOUR = { empire: C.purple, choir: C.teal };
const REACH = { capital: 260, town: 130 };

/**
 * lay: layout() from worldmap.js. day: the story's day, for who owns what. spread: { empire, choir }, 0–1, how far
 * each power has spread. war: 0–1, front lines flicker. colony: the colony's name. home: the export's home tile.
 */
export const WorldMap = ({ lay, day, spread = {}, war = 0, colony = '', home = null }) => {
  const f = useCurrentFrame();
  const { fps } = useVideoConfig();
  const hexes = useHexes(lay.seed, home);
  const held = lay.places
    .map((p) => ({ p, power: lay.powerAt(p, day) }))
    .filter((x) => x.power && (spread[x.power] ?? 0) > 0);
  return (
    <svg width="1920" height="1080" viewBox="0 0 1920 1080" style={{ position: 'absolute', inset: 0 }}>
      {hexes.map((h, i) => {
        let own = null, best = 1, second = { empire: 9, choir: 9 };
        if (h.land && h.dCol > 90) {
          for (const { p, power } of held) {
            const reach = REACH[p.kind === 'capital' ? 'capital' : 'town'] * spread[power];
            const k = (Math.hypot(h.cx - p.x, h.cy - p.y) + h.j * 40) / reach;
            second[power] = Math.min(second[power], k);
            if (k < best) { best = k; own = power; }
          }
        }
        const front = war > 0 && own && second.empire < 1 && second.choir < 1 && Math.abs(second.empire - second.choir) < 0.12;
        return (
          <g key={i}>
            <path d={h.d} fill={h.fill} stroke="rgba(0,0,0,0.35)" strokeWidth="1.5" />
            {own && <path d={h.d} fill={POWER_COLOUR[own]} opacity={0.42 + 0.08 * h.j} />}
            {front && <path d={h.d} fill="#ff6a3a" opacity={war * (0.25 + 0.35 * Math.abs(Math.sin(f / fps * 6 + h.j * 9)))} />}
          </g>
        );
      })}
      {lay.places.map((p) => {
        const power = lay.powerAt(p, day);
        const gone = lay.goneAt(p, day);
        if ((!power || (spread[power] ?? 0) <= 0) && !gone) return null;
        if (gone && !(p.owners || []).some((o) => o.day <= day)) return null;
        const capital = p.kind === 'capital';
        const col = gone ? '#3a3a3a' : POWER_COLOUR[power];
        const size = capital ? 24 : 13;
        return (
          <g key={p.id} transform={`translate(${p.x} ${p.y})`}>
            <circle r={size} fill={col} stroke={OUT} strokeWidth={capital ? 5 : 4} />
            {capital && power === 'empire' && <path d="M-12 8 L-12 -6 L-6 0 L0 -12 L6 0 L12 -6 L12 8 Z" fill={OUT} />}
            {capital && power === 'choir' && <><circle r="7" fill={OUT} /><circle r="13" fill="none" stroke={OUT} strokeWidth="3" /></>}
            {gone && <path d={`M${-size} ${-size} L${size} ${size} M${size} ${-size} L${-size} ${size}`} stroke={C.red} strokeWidth="6" />}
            <text y={capital ? 54 : 38} textAnchor="middle" fontFamily={SANS} fontWeight="600" fontSize={capital ? 28 : 20} fill={C.ink}
              stroke="rgba(0,0,0,0.85)" strokeWidth="6" paintOrder="stroke">{p.name}</text>
          </g>
        );
      })}
      <g transform={`translate(${CENTRE.x} ${CENTRE.y})`}>
        <circle r="24" fill={C.green} stroke={OUT} strokeWidth="5" />
        <path d="M-11 9 L-11 -3 L0 -11 L11 -3 L11 9 Z" fill={OUT} />
        <text y="54" textAnchor="middle" fontFamily={SANS} fontWeight="600" fontSize="28" fill={C.ink}
          stroke="rgba(0,0,0,0.85)" strokeWidth="6" paintOrder="stroke">{colony}</text>
      </g>
    </svg>
  );
};
