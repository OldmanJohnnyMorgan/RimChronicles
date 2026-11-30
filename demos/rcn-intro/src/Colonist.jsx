import React from 'react';
import { interpolate, useCurrentFrame, useVideoConfig } from 'remotion';

// A colonist drawn in a RimWorld-like style: flat fills, thick dark outlines, no arms, the weapon floating beside the
// body. Everything comes from a report's `cast` entry (src/report-*.json), so a colonist looks the same in every
// report. Original drawing, not game art.
//
// look: { skin, hair, hair_style: short|crop|long|bun|parted|bald, beard: colour,
//         headgear: cowboy|combat-helmet|peaked-cap, headgear_colour, apparel: duster|armor|coat|tunic|suit|greatcoat,
//         apparel_colour, shirt, accent (tie, cap band, greatcoat lapels), body: normal|fat|thin, fur: colour (a furry: muzzle, ears, fangs, tail),
//         gear: rifle|charge-rifle|spear|sword|pistol|smg }

const OUT = '#16120f';
const SW = 5;

const shade = (hex, k) => {
  const n = parseInt(hex.replace('#', ''), 16);
  const c = [n >> 16, (n >> 8) & 255, n & 255].map((v) => Math.max(0, Math.min(255, Math.round(v * k))));
  return `#${c.map((v) => v.toString(16).padStart(2, '0')).join('')}`;
};

const TORSO = 'M42 246 C38 200 44 160 70 146 C84 139 126 139 140 146 C166 160 172 200 168 246 Z';

const Body = ({ look }) => {
  const c0 = look.apparel_colour || '#5d6b52';
  const c1 = shade(c0, 0.78);
  const shirt = look.shirt || '#e6dfcf';
  const o = { stroke: OUT, strokeWidth: SW, strokeLinejoin: 'round' };
  switch (look.apparel) {
    case 'armor':
      return (
        <>
          <path d={TORSO} fill={c0} {...o} />
          <path d="M68 160 C80 151 130 151 142 160 L138 224 C120 234 90 234 72 224 Z" fill={c1} {...o} strokeWidth={4} />
          <path d="M80 186 L130 186 M80 206 L130 206" stroke={OUT} strokeWidth={3} opacity={0.6} />
          <circle cx="54" cy="164" r="18" fill={c1} {...o} strokeWidth={4} />
          <circle cx="156" cy="164" r="18" fill={c1} {...o} strokeWidth={4} />
          {look.accent && <rect x="136" y="222" width="16" height="12" fill={look.accent} stroke={OUT} strokeWidth={3} />}
        </>
      );
    case 'duster':
      return (
        <>
          <path d="M34 252 C32 200 42 160 70 146 C84 139 126 139 140 146 C168 160 178 200 176 252 Z" fill={c0} {...o} />
          <path d="M86 143 L105 200 L124 143 Z" fill={shirt} stroke={OUT} strokeWidth={4} strokeLinejoin="round" />
          <path d="M105 200 L105 250" stroke={c1} strokeWidth={6} />
          <path d="M70 146 L94 184 L86 192 L62 152 Z M140 146 L116 184 L124 192 L148 152 Z" fill={c1} stroke={OUT} strokeWidth={3.5} strokeLinejoin="round" />
          <rect x="44" y="210" width="122" height="10" fill={shade(c0, 0.55)} stroke={OUT} strokeWidth={3} />
        </>
      );
    case 'coat':
      return (
        <>
          <path d="M36 252 C32 200 42 160 70 146 C84 139 126 139 140 146 C168 160 178 200 174 252 Z" fill={c0} {...o} />
          <path d="M105 148 L105 250" stroke={c1} strokeWidth={7} />
          <path d="M82 145 L105 176 L128 145" fill="none" stroke={OUT} strokeWidth={4} />
          <circle cx="114" cy="196" r="4" fill={OUT} /><circle cx="114" cy="222" r="4" fill={OUT} />
        </>
      );
    case 'greatcoat': {
      // An officer's greatcoat: pale breastplate between lapels in the accent colour, trimmed in gold, to the hem.
      const red = look.accent || '#c0392b', gold = '#d9a93f';
      return (
        <>
          <path d="M34 252 C32 200 42 160 70 146 C84 139 126 139 140 146 C168 160 178 200 176 252 Z" fill={c0} {...o} />
          <path d="M84 148 L126 148 L128 214 L82 214 Z" fill={shade(c0, 1.3)} stroke={OUT} strokeWidth={3.5} strokeLinejoin="round" />
          <path d="M92 170 L118 170 L113 182 L97 182 Z" fill={gold} stroke={OUT} strokeWidth={2.5} strokeLinejoin="round" />
          <path d="M82 214 L128 214" stroke={gold} strokeWidth={3} />
          <path d="M70 147 C60 182 58 216 60 252 L80 252 C78 216 80 180 86 148 Z" fill={red} stroke={OUT} strokeWidth={3.5} strokeLinejoin="round" />
          <path d="M140 147 C150 182 152 216 150 252 L130 252 C132 216 130 180 124 148 Z" fill={red} stroke={OUT} strokeWidth={3.5} strokeLinejoin="round" />
          <path d="M80 150 C75 182 73 216 74 250 M130 150 C135 182 137 216 136 250" fill="none" stroke={gold} strokeWidth={3} />
        </>
      );
    }
    case 'suit':
      return (
        <>
          <path d={TORSO} fill={c0} {...o} />
          <path d="M86 143 L105 186 L124 143 Z" fill={shirt} stroke={OUT} strokeWidth={4} strokeLinejoin="round" />
          <path d="M100 152 L110 152 L113 182 L105 194 L97 182 Z" fill={look.accent || '#c8312b'} stroke={OUT} strokeWidth={3.5} />
        </>
      );
    default: // tunic
      return (
        <>
          <path d={TORSO} fill={c0} {...o} />
          <rect x="46" y="206" width="118" height="10" fill={c1} stroke={OUT} strokeWidth={3} />
          <path d="M88 144 L105 166 L122 144" fill="none" stroke={OUT} strokeWidth={4} />
        </>
      );
  }
};

