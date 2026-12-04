// Report timing, shared by RcnReport.jsx and the Node scripts (export-lines, make-report-bed).
// With voice.json (written by the voice tool, training/voice/), each voiced line lasts as long as its audio;
// otherwise the subtitle is timed by an estimate of the newsreader's pace.

export const FPS = 30;
export const INTRO_SEC = 5.0;   // logo slam before the first segment
export const OUTRO_SEC = 1.5;   // hold + fade after the last line
const WORDS_PER_SEC = 2.7;      // newsreader pace used when a line has no audio
const LINE_PAD = 0.55;          // breath between lines
const SEG_PAD = 0.6;            // pause between stories
const AUDIO_TAIL = 0.15;        // subtitle stays this long after the audio ends

/** A line's stable id: voice plus an FNV-1a hash of its text (same scheme as the epilogue demo). */
export const lineId = (voice, text) => {
  let h = 0x811c9dc5;
  const s = `${voice}\u0000${text}`;
  for (let i = 0; i < s.length; i++) {
    h ^= s.charCodeAt(i);
    h = Math.imul(h, 0x01000193) >>> 0;
  }
  return `${voice}-${h.toString(16).padStart(8, '0')}`;
};

/**
 * How a line is said: the report's `pronounce` list ({ "3.0": "three point oh" }) applied to its text.
 * The subtitle keeps the text as written; the voice reads this.
 */
export const spoken = (text, report) => {
  let out = text;
  for (const [written, said] of Object.entries(report.pronounce || {})) out = out.split(written).join(said);
  return out;
};

/** A report line's id comes from how it is said, so changing a pronunciation makes a new take. */
const reportLineId = (text, report) => lineId('news', spoken(text, report));

/** The reporter's voice: `reporter.voice`, else male unless the reporter's pronoun is "she". */
export const reporterSpeaker = (report) => report.reporter?.voice || (report.reporter?.pronoun === 'she' ? 'female' : 'male');

/** Every report line (the report's, then its short's), with its id and speaker, for the voice tool. The reporter reads them all. */
export const reportLines = (report) =>
  [...report.segments, ...(report.short?.segments || [])].flatMap((seg) => seg.lines).map((text) => {
    const speak = spoken(text, report);
    return { id: lineId('news', speak), voice: 'news', speaker: reporterSpeaker(report), text, ...(speak !== text ? { speak } : {}) };
  });

// The vertical short (report.short, 1080×1920): a quicker breaking-news slam and tighter pauses, to land near 30 s.
export const SHORT = { intro: 1.8, linePad: 0.35, segPad: 0.3, outro: 1.2 };

/**
 * Turns the report JSON into absolute timings (seconds). `voice`: public/voice/voice.json or null.
 * `pace`: SHORT for the vertical short (whose segments are report.short.segments); the full report otherwise.
 */
export const buildTimeline = (report, voice = null, pace = null) => {
  const INTRO = pace?.intro ?? INTRO_SEC, LPAD = pace?.linePad ?? LINE_PAD, SPAD = pace?.segPad ?? SEG_PAD, OUT = pace?.outro ?? OUTRO_SEC;
  const segs = pace ? report.short.segments : report.segments;
  let t = INTRO;
  const segments = segs.map((seg) => {
    const start = t;
    const lines = seg.lines.map((text) => {
      const id = reportLineId(text, report);
      const audio = voice?.lines?.[id];
      if (audio?.seconds != null) {
        const line = { id, text, start: t, end: t + audio.seconds + AUDIO_TAIL, audio: audio.file };
        t += audio.seconds + LPAD;
        return line;
      }
      const words = text.split(/\s+/).length;
      const dur = Math.max(2.2, words / WORDS_PER_SEC) + LPAD;
      const line = { id, text, start: t, end: t + dur - LPAD * 0.5, audio: null };
      t += dur;
      return line;
    });
    t += SPAD;
    return { ...seg, start, end: t, lines };
  });
  return { segments, total: t + OUT };
};

export const reportDuration = (report, voice = null, pace = null) => Math.ceil(buildTimeline(report, voice, pace).total * FPS);
