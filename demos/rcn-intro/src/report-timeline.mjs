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

/** Every report line, with its id, for the voice tool. Report lines are all read by the news voice. */
export const reportLines = (report) =>
  report.segments.flatMap((seg) => seg.lines).map((text) => ({ id: lineId('news', text), voice: 'news', text }));

/** Turns the report JSON into absolute timings (seconds). `voice`: public/voice/voice.json or null. */
export const buildTimeline = (report, voice = null) => {
  let t = INTRO_SEC;
  const segments = report.segments.map((seg) => {
    const start = t;
    const lines = seg.lines.map((text) => {
      const id = lineId('news', text);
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