const Tail = () => (
  <path d="M150 236 C196 238 206 196 186 182 C172 172 160 186 172 196 C180 202 188 192 182 188"
    fill="none" stroke={OUT} strokeWidth={20} strokeLinecap="round" />
);
const TailFill = ({ fur }) => (
  <path d="M150 236 C196 238 206 196 186 182 C172 172 160 186 172 196 C180 202 188 192 182 188"
    fill="none" stroke={fur} strokeWidth={11} strokeLinecap="round" />
);

const HairBack = ({ look }) => {
  const h = look.hair || '#3a2416';
  if (look.hair_style === 'long')
    return <path d="M52 78 C46 130 50 168 62 186 L148 186 C160 168 164 130 158 78 Z" fill={shade(h, 0.85)} stroke={OUT} strokeWidth={SW} strokeLinejoin="round" />;
  if (look.hair_style === 'bun' && !look.headgear)
    return <circle cx="105" cy="28" r="19" fill={h} stroke={OUT} strokeWidth={SW} />;
  return null;
};

const HairFront = ({ look }) => {
  const p = { fill: look.hair || '#3a2416', stroke: OUT, strokeWidth: SW, strokeLinejoin: 'round' };
  switch (look.hair_style) {
    case 'bald': return null;
    case 'crop': return <path d="M58 76 C56 44 80 30 106 30 C132 30 156 44 152 76 C140 58 124 52 105 52 C86 52 70 58 58 76 Z" {...p} />;
    case 'long': return <path d="M55 92 C48 46 78 26 108 27 C140 28 162 48 155 92 C150 72 138 58 118 52 C100 62 78 64 64 64 C60 72 57 82 55 92 Z" {...p} />;
    case 'bun': return <path d="M57 80 C52 46 80 30 106 30 C134 30 158 46 153 80 C144 62 126 54 105 54 C84 54 66 62 57 80 Z" {...p} />;
    case 'parted': return <path d="M56 84 C50 44 78 24 110 26 C140 28 160 46 156 80 C150 64 138 56 124 54 C112 62 88 60 74 56 C66 64 60 74 56 84 Z" {...p} />;
    default: return <path d="M56 84 C50 44 78 26 108 27 C140 28 160 48 155 84 C148 70 140 62 128 58 L120 66 L112 57 L100 66 L92 57 L80 64 C70 66 62 74 56 84 Z" {...p} />;
  }
};

