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

/** Every report line, with its id and speaker, for the voice tool. Report lines are all read by the reporter. */
export const reportLines = (report) =>
  report.segments.flatMap((seg) => seg.lines).map((text) => {
    const speak = spoken(text, report);
    return { id: lineId('news', speak), voice: 'news', speaker: reporterSpeaker(report), text, ...(speak !== text ? { speak } : {}) };
  });

/** Turns the report JSON into absolute timings (seconds). `voice`: public/voice/voice.json or null. */
export const buildTimeline = (report, voice = null) => {
  let t = INTRO_SEC;
  const segments = report.segments.map((seg) => {
    const start = t;
    const lines = seg.lines.map((text) => {
      const id = reportLineId(text, report);
      const audio = voice?.lines?.[id];
      if (audio?.seconds != null) {
        const line = { id, text, start: t, end: t + audio.seconds + AUDIO_TAIL, audio: audio.file };
        t += audio.seconds + LINE_PAD;
        return line;
      }
      const words = text.split(/\s+/).length;
      const dur = Math.max(2.2, words / WORDS_PER_SEC) + LINE_PAD;
      const line = { id, text, start: t, end: t + dur - LINE_PAD * 0.5, audio: null };
      t += dur;
      return line;
    });
    t += SEG_PAD;
    return { ...seg, start, end: t, lines };
  });
  return { segments, total: t + OUTRO_SEC };
};

export const reportDuration = (report, voice = null) => Math.ceil(buildTimeline(report, voice).total * FPS);

/**
 * The report's 9:16 short, from its optional `short` list: [{ "segment": 3 }, { "segment": 8, "lines": [2] }].
 * Segments count from 0; `lines` picks lines of that segment (all of them when left out). The short reuses the
 * report's own lines word for word, so it reuses their takes: it needs no new voicing. Null when there is no `short`.
 */
export const shortReport = (report) => {
  if (!Array.isArray(report.short) || report.short.length === 0) return null;
  const segments = report.short.map(({ segment, lines }) => {
    const seg = report.segments[segment];
    return { ...seg, lines: Array.isArray(lines) ? lines.map((i) => seg.lines[i]) : seg.lines };
  });
  return { ...report, segments };
};
