import React from 'react';
import { interpolate, useCurrentFrame, useVideoConfig } from 'remotion';

// Original reporter pawn drawn in a RimWorld-like style:
// flat fills, thick dark outlines, no arms, held item floats beside the body.
// outfit: 'suit' (default: jacket, shirt and tie) or 'commissar' (a grimdark war-correspondent look: peaked cap,
// grey greatcoat with red, gold-trimmed lapels and gold shoulder boards; the press badge stays).
const OUT = '#16120f';
const SW = 5;

export const Pawn = ({
  skin = '#e6b38c', hair = '#3a2416', jacket = '#2c3c58', jacketShade = '#223049',
  shirt = '#ece8df', tie = '#c8312b', talking = false, size = 520,
  hairShade = '#5a3a26', beard = null, glasses = false, micFlag = 'RCN', outfit = 'suit',
}) => {
  const f = useCurrentFrame();
  const { fps } = useVideoConfig();

  // idle breathing bob + extra nod while talking
  const bob = Math.sin((f / fps) * Math.PI * 1.2) * 2.5;
  const nod = talking ? Math.sin((f / fps) * Math.PI * 5) * 2.2 : 0;
  // blink every ~3.3 s
  const cycle = f % 100;
  const blink = cycle > 95 ? interpolate(cycle, [95, 97, 99], [1, 0.1, 1], { extrapolateRight: 'clamp' }) : 1;
  // mic floats and drifts a little
  const micY = Math.sin((f / fps) * Math.PI * 0.9 + 1) * 3;
  const commissar = outfit === 'commissar';
  const coat = commissar ? '#55585e' : jacket;
  const coatShade = commissar ? '#43464c' : jacketShade;
  const GOLD = '#e3b04b';

  return (
    <svg viewBox="0 0 220 270" width={size} height={size * 270 / 220} style={{ overflow: 'visible' }}>
      {/* ground shadow */}
      <ellipse cx="105" cy="252" rx="62" ry="10" fill="rgba(0,0,0,0.45)" />

      <g transform={`translate(0 ${bob})`}>
        {/* body */}
        <path
          d="M42 246 C38 200 44 160 70 146 C84 139 126 139 140 146 C166 160 172 200 168 246 Z"
          fill={coat} stroke={OUT} strokeWidth={SW} strokeLinejoin="round"
        />
        {/* jacket side shading */}
        <path d="M150 158 C162 176 165 210 163 244 L146 244 C148 210 148 182 150 158 Z" fill={coatShade} />
        {!commissar && <>
          {/* shirt V + tie */}
          <path d="M86 143 L105 186 L124 143 Z" fill={shirt} stroke={OUT} strokeWidth={4} strokeLinejoin="round" />
          <path d="M100 152 L110 152 L113 182 L105 194 L97 182 Z" fill={tie} stroke={OUT} strokeWidth={3.5} strokeLinejoin="round" />
          {/* lapels */}
          <path d="M86 143 L98 170 L90 178 L78 150 Z" fill={jacketShade} stroke={OUT} strokeWidth={3.5} strokeLinejoin="round" />
          <path d="M124 143 L112 170 L120 178 L132 150 Z" fill={jacketShade} stroke={OUT} strokeWidth={3.5} strokeLinejoin="round" />
        </>}
        {commissar && <>
          {/* greatcoat: pale breastplate between red, gold-trimmed lapels that run to the hem */}
          <path d="M84 148 L126 148 L128 214 L82 214 Z" fill="#8d9096" stroke={OUT} strokeWidth={3.5} strokeLinejoin="round" />
          <path d="M92 170 L118 170 L113 182 L97 182 Z" fill={GOLD} stroke={OUT} strokeWidth={2.5} strokeLinejoin="round" />
          <path d="M82 214 L128 214" stroke={GOLD} strokeWidth={3} />
          <path d="M70 147 C62 180 60 214 62 246 L80 246 C78 214 80 180 86 148 Z" fill={tie} stroke={OUT} strokeWidth={3.5} strokeLinejoin="round" />
          <path d="M140 147 C148 180 150 214 148 246 L130 246 C132 214 130 180 124 148 Z" fill={tie} stroke={OUT} strokeWidth={3.5} strokeLinejoin="round" />
          <path d="M80 150 C75 182 73 214 74 244 M130 150 C135 182 137 214 136 244" fill="none" stroke={GOLD} strokeWidth={3} />
          {/* shoulder boards */}
          <path d="M52 162 C58 150 70 145 80 145 L78 156 C70 157 62 162 57 170 Z" fill={GOLD} stroke={OUT} strokeWidth={3} strokeLinejoin="round" />
          <path d="M158 162 C152 150 140 145 130 145 L132 156 C140 157 148 162 153 170 Z" fill={GOLD} stroke={OUT} strokeWidth={3} strokeLinejoin="round" />
        </>}
        {/* press badge */}
        <rect x={commissar ? 142 : 128} y="190" width="24" height="15" rx="2" fill={commissar ? '#ece8df' : shirt} stroke={OUT} strokeWidth={3} />
        <rect x={commissar ? 145 : 131} y="193" width="18" height="4" fill={tie} />

        {/* head */}
        <g transform={`translate(0 ${nod})`}>
          <ellipse cx="105" cy="88" rx="50" ry="56" fill={skin} stroke={OUT} strokeWidth={SW} />
          {/* hair: side-parted, swept */}
          <path
            d="M56 84 C50 44 78 24 110 26 C140 28 160 46 156 80 C150 64 138 56 124 54 C112 62 88 60 74 56 C66 64 60 74 56 84 Z"
            fill={hair} stroke={OUT} strokeWidth={SW} strokeLinejoin="round"
          />
          <path d="M96 30 C104 40 120 46 138 48" fill="none" stroke={hairShade} strokeWidth={3} strokeLinecap="round" />
          {/* peaked cap (commissar) */}
          {commissar && (
            <g strokeLinejoin="round">
              <path d="M48 58 C40 30 76 12 108 12 C142 12 172 30 162 58 Z" fill="#6b6e74" stroke={OUT} strokeWidth={SW} />
              <path d="M50 54 C46 32 78 16 108 16 C140 16 168 32 160 54" fill="none" stroke={GOLD} strokeWidth={3} />
              <rect x="54" y="50" width="102" height="16" rx="3" fill={tie} stroke={OUT} strokeWidth={4} />
              <path d="M58 68 C80 78 130 78 152 68 L154 74 C130 88 80 88 56 74 Z" fill="#2a2c31" stroke={OUT} strokeWidth={4} />
              {/* cap badge: a plain winged disc */}
              <path d="M105 57 C96 51 86 51 78 55 C86 57 92 61 98 63 Z M105 57 C114 51 124 51 132 55 C124 57 118 61 112 63 Z" fill={GOLD} stroke={OUT} strokeWidth={2} />
              <circle cx="105" cy="58" r="6" fill={GOLD} stroke={OUT} strokeWidth={2.5} />
            </g>
          )}
          {/* beard: covers jaw and chin, mouth sits on top */}
          {beard && (
            <path
              d="M57 96 C60 128 78 150 105 152 C132 150 150 128 153 96 C146 110 138 118 128 116 C120 108 92 108 82 116 C72 118 64 110 57 96 Z"
              fill={beard} stroke={OUT} strokeWidth={4} strokeLinejoin="round"
            />
          )}
          {beard && <path d="M88 113 C96 107 116 107 124 113" fill="none" stroke={OUT} strokeWidth={3} strokeLinecap="round" />}
          {/* eyes */}
          <ellipse cx="88" cy="94" rx="5" ry={6.5 * blink} fill={OUT} />
          <ellipse cx="124" cy="94" rx="5" ry={6.5 * blink} fill={OUT} />
          {/* glasses */}
          {glasses && (
            <g fill="rgba(200,225,255,0.18)" stroke={OUT} strokeWidth={3.5}>
              <rect x="73" y="82" width="30" height="24" rx="7" />
              <rect x="109" y="82" width="30" height="24" rx="7" />
              <path d="M103 92 C105 89 107 89 109 92" fill="none" />
              <path d="M73 90 L58 86 M139 90 L152 86" fill="none" />
            </g>
          )}
          {/* mouth when talking */}
          {talking && (
            <ellipse cx="106" cy={beard ? 124 : 120} rx="6" ry={1.5 + Math.abs(Math.sin(f * 0.9)) * 3.5} fill="#5b2a22" />
          )}
        </g>
      </g>

      {/* floating microphone (held like a pawn's weapon) */}
      <g transform={`translate(0 ${micY}) rotate(-28 178 160)`}>
        <rect x="171" y="150" width="14" height="62" rx="5" fill="#2a2a2a" stroke={OUT} strokeWidth={4} />
        <rect x="165" y="132" width="26" height="22" rx="3" fill={tie} stroke={OUT} strokeWidth={4} />
        <text x="178" y="148" textAnchor="middle" fontFamily="Anton, sans-serif" fontSize="12" fill="#fff">{micFlag}</text>
        <circle cx="178" cy="120" r="17" fill="#8e949c" stroke={OUT} strokeWidth={4} />
        <path d="M166 114 L190 114 M164 121 L192 121 M166 128 L190 128" stroke="#5d636b" strokeWidth={2} />
      </g>
    </svg>
  );
};