const Headgear = ({ look }) => {
  const c = look.headgear_colour || '#8a6a48';
  if (look.headgear === 'cowboy')
    return (
      <g>
        <ellipse cx="105" cy="50" rx="84" ry="15" fill={c} stroke={OUT} strokeWidth={SW} />
        <path d="M62 50 C60 20 74 4 105 4 C136 4 150 20 148 50 Z" fill={c} stroke={OUT} strokeWidth={SW} strokeLinejoin="round" />
        <path d="M96 6 C100 14 110 14 114 6" fill="none" stroke={shade(c, 0.7)} strokeWidth={4} />
        <rect x="63" y="38" width="84" height="10" fill={shade(c, 0.6)} />
      </g>
    );
  if (look.headgear === 'combat-helmet')
    return (
      <g>
        <path d="M48 104 C44 44 72 24 105 24 C138 24 166 44 162 104 C162 132 146 146 105 148 C64 146 48 132 48 104 Z" fill={c} stroke={OUT} strokeWidth={SW} />
        <path d="M66 82 C80 76 130 76 144 82 L142 104 C128 100 82 100 68 104 Z" fill="#0d0f12" stroke={OUT} strokeWidth={3} />
        <path d="M60 60 C80 50 130 50 150 60" fill="none" stroke={shade(c, 1.5)} strokeWidth={3} opacity={0.6} />
      </g>
    );
  if (look.headgear === 'peaked-cap') {
    // An officer's peaked cap: crown in headgear_colour, gold trim, a band in the accent colour with a winged badge.
    const band = look.accent || '#c0392b', gold = '#d9a93f';
    return (
      <g strokeLinejoin="round">
        <path d="M40 60 C30 30 72 10 105 10 C138 10 180 30 170 60 Z" fill={c} stroke={OUT} strokeWidth={SW} />
        <path d="M42 56 C36 32 74 14 105 14 C136 14 174 32 168 56" fill="none" stroke={gold} strokeWidth={3} />
        <rect x="54" y="52" width="102" height="16" rx="3" fill={band} stroke={OUT} strokeWidth={4} />
        <path d="M105 59 C96 53 86 53 78 57 C86 59 92 63 98 65 Z M105 59 C114 53 124 53 132 57 C124 59 118 63 112 65 Z" fill={gold} stroke={OUT} strokeWidth={2} />
        <circle cx="105" cy="60" r="5.5" fill={gold} stroke={OUT} strokeWidth={2.5} />
        <path d="M58 70 C80 80 130 80 152 70 L154 76 C130 90 80 90 56 76 Z" fill={shade(c, 0.45)} stroke={OUT} strokeWidth={4} />
      </g>
    );
  }
  return null;
};

const Gear = ({ gear }) => {
  const o = { stroke: OUT, strokeWidth: 4, strokeLinejoin: 'round' };
  switch (gear) {
    case 'spear':
      return (
        <g transform="rotate(12 188 150)">
          <rect x="184" y="40" width="9" height="210" rx="3" fill="#6b4b2e" {...o} />
          <path d="M188 2 L200 40 L176 40 Z" fill="#b8bec6" {...o} />
        </g>
      );
    case 'sword':
      return (
        <g transform="rotate(14 186 150)">
          <rect x="183" y="30" width="8" height="150" rx="2" fill="#2b3038" {...o} />
          <path d="M187 18 L193 32 L181 32 Z" fill="#2b3038" {...o} />
          <rect x="172" y="178" width="30" height="8" rx="2" fill="#8a7a5a" {...o} />
          <rect x="183" y="186" width="8" height="30" rx="2" fill="#5c4630" {...o} />
          <path d="M187 34 L187 172" stroke="#9fe3ff" strokeWidth={2} opacity={0.7} />
        </g>
      );
    case 'rifle':
    case 'charge-rifle':
      return (
        <g transform="rotate(-62 186 170)">
          <rect x="118" y="163" width="124" height="13" rx="3" fill={gear === 'charge-rifle' ? '#3b4650' : '#3a3d40'} {...o} />
          <rect x="196" y="159" width="42" height="21" rx="3" fill={gear === 'charge-rifle' ? '#2a3038' : '#5c4630'} {...o} />
          <rect x="150" y="174" width="12" height="20" fill="#3a3d40" {...o} />
          {gear === 'charge-rifle' && <rect x="128" y="166" width="40" height="6" fill="#3fd0c9" />}
        </g>
      );
    case 'smg':
      return (
        <g transform="rotate(-30 184 170)">
          <rect x="150" y="160" width="70" height="18" rx="3" fill="#3a3d40" {...o} />
          <rect x="166" y="176" width="12" height="28" fill="#3a3d40" {...o} />
          <rect x="196" y="176" width="10" height="20" fill="#3a3d40" {...o} />
        </g>
      );
    case 'pistol':
      return (
        <g transform="rotate(-20 186 168)">
          <rect x="166" y="156" width="46" height="15" rx="3" fill="#3a3d40" {...o} />
          <rect x="168" y="168" width="13" height="26" rx="2" fill="#5c4630" {...o} />
        </g>
      );
    default: return null;
  }
};

export const Colonist = ({ look = {}, dead = false, size = 150, phase = 0 }) => {
  const f = useCurrentFrame() + phase * 31;
  const { fps } = useVideoConfig();
  const skin = look.skin || '#e6b38c';
  const fur = look.fur;
  const face = fur || skin;
  const bob = dead ? 0 : Math.sin((f / fps) * Math.PI * 1.2) * 2.2;
  const cycle = f % 110;
  const blink = cycle > 104 ? interpolate(cycle, [104, 106, 108], [1, 0.1, 1], { extrapolateRight: 'clamp' }) : 1;
  const sx = look.body === 'fat' ? 1.22 : look.body === 'thin' ? 0.88 : 1;
  const helmet = look.headgear === 'combat-helmet';

  return (
    <svg viewBox="-10 -6 240 276" width={size} height={(size * 276) / 240}
      style={{ overflow: 'visible', filter: dead ? 'grayscale(1) brightness(0.6)' : undefined }}>
      <ellipse cx="105" cy="252" rx={62 * sx} ry="10" fill="rgba(0,0,0,0.45)" />
      <g transform={`translate(0 ${bob})`}>
        {fur && <><Tail /><TailFill fur={fur} /></>}
        <g transform={`translate(${105 - 105 * sx} 0) scale(${sx} 1)`}><Body look={look} /></g>
        {!helmet && <HairBack look={look} />}
        {fur && (
          <g>
            <path d="M58 60 L50 14 L88 40 Z M152 60 L160 14 L122 40 Z" fill={fur} stroke={OUT} strokeWidth={SW} strokeLinejoin="round" />
            <path d="M58 54 L54 26 L78 42 Z M152 54 L156 26 L132 42 Z" fill={shade(fur, 0.75)} />
          </g>
        )}
        <ellipse cx="105" cy="90" rx={fur ? 56 : 50} ry={fur ? 58 : 56} fill={face} stroke={OUT} strokeWidth={SW} />
        {fur && <ellipse cx="105" cy="118" rx="30" ry="20" fill={shade(fur, 1.18)} stroke={OUT} strokeWidth={3} />}
        {look.beard && !fur && (
          <path d="M60 100 C64 140 86 150 105 150 C124 150 146 140 150 100 C140 122 124 128 105 128 C86 128 70 122 60 100 Z"
            fill={look.beard} stroke={OUT} strokeWidth={4} strokeLinejoin="round" />
        )}
        {!helmet && !fur && (look.headgear ? null : <HairFront look={look} />)}
        {!helmet && look.headgear && !fur && look.hair_style !== 'bald' && (
          <path d="M57 62 C62 74 64 84 60 96 M153 62 C148 74 146 84 150 96" fill="none" stroke={look.hair || '#3a2416'} strokeWidth={9} strokeLinecap="round" />
        )}
        {!helmet && (dead ? (
          <g stroke={OUT} strokeWidth={4} strokeLinecap="round">
            <path d="M82 90 L94 100 M94 90 L82 100" /><path d="M116 90 L128 100 M128 90 L116 100" />
          </g>
        ) : (
          <>
            <ellipse cx="88" cy="96" rx="5" ry={6.5 * blink} fill={OUT} />
            <ellipse cx="122" cy="96" rx="5" ry={6.5 * blink} fill={OUT} />
          </>
        ))}
        {fur && (
          <g>
            <ellipse cx="105" cy="110" rx="7" ry="5" fill={OUT} />
            <path d="M92 126 L96 138 L100 126 Z M110 126 L114 138 L118 126 Z" fill="#f4f1ea" stroke={OUT} strokeWidth={2} />
          </g>
        )}
        <Headgear look={look} />
      </g>
      <Gear gear={look.gear} />
    </svg>
  );
};
